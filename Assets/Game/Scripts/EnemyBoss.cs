using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace Guild
{
    /// <summary>Area attacks, shots and the special tricks of bosses and shamans.</summary>
    public partial class Enemy
    {
        const float SlamRadius = 3.4f, BlastRadius = 2.6f, ShotSpeed = 9f;

        float trickAt;

        void Slam()
        {
            WaveRpc(SlamRadius);
            foreach (IVictim victim in Victims.All.ToArray())
                if (victim.Targetable && Flat(victim) <= SlamRadius) HitTarget(victim, false);
            HitStructure();
            // The colossus opens its core after a blow: the moment to attack.
            stunUntil = Time.time + 1.6f;
        }

        void Explode()
        {
            WaveRpc(BlastRadius);
            foreach (IVictim victim in Victims.All.ToArray())
                if (victim.Targetable && Flat(victim) <= BlastRadius) HitTarget(victim, false);
            foreach (Enemy other in All.ToArray())
                if (other != this && !other.IsDead && Vector3.Distance(other.Chest, Chest) < BlastRadius) other.Damage(Power * 1.5f);
            HitStructure();
        }

        /// <summary>Buildings and the core are not in the list of victims.</summary>
        void HitStructure()
        {
            if (IsStructure(target) && IsAlive(target) && Flat(target) < stats.Range + 4f + (stats.Attack == Attack.Shot ? 10f : 0f))
                target.TakeHit(Power);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void WaveRpc(float radius)
        {
            Sfx.Play(Sound.Explosion, transform.position);
            Fx.Ring(transform.position, new Color(1f, 0.5f, 0.2f), radius, 0.35f);
            Fx.Burst(transform.position + Vector3.up * 0.3f, new Color(0.6f, 0.5f, 0.4f), 40, 5f, 0.1f);
        }

        void Shoot()
        {
            if (!IsAlive(target)) return;
            Vector3 from = Chest + transform.forward * 0.5f;
            Vector3 aim = (target.Chest - from).normalized;
            int count = kind.Value == EnemyKind.Lich ? 3 : 1;
            for (int i = 0; i < count; i++)
            {
                Vector3 velocity = Quaternion.Euler(0f, (i - (count - 1) / 2f) * 12f, 0f) * aim * ShotSpeed;
                Missile.AtVictims(from, velocity, stats.Shot, Power, this);
                ShotRpc(from, velocity);
            }
            if (kind.Value == EnemyKind.Shaman) HealFriend();
            HitStructure();
        }

        [Rpc(SendTo.NotMe)]
        void ShotRpc(Vector3 from, Vector3 velocity) => Missile.Show(Fx.Ball, from, velocity, stats.Shot);

        void HealFriend()
        {
            Enemy worst = null;
            float share = 0.8f;
            foreach (Enemy other in All)
            {
                if (other.IsDead || other == this || other.Kind == EnemyKind.Dummy || Vector3.Distance(other.Chest, Chest) > 9f) continue;
                float left = other.health.Value / other.maxHealth.Value;
                if (left >= share) continue;
                share = left;
                worst = other;
            }
            if (worst == null) return;
            worst.health.Value = Mathf.Min(worst.maxHealth.Value, worst.health.Value + worst.maxHealth.Value * 0.2f);
            HealBeamRpc(worst.Chest);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void HealBeamRpc(Vector3 to)
        {
            Fx.Beam(Chest, to, new Color(0.4f, 1f, 0.4f), 0.5f, 0.1f);
            Sfx.Play(Sound.Heal, to, 0.4f);
        }

        void Trick()
        {
            if (!IsAlive(target) || Time.time < trickAt) return;
            trickAt = Time.time + (Has(State.Enraged) ? 8f : 12f);
            switch (kind.Value)
            {
                case EnemyKind.Boss:
                    World.Instance.SoundRpc(Sound.Growl, Chest);
                    Call(EnemyKind.Goblin, transform.right * 2f);
                    Call(EnemyKind.Goblin, transform.right * -2f);
                    break;
                case EnemyKind.Lich:
                    Call(EnemyKind.Skeleton, transform.right * 2f);
                    if (Flat(target) < 6f) Blink();
                    break;
                case EnemyKind.Troll:
                    // Throws a rock at those who keep the distance, roars at the others.
                    World.Instance.SoundRpc(Sound.Growl, Chest);
                    Vector3 hand = Chest + Vector3.up + transform.forward * 0.8f, way = (target.Chest - hand).normalized * 13f;
                    for (int i = -1; i <= 1; i++)
                    {
                        Vector3 velocity = Quaternion.Euler(0f, i * 10f, 0f) * way;
                        Missile.AtVictims(hand, velocity, stats.Shot, Power * 0.6f, this);
                        ShotRpc(hand, velocity);
                    }
                    break;
            }
        }

        void Call(EnemyKind helper, Vector3 offset)
        {
            if (NavMesh.SamplePosition(transform.position + offset, out NavMeshHit spot, 3f, NavMesh.AllAreas))
                World.Instance.Summon(helper, spot.position, breach, this);
        }

        void Blink()
        {
            Vector2 side = Random.insideUnitCircle.normalized * 7f;
            if (!NavMesh.SamplePosition(transform.position + new Vector3(side.x, 0f, side.y), out NavMeshHit spot, 3f, NavMesh.AllAreas)) return;
            BlinkRpc(Chest, spot.position);
            agent.Warp(spot.position);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void BlinkRpc(Vector3 from, Vector3 to)
        {
            Fx.Burst(from, stats.Shot, 30, 3f);
            Fx.Burst(to + Vector3.up, stats.Shot, 30, 3f);
            Sfx.Play(Sound.Ice, from);
        }
    }
}
