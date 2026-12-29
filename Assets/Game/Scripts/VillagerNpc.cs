using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Guild
{
    /// <summary>
    /// Body of a villager. At home works and talks, during a breach fights or hides, in the squad follows
    /// players into the dungeon and obeys orders. Beaten in a fight, waits for help before being carried home.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(XRSimpleInteractable))]
    public partial class VillagerNpc : NetworkBehaviour, IVictim, IHealable, ITouchable
    {
        [System.Flags]
        enum Mode : byte { None = 0, Down = 1, Working = 2, Taunting = 4, Aiming = 8, Loaded = 16 }

        const float SightAtHome = 22f, SightOutside = 13f, Danger = 9f, GuardSight = 18f, AbilityPause = 9f, ReviveReach = 3.5f;

        static readonly List<VillagerNpc> Everyone = new List<VillagerNpc>();
        static readonly Color Hover = new Color(1f, 0.85f, 0.2f, 0.45f);
        static readonly Color[] Clothes =
        {
            new Color(0.75f, 0.25f, 0.2f), new Color(0.3f, 0.35f, 0.85f), new Color(0.7f, 0.5f, 0.2f),
            new Color(0.55f, 0.6f, 0.7f), new Color(0.25f, 0.6f, 0.3f), new Color(0.9f, 0.88f, 0.75f),
        };

        [SerializeField] VillagerLook[] looks;
        [SerializeField] TextMesh label;
        [SerializeField] Meter bar;
        [SerializeField] GameObject squadMark;

        VillagerLook look;
        Puppet puppet;
        GameObject[] kits, tools;
        GameObject load;
        readonly NetworkVariable<int> id = new();
        readonly NetworkVariable<float> health = new(1f); // share of full
        readonly NetworkVariable<Mode> mode = new();

        NavMeshAgent agent;
        XRSimpleInteractable touch;
        Collider hitbox;
        MaterialPropertyBlock block;
        int startId;
        Vector3 homeSpot;
        float attackAt, wanderAt, abilityAt, tauntUntil, bleedUntil, fullHealth = 100f, lookAt;
        bool threatened;

        public int Id => id.Value;
        public string Title => World.Instance != null && World.Instance.TryGet(id.Value, out Villager v) ? v.Name : "";
        public Vector3 Chest => transform.position + Vector3.up * 1.1f;
        public bool Targetable { get; private set; }
        public bool IsDown => Has(Mode.Down);
        public bool Taunting => Has(Mode.Taunting);
        public float HealthShare => health.Value;

        bool Has(Mode flag) => (mode.Value & flag) != 0;

        void Set(Mode flag, bool on)
        {
            Mode now = on ? mode.Value | flag : mode.Value & ~flag;
            if (now != mode.Value) mode.Value = now;
        }

        public static VillagerNpc Find(int id) => Everyone.Find(n => n.Id == id);

        /// <summary>Friend in the same dungeon who can pull a dying player out.</summary>
        public static VillagerNpc Rescuer() => Everyone.Find(n =>
            !n.IsDown && Places.Instance.InDungeon(n.transform.position) && World.Instance.TryGet(n.Id, out Villager v) && v.Bond >= Rules.RescueBond);

        /// <summary>Host only, before Spawn.</summary>
        public void Setup(int villagerId, Vector3 spot)
        {
            startId = villagerId;
            homeSpot = spot;
        }

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.enabled = false;
            touch = GetComponent<XRSimpleInteractable>();
            hitbox = GetComponent<Collider>();
            block = new MaterialPropertyBlock();
            touch.selectEntered.AddListener(_ => Touch());
        }

        public override void OnNetworkSpawn()
        {
            Everyone.Add(this);
            if (IsServer) id.Value = startId;
            Dress();
            if (!IsServer) return;
            agent.enabled = true;
            agent.speed = 2.8f;
            Victims.All.Add(this);
        }

        /// <summary>The same person always has the same body.</summary>
        void Dress()
        {
            look = looks[id.Value % looks.Length];
            foreach (VillagerLook other in looks) other.gameObject.SetActive(other == look);
            (puppet, kits, tools, load) = (look.puppet, look.kits, look.tools, look.load);
        }

        public override void OnNetworkDespawn()
        {
            Everyone.Remove(this);
            Victims.All.Remove(this);
        }

        public void Touch()
        {
            if (World.Instance == null) return;
            if (IsDown) ReviveRpc();
            else Menus.OpenVillager(this);
        }

        // ---------- health, host only ----------

        public void TakeHit(float damage)
        {
            if (IsDown) return;
            health.Value = Mathf.Max(0f, health.Value - damage / fullHealth);
            if (health.Value > 0f) return;
            Set(Mode.Down, true);
            bleedUntil = Time.time + Rules.BleedTime;
            agent.ResetPath();
        }

        public void Heal(float amount)
        {
            if (!IsDown) health.Value = Mathf.Min(1f, health.Value + amount / fullHealth);
        }

        [Rpc(SendTo.Server)]
        void ReviveRpc(RpcParams rpc = default)
        {
            NetworkPlayer helper = NetworkPlayer.Of(rpc.Receive.SenderClientId);
            if (helper == null || !IsDown || Victims.Flat(helper.Chest - transform.position).magnitude > ReviveReach) return;
            StandUp(0.5f);
            World.Instance.Cheer(id.Value, 5, 10);
        }

        void StandUp(float share)
        {
            Set(Mode.Down, false);
            health.Value = share;
            World.Instance.SoundRpc(Sound.Heal, Chest);
        }

        void Place(Vector3 position)
        {
            agent.Warp(position);
            agent.ResetPath();
        }

        // ---------- host mind ----------

        void Update()
        {
            World world = World.Instance;
            if (!IsSpawned || world == null || !world.TryGet(id.Value, out Villager v)) return;
            if (IsServer) Think(world, v);
            Show(v);
        }

        void Think(World world, Villager v)
        {
            fullHealth = Rules.Toughness(v);
            Set(Mode.Taunting, Time.time < tauntUntil);
            bool squad = v.State == VillagerState.Squad;
            NetworkPlayer leader = squad ? NetworkPlayer.InRaid() : null;
            bool inDungeon = Places.Instance.InDungeon(transform.position), breach = world.Portal.Value == PortalState.Breach;
            bool present = v.State is VillagerState.Home or VillagerState.Squad;
            if (Time.time >= lookAt)
            {
                lookAt = Time.time + 0.4f;
                threatened = Enemy.Nearest(transform.position, v.Work == Work.Guard && v.State == VillagerState.Home ? GuardSight : Danger) != null;
            }
            Targetable = !IsDown && present && (breach || inDungeon || threatened);

            if (IsDown)
            {
                // Without help the villager is carried home with a wound. After a won fight friends help by themselves.
                bool safe = !breach && leader == null && !threatened;
                if (Time.time < bleedUntil && !safe) return;
                Set(Mode.Down, false);
                health.Value = 1f;
                if (!safe) world.Wound(id.Value);
                DropWork();
                Place(homeSpot);
                return;
            }
            if (leader != null && !inDungeon)
            {
                Vector3 start = Places.Instance.Dungeon(world.PortalTheme.Value).start.position;
                // At the sides of the player, not in front of the eyes.
                float side = id.Value % 2 == 0 ? -1f : 1f;
                Place(start + Quaternion.Euler(0f, side * (75f + id.Value / 2 % 2 * 40f), 0f) * Vector3.forward * 2f);
                return;
            }
            if (leader == null && inDungeon)
            {
                Place(homeSpot);
                return;
            }
            if (squad && leader == null) leader = Wanderer();
            if (!agent.isOnNavMesh) return;

            if (Targetable)
            {
                Set(Mode.Working, false);
                bool fights = v.Awakened && v.Mood >= 10 && (health.Value > 0.2f || v.Trait == Trait.Brave || inDungeon);
                if (fights) Fight(world, v, leader);
                else Hide();
                return;
            }
            Set(Mode.Aiming, false);
            if (leader != null)
            {
                // Walks with a player outside the settlement.
                Set(Mode.Working, false);
                Follow(leader);
                return;
            }
            if (present) health.Value = Mathf.Min(1f, health.Value + 0.05f * Time.deltaTime);
            Live(world, v);
        }

        void Hide()
        {
            agent.speed = 3.6f;
            Go(Places.Instance.shelter.position + Quaternion.Euler(0f, id.Value * 50f, 0f) * Vector3.forward);
        }

        /// <summary>Peaceful life: talk, work, walk around.</summary>
        void Live(World world, Villager v)
        {
            agent.speed = 2.2f;
            if (v.State == VillagerState.Guest)
            {
                WaitAtGate();
                return;
            }
            // Stand still and look at a player who came to talk. Busy ones do it only when the player is really close.
            float talk = v.State == VillagerState.Home && HandWork(v.Work) ? 1.4f : 2.6f;
            if (Victims.Nearest(transform.position, talk) is NetworkPlayer guest && agent.velocity.magnitude < 2.5f)
            {
                Set(Mode.Working, false);
                agent.ResetPath();
                Face(guest.Chest, 240f);
                return;
            }
            if (v.State == VillagerState.Squad)
            {
                Set(Mode.Working, false);
                // The squad gathers at the portal, so it is clear who goes.
                Vector3 post = Places.Instance.portal.position + new Vector3(-2.5f + id.Value % 4 * 1.6f, 0f, -3.5f);
                if (Go(post)) Face(Places.Instance.portal.position, 180f);
                return;
            }
            if (v.State == VillagerState.Home)
            {
                Chat(v);
                if (v.Work == Work.Guard)
                {
                    Patrol();
                    return;
                }
                if (Daylight.IsNight)
                {
                    Sleep();
                    return;
                }
                if (HandWork(v.Work) && Toil(world, v)) return;
            }
            BuildSite site = v.State == VillagerState.Home && v.Work != Work.Rest ? BuildSite.For(v.Work, id.Value) : null;
            if (site != null)
            {
                bool there = Go(site.WorkSpot(id.Value).position);
                if (there) Face(site.Chest, 240f);
                Set(Mode.Working, there);
                return;
            }
            Set(Mode.Working, false);
            if (v.State == VillagerState.Wounded)
            {
                Go(homeSpot);
                return;
            }
            if (Time.time < wanderAt) return;
            wanderAt = Time.time + Random.Range(4f, 9f);
            Vector2 step = Random.insideUnitCircle * 2.5f;
            agent.SetDestination(homeSpot + new Vector3(step.x, 0f, step.y));
        }

        /// <returns>True when the place is reached.</returns>
        bool Go(Vector3 place, float reach = 0.7f)
        {
            if (Victims.Flat(transform.position - place).magnitude < reach)
            {
                if (agent.hasPath) agent.ResetPath();
                return true;
            }
            if (!agent.hasPath || Victims.Flat(agent.destination - place).magnitude > 0.5f) agent.SetDestination(place);
            return false;
        }

        void Face(Vector3 point, float degrees)
        {
            Vector3 to = Victims.Flat(point - transform.position);
            if (to.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), degrees * Time.deltaTime);
        }

        // ---------- fight ----------

        static float Reach(Job job) => job switch { Job.Mage => 8f, Job.Archer => 10f, Job.Healer => 6f, _ => 1.7f };

        void Fight(World world, Villager v, NetworkPlayer leader)
        {
            agent.speed = 3.4f;
            // Orders are for the squad, the rest simply defend the settlement.
            SquadOrder order = v.State == VillagerState.Squad ? world.Order.Value : SquadOrder.Attack;
            if (v.Job == Job.Healer && order != SquadOrder.Retreat && HelpFriends(v)) return;
            if (v.Level >= Rules.AbilityLevel && Time.time >= abilityAt && UseAbility(v)) abilityAt = Time.time + AbilityPause * (1f - 0.003f * v.Bond);

            Vector3 post = leader != null ? leader.Chest : order == SquadOrder.Attack ? transform.position : Places.Instance.core.position;
            bool breach = world.Portal.Value == PortalState.Breach;
            float sight = leader == null && order == SquadOrder.Attack ? breach ? SightAtHome : v.Work == Work.Guard ? GuardSight : SightOutside : 14f, leash = float.MaxValue;
            switch (order)
            {
                case SquadOrder.Follow:
                    leash = 8f;
                    break;
                case SquadOrder.Hold:
                    post = world.OrderPoint.Value;
                    leash = 4f;
                    break;
                case SquadOrder.Retreat:
                    Set(Mode.Aiming, false);
                    Go(leader != null && leader.InDungeon ? Places.Instance.Dungeon(world.PortalTheme.Value).start.position : Places.Instance.home.position);
                    return;
            }

            Enemy enemy = order == SquadOrder.Attack && leader != null ? Enemy.Nearest(world.OrderPoint.Value, 8f) ?? Enemy.Nearest(transform.position, sight)
                : Enemy.Nearest(transform.position, sight);
            float reach = Reach(v.Job);
            bool allowed = enemy != null && Victims.Flat(enemy.transform.position - post).magnitude < leash + reach;
            if (!allowed)
            {
                Set(Mode.Aiming, false);
                if (order == SquadOrder.Hold) Go(post);
                else if (leader != null && Victims.Flat(leader.Chest - Chest).magnitude > 2.8f) agent.SetDestination(leader.Chest);
                else if (agent.hasPath) agent.ResetPath();
                return;
            }

            Vector3 to = Victims.Flat(enemy.Chest - Chest);
            if (to.magnitude > reach || (reach > 2f && !Victims.Sees(Chest, enemy.Chest)))
            {
                Set(Mode.Aiming, false);
                agent.SetDestination(enemy.transform.position);
                return;
            }
            agent.ResetPath();
            Face(enemy.Chest, 500f);
            Set(Mode.Aiming, reach > 2f);
            if (Time.time < attackAt) return;
            attackAt = Time.time + 1.4f;
            Attack(v, enemy, 1f);
        }

        /// <summary>Friends fight better next to each other: up to +30%.</summary>
        static float FightPower(Villager v) => Rules.Power(v) * (1f + 0.003f * v.Bond);

        void Attack(Villager v, Enemy enemy, float scale)
        {
            AttackRpc();
            if (v.Job == Job.Archer) NetworkPlayer.ShowArrow(Chest + Vector3.up * 0.3f, enemy.Chest);
            if (v.Job is Job.Mage or Job.Healer) NetworkPlayer.ShowBolt(Chest + Vector3.up * 0.4f, enemy.Chest);
            enemy.Damage(FightPower(v) * scale, Victims.Flat(enemy.Chest - Chest).normalized);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void AttackRpc()
        {
            puppet.Strike();
            Sfx.Play(Sound.Swing, Chest, 0.4f);
        }

        /// <returns>True when busy with a friend.</returns>
        bool HelpFriends(Villager v)
        {
            VillagerNpc fallen = Everyone.Find(n => n.IsDown && Vector3.Distance(n.transform.position, transform.position) < 15f);
            if (fallen != null)
            {
                if (Go(fallen.transform.position)) fallen.StandUp(0.5f);
                return true;
            }
            if (Time.time < attackAt) return false;
            foreach (IVictim victim in Victims.All)
            {
                if (victim == (IVictim)this || Vector3.Distance(victim.Chest, Chest) > 8f) continue;
                bool hurt = victim is VillagerNpc npc ? !npc.IsDown && npc.HealthShare < 0.7f : victim is NetworkPlayer player && player.HealthShare < 0.7f;
                if (!hurt) continue;
                attackAt = Time.time + 2.5f;
                ((IHealable)victim).Heal(FightPower(v) * 1.5f);
                HealRpc(victim.Chest);
                return false;
            }
            return false;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void HealRpc(Vector3 to)
        {
            Fx.Beam(Chest, to, new Color(0.5f, 1f, 0.5f), 0.4f, 0.08f);
            Sfx.Play(Sound.Heal, to, 0.5f);
        }

        bool UseAbility(Villager v)
        {
            float power = FightPower(v);
            Enemy enemy = Enemy.Nearest(transform.position, Mathf.Max(3f, Reach(v.Job)));
            if (enemy == null) return false;
            switch (v.Job)
            {
                case Job.Fighter:
                    foreach (Enemy other in Enemy.All.ToArray())
                        if (!other.IsDead && Vector3.Distance(other.transform.position, transform.position) < 2.8f)
                            other.Damage(power * 1.5f, Victims.Flat(other.Chest - Chest).normalized * 4f);
                    AbilityRpc(transform.position, 2.8f, Clothes[0]);
                    break;
                case Job.Mage:
                    foreach (Enemy other in Enemy.All.ToArray())
                        if (!other.IsDead && Vector3.Distance(other.transform.position, enemy.transform.position) < 2.5f) other.Damage(power * 1.8f);
                    AbilityRpc(enemy.transform.position, 2.5f, Arsenal.Tint(Element.Fire));
                    break;
                case Job.Smith:
                    enemy.Damage(power * 1.5f);
                    enemy.Stun(1.8f);
                    AbilityRpc(enemy.transform.position, 1.5f, Clothes[2]);
                    break;
                case Job.Guardian:
                    tauntUntil = Time.time + 5f;
                    AbilityRpc(transform.position, 4f, Clothes[3]);
                    break;
                case Job.Archer:
                    Attack(v, enemy, 1.2f);
                    Attack(v, enemy, 1.2f);
                    break;
                case Job.Healer:
                    World.Instance.HealArea(transform.position, 6f, power * 2f);
                    AbilityRpc(transform.position, 6f, new Color(0.5f, 1f, 0.5f));
                    break;
            }
            return true;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void AbilityRpc(Vector3 center, float radius, Color color)
        {
            Fx.Ring(center, color, radius, 0.4f);
            Sfx.Play(Sound.Push, center, 0.5f);
        }

        // ---------- looks, every computer ----------

        void Show(Villager v)
        {
            bool visible = v.State != VillagerState.Raid;
            if (hitbox.enabled != visible)
            {
                hitbox.enabled = visible;
                puppet.gameObject.SetActive(visible);
                label.gameObject.SetActive(visible);
            }
            squadMark.SetActive(visible && v.State == VillagerState.Squad);
            if (!visible) return;

            puppet.Down = IsDown;
            puppet.Working = Has(Mode.Working);
            puppet.Aiming = Has(Mode.Aiming);
            puppet.Labor = v.Work switch { Work.Woodcutter or Work.Miner => Puppet.Task.Chop, Work.Builder or Work.Smelter => Puppet.Task.Kneel, _ => Puppet.Task.Gather };
            int tool = v.State != VillagerState.Home || Targetable ? -1
                : v.Work switch { Work.Woodcutter => 0, Work.Miner => 1, Work.Builder or Work.Smelter => 2, _ => -1 };
            for (int i = 0; i < kits.Length; i++)
            {
                bool on = v.Awakened && (int)v.Job == i % Clothes.Length && (tool < 0 || i >= Clothes.Length);
                if (kits[i].activeSelf != on) kits[i].SetActive(on);
            }
            for (int i = 0; i < tools.Length; i++) if (tools[i].activeSelf != (i == tool)) tools[i].SetActive(i == tool);
            if (load.activeSelf != Has(Mode.Loaded)) load.SetActive(Has(Mode.Loaded));
            puppet.Paint(Color.white, touch.isHovered ? Hover : IsDown ? new Color(0.5f, 0f, 0f, 0.35f) : Color.clear);
            // Only awakened people wear the colour of their craft.
            block.SetColor("_Tint", v.Awakened ? Color.Lerp(Color.white, Clothes[(int)v.Job] * 1.5f, 0.55f) : Color.white);
            block.SetColor("_Flash", touch.isHovered ? Hover : IsDown ? new Color(0.5f, 0f, 0f, 0.35f) : Color.clear);
            foreach (Renderer part in look.clothes) part.SetPropertyBlock(block);

            label.text = Describe(v);
            bool showBar = !IsDown && (v.State == VillagerState.Squad || health.Value < 0.99f);
            if (bar.gameObject.activeSelf != showBar) bar.gameObject.SetActive(showBar);
            if (showBar) bar.Show(health.Value, Meter.Health(health.Value));
            FaceCamera.Turn(label.transform);
        }

        string Describe(Villager v)
        {
            if (IsDown) return $"{v.Name} без сил!\nкоснись, чтобы поднять";
            if (Time.time < speechUntil) return $"«{speech}»";
            if (v.State == VillagerState.Guest) return $"{v.Name}, странник\nкоснись: позови в поселение\nуйдёт через {Mathf.CeilToInt(v.Timer)} с";
            string title = v.Awakened ? $"{v.Name} [{v.Rank}] {Rules.Title(v.Job)} {v.Level}" : $"{v.Name}, не пробуждён";
            if (v.State == VillagerState.Wounded) return $"{title}\nранен";
            if (Targetable) return title;
            if (v.Mood < 30) return $"{title}\nнедоволен";
            return Has(Mode.Working) || (v.State == VillagerState.Home && v.Work != Work.Rest) ? $"{title}\n{Rules.Title(v.Work)}" : title;
        }
    }
}
