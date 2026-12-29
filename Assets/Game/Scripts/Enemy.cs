using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace Guild
{
    /// <summary>
    /// Mob. The host moves it and decides hits; every player can hurt it through HitRpc.
    /// Numbers are in Bestiary, looks are one prefab per kind. Boss tricks are in EnemyBoss.cs.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(CapsuleCollider))]
    public partial class Enemy : NetworkBehaviour, IHittable
    {
        [System.Flags]
        enum State : byte { None = 0, Windup = 1, Stunned = 2, Burning = 4, Slowed = 8, Enraged = 16, ShieldBroken = 32, Calm = 64 }

        enum Notice : byte { Shield, ShieldBroken, Parried }

        const float NoticeRange = 10f, DummyRespawn = 3f, CorpseDelay = 0.12f, Leash = 30f, ScareRange = 9f;

        public static readonly List<Enemy> All = new List<Enemy>();

        [SerializeField] Puppet[] looks; // in EnemyKind order
        [SerializeField] TextMesh label;
        [SerializeField] Meter bar;

        readonly NetworkVariable<EnemyKind> kind = new();
        readonly NetworkVariable<Elite> elite = new();
        readonly NetworkVariable<float> health = new();
        readonly NetworkVariable<float> maxHealth = new();
        readonly NetworkVariable<State> state = new();

        NavMeshAgent agent;
        CapsuleCollider hitbox;
        Puppet puppet;
        EnemyStats stats;
        EnemyKind startKind;
        Elite startElite;
        Rank rank;
        bool breach, dying, raider, returning, scared;
        Vector3? lair;
        float roamAt;
        IVictim target;
        Vector3 push, lastPush, leap;
        float thinkAt, strikeAt, readyAt, respawnAt, flashUntil, despawnAt;
        float stunUntil, slowUntil, burnUntil, bleedUntil, bleedPower, tickAt, guardSince, leapUntil;

        public EnemyKind Kind => kind.Value;
        public Elite Elite => elite.Value;
        public float Health => health.Value;
        public float MaxHealth => maxHealth.Value;
        public bool IsDead => !IsSpawned || health.Value <= 0f;
        public bool IsStunned => Has(State.Stunned);
        public bool WindingUp => Has(State.Windup);

        /// <summary>Fights people. Deer and calm boars do not, the dummy neither.</summary>
        public bool Hostile => kind.Value != EnemyKind.Dummy && !Has(State.Calm);

        /// <summary>Home of a wild mob, known to the host only.</summary>
        public Vector3? Lair => lair;
        public Rank Rank => rank;
        public string Title => $"{Bestiary.Title(elite.Value)}{Bestiary.Stats(kind.Value).Title}";
        public Vector3 Chest => transform.position + Vector3.up * (1.1f * transform.localScale.y);
        public float HeadHeight => transform.position.y + 1.42f * transform.localScale.y;

        bool Has(State flag) => (state.Value & flag) != 0;

        void Set(State flag, bool on)
        {
            State now = on ? state.Value | flag : state.Value & ~flag;
            if (now != state.Value) state.Value = now;
        }

        /// <summary>Host only, before Spawn.</summary>
        public void Setup(EnemyKind newKind, Rank newRank, bool isBreach, Elite newElite, Vector3? newLair = null)
        {
            lair = newLair;
            // Night raiders appear far from their goal and walk to it.
            raider = newLair != null && Victims.Flat(newLair.Value - transform.position).magnitude > Leash;
            startKind = newKind;
            startElite = newKind == EnemyKind.Dummy || Bestiary.Stats(newKind).Boss ? Elite.None : newElite;
            rank = newRank;
            breach = isBreach;
            transform.localScale = Vector3.one * Size(startKind, startElite); // NetworkTransform sends the size it has at spawn
        }

        static float Size(EnemyKind kind, Elite elite) => Bestiary.Stats(kind).Scale * (elite == Elite.None ? 1f : 1.15f);

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            hitbox = GetComponent<CapsuleCollider>();
            agent.enabled = false;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                kind.Value = startKind;
                elite.Value = startElite;
                maxHealth.Value = Bestiary.Stats(startKind).Health * Rules.EnemyHealthScale(rank) * (startElite == Elite.None ? 1f : 1.6f);
                health.Value = maxHealth.Value;
                agent.enabled = startKind != EnemyKind.Dummy;
                trickAt = Time.time + 6f;
                Set(State.Calm, Bestiary.Stats(startKind).Calm || Bestiary.Stats(startKind).Timid);
            }
            stats = Bestiary.Stats(kind.Value);
            transform.localScale = Vector3.one * Size(kind.Value, elite.Value);
            puppet = Instantiate(looks[(int)kind.Value], transform);
            health.OnValueChanged += OnHealthChanged;
            state.OnValueChanged += OnStateChanged;
            All.Add(this);
        }

        public override void OnNetworkDespawn()
        {
            health.OnValueChanged -= OnHealthChanged;
            state.OnValueChanged -= OnStateChanged;
            All.Remove(this);
            if (health.Value > 0f || puppet == null || !gameObject.scene.isLoaded) return;
            Sfx.Play(Sound.Die, Chest);
            Fx.Burst(Chest, new Color(0.45f, 0.2f, 0.6f), 18, 2.5f);
            puppet.Paint(new Color(0.55f, 0.55f, 0.55f), Color.clear);
            puppet.Collapse(lastPush);
        }

        void OnHealthChanged(float before, float now)
        {
            if (now >= before) return;
            flashUntil = Time.time + 0.1f;
            bool heavy = before - now > maxHealth.Value * 0.3f;
            Fx.Number(Chest + Vector3.up * 0.5f, Mathf.CeilToInt(before - now).ToString(), heavy ? new Color(1f, 0.75f, 0.2f) : Color.white, heavy ? 1.5f : 1f);
            if (before - now > 4f)
            {
                Fx.Burst(Chest, new Color(0.7f, 0.1f, 0.1f), 8, 2f);
                puppet.Flinch();
            }
        }

        void OnStateChanged(State before, State now)
        {
            bool started = (~before & now & State.Windup) != 0, ended = (before & ~now & State.Windup) != 0;
            if (started)
            {
                if (kind.Value == EnemyKind.Wolf) Sfx.Play(Sound.Growl, Chest, 0.7f);
                // Blows that hit an area are drawn on the ground, so there is time to leave it.
                if (stats.Attack == Attack.Slam) Fx.Zone(transform.position, new Color(1f, 0.3f, 0.1f), SlamRadius, stats.Windup);
                if (stats.Attack == Attack.Explode) Fx.Zone(transform.position, new Color(1f, 0.6f, 0.1f), BlastRadius, stats.Windup);
            }
            if (ended && (now & State.Stunned) == 0)
            {
                puppet.Strike();
                Sfx.Play(Sound.Swing, Chest, 0.6f);
            }
            if ((~before & now & State.Stunned) != 0) Fx.Burst(Chest + Vector3.up * 0.7f, new Color(1f, 0.9f, 0.3f), 10, 1.2f);
        }

        /// <summary>Closest living mob that fights.</summary>
        public static Enemy Nearest(Vector3 from, float range)
        {
            Enemy best = null;
            foreach (Enemy enemy in All)
            {
                if (enemy.IsDead || !enemy.Hostile) continue;
                float distance = Vector3.Distance(enemy.transform.position, from);
                if (distance >= range) continue;
                range = distance;
                best = enemy;
            }
            return best;
        }

        // ---------- taking hits ----------

        /// <summary>Host only: plain damage from towers, traps and villagers. Ignores shields.</summary>
        public void Damage(float amount, Vector3 impulse = default) =>
            Take(new Hit { Damage = amount, Push = impulse, From = transform.position - transform.forward });

        [Rpc(SendTo.Server)]
        public void HitRpc(Hit hit) => Take(hit);

        void Take(Hit hit)
        {
            if (IsDead) return;
            float damage = hit.Damage * (hit.Magic ? stats.MagicDamage : hit.Element != Element.None ? Mathf.Max(1f, stats.WeaponDamage) : stats.WeaponDamage);
            if (stats.FrontShield && !Has(State.ShieldBroken) && !Has(State.Stunned) && !hit.Magic
                && Vector3.Angle(transform.forward, Victims.Flat(hit.From - transform.position)) < 70f)
            {
                if (hit.BreaksShield)
                {
                    Set(State.ShieldBroken, true);
                    NoticeRpc(Notice.ShieldBroken);
                }
                else
                {
                    damage *= 0.15f;
                    hit.Push *= 0.3f;
                    hit.Stun = 0f;
                    NoticeRpc(Notice.Shield);
                }
            }
            if (elite.Value == Elite.Stone) damage *= 0.6f;
            if (Has(State.Stunned)) damage *= 1.6f;

            push += hit.Push * (stats.Boss ? 0.15f : 1f);
            if (hit.Push.sqrMagnitude > 0.01f) lastPush = hit.Push;
            if (hit.Stun > 0f) Stun(hit.Stun * (stats.Boss ? 0.3f : 1f));
            if (hit.Bleed > 0f)
            {
                bleedUntil = Time.time + 5f;
                bleedPower = hit.Bleed / 5f;
            }
            Infect(hit.Element, hit.Damage);
            if (hit.Damage > 0f && !stats.Timid)
            {
                Set(State.Calm, false);
                target ??= Victims.Nearest(transform.position, 30f); // a wounded mob wakes up
            }
            Lose(damage);
        }

        void Infect(Element element, float power)
        {
            switch (element)
            {
                case Element.Fire:
                    burnUntil = Time.time + 4f;
                    break;
                case Element.Frost:
                    if (Time.time < slowUntil - 0.5f && Time.time > stunUntil + 1.5f && !stats.Boss) Stun(1.2f); // a second touch of cold freezes
                    slowUntil = Time.time + 4f;
                    break;
                case Element.Storm:
                    foreach (Enemy other in All.ToArray())
                    {
                        if (other == this || other.IsDead || other.Kind == EnemyKind.Dummy || Vector3.Distance(other.Chest, Chest) > 4f) continue;
                        BeamRpc(other.Chest);
                        other.Lose(power * 0.4f);
                        break;
                    }
                    break;
            }
        }

        public void Stun(float seconds)
        {
            if (kind.Value == EnemyKind.Dummy) return;
            stunUntil = Mathf.Max(stunUntil, Time.time + seconds);
            state.Value = (state.Value | State.Stunned) & ~State.Windup;
            leapUntil = 0f;
        }

        void Lose(float damage)
        {
            if (damage <= 0f || IsDead) return;
            health.Value = Mathf.Max(0f, health.Value - damage);
            if (health.Value > 0f) return;
            if (kind.Value == EnemyKind.Dummy)
            {
                respawnAt = Time.time + DummyRespawn;
                return;
            }
            if (kind.Value == EnemyKind.Slime)
            {
                Call(EnemyKind.Slimelet, transform.right * 0.7f);
                Call(EnemyKind.Slimelet, transform.right * -0.7f);
            }
            World.Instance.MobKilled(this);
            // A short delay lets everyone receive the last hit before the object disappears.
            dying = true;
            despawnAt = Time.time + CorpseDelay;
            if (stats.Attack == Attack.Explode) Explode();
        }

        /// <summary>A vampire heals by its own blows.</summary>
        public void Drained(float damage)
        {
            if (!IsDead && elite.Value == Elite.Vampire) health.Value = Mathf.Min(maxHealth.Value, health.Value + damage * 2f);
        }

        public bool Strike(Blow blow)
        {
            if (IsDead) return false;
            Swordplay.Land(this, blow);
            return true;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void NoticeRpc(Notice notice)
        {
            string text = notice switch { Notice.Shield => "Щит", Notice.ShieldBroken => "Щит сломан!", _ => "Парирование!" };
            Fx.Number(Chest + Vector3.up * 0.6f, text, new Color(0.6f, 0.85f, 1f));
            Sfx.Play(notice == Notice.Parried ? Sound.Parry : Sound.Block, Chest);
            if (notice != Notice.Shield) Fx.Burst(Chest, new Color(1f, 0.9f, 0.6f), 25, 4f);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void BeamRpc(Vector3 to)
        {
            Fx.Beam(Chest, to, Arsenal.Tint(Element.Storm));
            Sfx.Play(Sound.Zap, Chest, 0.5f);
        }

        // ---------- host mind ----------

        void Update()
        {
            if (!IsSpawned) return;
            if (IsServer)
            {
                if (dying)
                {
                    if (Time.time >= despawnAt) NetworkObject.Despawn();
                    return;
                }
                Think();
            }
            Show();
        }

        float SpeedScale => (Has(State.Slowed) ? 0.5f : 1f) * (elite.Value == Elite.Swift ? 1.5f : 1f) * (Has(State.Enraged) || elite.Value == Elite.Fury ? 1.25f : 1f);
        float Power => stats.Damage * Rules.EnemyDamageScale(rank) * (elite.Value == Elite.Fury ? 1.4f : 1f);

        void Think()
        {
            UpdateStatus();
            if (kind.Value == EnemyKind.Dummy)
            {
                push = Vector3.zero;
                if (health.Value <= 0f && Time.time >= respawnAt) health.Value = maxHealth.Value;
                return;
            }
            if (IsDead || !agent.isOnNavMesh) return;

            if (push.sqrMagnitude > 0.01f)
            {
                agent.Move(push * Time.deltaTime);
                push = Vector3.MoveTowards(push, Vector3.zero, 14f * Time.deltaTime);
            }
            if (Has(State.Stunned))
            {
                agent.isStopped = true;
                return;
            }
            agent.speed = stats.Speed * SpeedScale * (lair != null && !raider && target == null && !scared && !returning ? 0.4f : 1f);

            if (Time.time < leapUntil)
            {
                Leap();
                return;
            }
            if (Has(State.Windup))
            {
                WatchGuard();
                if (stats.Attack != Attack.Slam) Face(target, 200f);
                if (Time.time >= strikeAt) Release();
                return;
            }
            if (Time.time >= thinkAt)
            {
                thinkAt = Time.time + 0.25f;
                Choose();
            }
            if (stats.Boss) Trick();
            Act();
        }

        void UpdateStatus()
        {
            if (Time.time >= tickAt)
            {
                tickAt = Time.time + 0.5f;
                if (Time.time < burnUntil) Lose(3f * Rules.EnemyHealthScale(rank));
                if (Time.time < bleedUntil) Lose(bleedPower * 0.5f);
            }
            Set(State.Stunned, Time.time < stunUntil);
            Set(State.Slowed, Time.time < slowUntil);
            Set(State.Burning, Time.time < burnUntil);
            if (stats.Boss) Set(State.Enraged, health.Value < maxHealth.Value * 0.5f);
        }

        void Choose()
        {
            if (lair != null && !raider && StaysHome(lair.Value)) return;
            // A mob that already fights does not forget the enemy after two steps.
            target = Victims.Nearest(transform.position, (IsAlive(target) ? 2f : Daylight.IsNight ? 1.3f : 1f) * NoticeRange);
            if (breach)
            {
                IVictim building = stats.LikesBuildings ? BuildSite.NearestStanding(transform.position, 25f) ?? (IVictim)Wall(12f) : null;
                if (building != null && (target == null || Flat(target) > 4f)) target = building;
                target ??= CoreCrystal.Instance;
            }
            if (breach || raider)
            {
                // A wall on the way: break through it.
                bool blocked = target != null && !agent.pathPending && agent.hasPath && agent.pathStatus == NavMeshPathStatus.PathPartial
                    && Victims.Flat(agent.pathEndPosition - target.Chest).magnitude > Girth(target) + stats.Range + 1.5f;
                if (blocked || target is StructureView) target = Wall(6f) ?? target;
            }
            if (target != null) agent.SetDestination(target.Chest);
            else if (lair != null) Roam(lair.Value, 4f);
        }

        StructureView Wall(float range) =>
            StructureSet.Instance == null ? null : StructureSet.Instance.Nearest(transform.position, range, s => s.Targetable);

        /// <summary>Wild mobs do not run across the whole land, animals keep away from people.</summary>
        /// <returns>True when there is no time for a fight.</returns>
        bool StaysHome(Vector3 home)
        {
            float away = Victims.Flat(transform.position - home).magnitude;
            if (away > Leash) returning = true;
            if (returning)
            {
                target = null;
                returning = away > 6f;
                agent.SetDestination(home);
                health.Value = Mathf.Min(maxHealth.Value, health.Value + maxHealth.Value * 0.03f);
                return true;
            }
            if (!Has(State.Calm)) return false;
            target = null;
            IVictim stranger = stats.Timid ? Victims.Nearest(transform.position, ScareRange) : null;
            scared = stranger != null;
            if (!scared) Roam(home, 7f);
            else
            {
                Vector3 run = Victims.Flat(transform.position - stranger.Chest).normalized * 6f;
                if (NavMesh.SamplePosition(transform.position + run, out NavMeshHit spot, 4f, NavMesh.AllAreas)) agent.SetDestination(spot.position);
            }
            return true;
        }

        void Roam(Vector3 home, float radius)
        {
            if (Time.time < roamAt) return;
            roamAt = Time.time + Random.Range(3f, 8f);
            Vector2 step = Random.insideUnitCircle * radius;
            agent.SetDestination(home + new Vector3(step.x, 0f, step.y));
        }

        /// <summary>A disconnected player leaves a destroyed object behind.</summary>
        static bool IsAlive(IVictim victim) => victim != null && !(victim is Object o && o == null) && victim.Targetable;

        float Flat(IVictim victim) => Victims.Flat(victim.Chest - transform.position).magnitude;

        /// <summary>Buildings and the core are wide, their middle cannot be reached.</summary>
        static float Girth(IVictim victim) => victim is BuildSite ? BuildSite.Girth : victim is CoreCrystal ? 1.2f : victim is StructureView view ? view.Girth : 0f;

        static bool IsStructure(IVictim victim) => victim is CoreCrystal or BuildSite or StructureView;

        void Act()
        {
            if (!IsAlive(target))
            {
                target = null;
                agent.isStopped = lair == null;
                return;
            }
            float distance = Flat(target) - Girth(target);
            bool shoots = stats.Attack == Attack.Shot, structure = IsStructure(target);
            bool inReach = distance <= stats.Range && (!shoots || structure || Victims.Sees(Chest, target.Chest));

            if (shoots && !structure && distance < 4f && Time.time < readyAt)
            {
                // Shooters step back while they reload.
                Vector3 away = Victims.Flat(transform.position - target.Chest).normalized * 3f;
                if (NavMesh.SamplePosition(transform.position + away, out NavMeshHit spot, 1.5f, NavMesh.AllAreas))
                {
                    agent.isStopped = false;
                    agent.SetDestination(spot.position);
                    return;
                }
            }
            agent.isStopped = inReach || (Time.time < readyAt && distance < stats.Range + 1f);
            if (!inReach) return;
            Face(target, 360f);
            if (Time.time < readyAt || Vector3.Angle(transform.forward, Victims.Flat(target.Chest - transform.position)) > 35f) return;
            guardSince = 0f;
            strikeAt = Time.time + stats.Windup / (elite.Value == Elite.Swift ? 1.3f : 1f);
            Set(State.Windup, true);
        }

        void Face(IVictim victim, float degrees)
        {
            if (!IsAlive(victim)) return;
            Vector3 to = Victims.Flat(victim.Chest - transform.position);
            if (to.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), degrees * Time.deltaTime);
        }

        /// <summary>Remembers when the player raised the guard: just before the blow means a parry.</summary>
        /// <summary>The shield or blade raised this short time before the blow is a parry.</summary>
        public const float ParryWindow = 0.45f;

        void WatchGuard()
        {
            bool guarded = target is NetworkPlayer player && IsAlive(target) && player.GuardAgainst(Chest) > 0f;
            if (!guarded) guardSince = 0f;
            else if (guardSince == 0f) guardSince = Time.time;
        }

        void Release()
        {
            Set(State.Windup, false);
            readyAt = Time.time + stats.Recovery / (elite.Value == Elite.Swift ? 1.5f : 1f) / (Has(State.Enraged) ? 1.3f : 1f);
            switch (stats.Attack)
            {
                case Attack.Melee:
                    if (push.sqrMagnitude < 1f && IsAlive(target) && Flat(target) - Girth(target) <= stats.Range + 0.4f) HitTarget(target, true);
                    break;
                case Attack.Shot:
                    Shoot();
                    break;
                case Attack.Leap:
                    leap = IsAlive(target) ? Victims.Flat(target.Chest - transform.position).normalized : transform.forward;
                    leapUntil = Time.time + 0.4f;
                    break;
                case Attack.Explode:
                    Lose(health.Value); // the death itself is the explosion
                    break;
                case Attack.Slam:
                    Slam();
                    break;
            }
        }

        void Leap()
        {
            agent.Move(leap * (9f * Time.deltaTime));
            if (!IsAlive(target) || Flat(target) - Girth(target) > 1f) return;
            leapUntil = 0f;
            HitTarget(target, true);
        }

        /// <summary>Melee blow with every way to stop it: rune shield, parry, block.</summary>
        void HitTarget(IVictim victim, bool canParry)
        {
            if (RuneShield.Blocks(Chest, victim.Chest)) return;
            float damage = Power;
            if (victim is NetworkPlayer player)
            {
                float stopped = player.GuardAgainst(Chest);
                if (stopped > 0f)
                {
                    bool parry = canParry && guardSince > 0f && Time.time - guardSince < ParryWindow;
                    player.BlockedRpc(parry);
                    if (parry)
                    {
                        Stun(stats.Boss ? 5f * 0.3f : 2.2f);
                        NoticeRpc(Notice.Parried);
                        return;
                    }
                    damage *= 1f - stopped;
                }
            }
            if (damage < 0.5f) return;
            victim.TakeHit(damage);
            Drained(damage);
        }

        // ---------- looks, every computer ----------

        void Show()
        {
            bool alive = health.Value > 0f;
            if (hitbox.enabled != alive)
            {
                hitbox.enabled = alive;
                puppet.Show(alive);
                label.gameObject.SetActive(alive);
            }
            if (!alive) return;

            puppet.Windup = Has(State.Windup);
            puppet.Stunned = Has(State.Stunned);
            Color tint = Has(State.Slowed) ? new Color(0.6f, 0.8f, 1.1f) : Has(State.Enraged) ? new Color(1.3f, 0.75f, 0.7f) : Color.white;
            Color flash = Time.time < flashUntil ? new Color(1f, 1f, 1f, 0.85f)
                : Has(State.Windup) ? new Color(1f, 0.55f, 0.1f, 0.25f + 0.2f * Mathf.Sin(Time.time * 25f)) : Color.clear;
            puppet.Paint(tint, flash);
            if (Has(State.Burning) && Random.value < Time.deltaTime * 20f)
                Fx.Puff(Chest + Random.insideUnitSphere * 0.4f, Vector3.up, Arsenal.Tint(Element.Fire), 0.12f, 0.5f);
            if (elite.Value != Elite.None && Random.value < Time.deltaTime * 8f)
                Fx.Puff(transform.position + Random.insideUnitSphere * 0.5f, Vector3.up * 0.8f, EliteColor, 0.08f, 1f);

            bool named = elite.Value != Elite.None || stats.Boss;
            label.text = named ? $"{Bestiary.Title(elite.Value)}{stats.Title}" : "";
            bool showBar = stats.Boss || health.Value < maxHealth.Value;
            if (bar.gameObject.activeSelf != showBar) bar.gameObject.SetActive(showBar);
            if (showBar) bar.Show(health.Value / maxHealth.Value, new Color(0.9f, 0.2f, 0.15f));
            FaceCamera.Turn(label.transform);
        }

        Color EliteColor => elite.Value switch
        {
            Elite.Swift => new Color(0.4f, 0.9f, 1f), Elite.Stone => new Color(0.7f, 0.6f, 0.5f),
            Elite.Vampire => new Color(0.9f, 0.1f, 0.2f), _ => new Color(1f, 0.5f, 0.1f),
        };
    }
}
