using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Guild
{
    /// <summary>Something enemies can attack: player, villager, building or the core. Used on the host only.</summary>
    public interface IVictim
    {
        Vector3 Chest { get; }
        bool Targetable { get; }
        void TakeHit(float damage);
    }

    public interface IHealable
    {
        void Heal(float amount);
    }

    /// <summary>Everything the host must know about one hit on an enemy.</summary>
    public struct Hit : INetworkSerializeByMemcpy
    {
        public float Damage, Stun, Bleed;
        public Vector3 Push, From;
        public Element Element;
        public bool Magic, BreaksShield;
    }

    /// <summary>One contact of a held weapon with something.</summary>
    public struct Blow
    {
        public Weapon Weapon;
        public float Power; // 0..1
        public Vector3 Direction, Point;
        public Swing Swing;
    }

    /// <summary>Something a held weapon can strike.</summary>
    public interface IHittable
    {
        /// <returns>False when this weapon does nothing here.</returns>
        bool Strike(Blow blow);
    }

    public static class Victims
    {
        public const int EnemyMask = 1 << 10, WorldMask = 1; // layers "Enemy" and "Default"

        /// <summary>Players and villagers. Buildings and the core are chosen separately.</summary>
        public static readonly List<IVictim> All = new List<IVictim>();

        public static IVictim Nearest(Vector3 from, float range)
        {
            IVictim best = null;
            foreach (IVictim victim in All)
            {
                if (!victim.Targetable) continue;
                float distance = Flat(victim.Chest - from).magnitude;
                // A guardian who calls enemies out looks three times closer.
                if (victim is VillagerNpc { Taunting: true }) distance /= 3f;
                if (distance >= range) continue;
                range = distance;
                best = victim;
            }
            return best;
        }

        public static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        public static bool Sees(Vector3 from, Vector3 to) => !Physics.Linecast(from, to, WorldMask, QueryTriggerInteraction.Ignore);

        public static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
        {
            Vector3 line = b - a;
            float t = line.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector3.Dot(point - a, line) / line.sqrMagnitude);
            return Vector3.Distance(point, a + line * t);
        }

        /// <summary>Shortest distance between two segments, precise enough for blocking.</summary>
        public static float SegmentDistance(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            float best = float.MaxValue;
            for (int i = 0; i <= 8; i++) best = Mathf.Min(best, DistanceToSegment(Vector3.Lerp(a, b, i / 8f), c, d));
            return best;
        }
    }
}
