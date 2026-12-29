using UnityEngine;

namespace Guild
{
    /// <summary>Orders of the local player to the squad.</summary>
    public static class Squad
    {
        const float Range = 30f;

        public static int Size
        {
            get
            {
                int size = 0;
                if (World.Instance != null) foreach (Villager v in World.Instance.Villagers) if (v.State == VillagerState.Squad) size++;
                return size;
            }
        }

        /// <summary>Order for the place the player looks at.</summary>
        public static void Command(SquadOrder order)
        {
            Transform head = Camera.main.transform;
            Command(order, head.position, head.forward);
        }

        public static void Command(SquadOrder order, Vector3 from, Vector3 direction)
        {
            if (World.Instance == null || PlayerBody.Local == null) return;
            Vector3 feet = PlayerBody.Local.HeadPosition + Vector3.down * 1.5f;
            Vector3 point = feet;
            if (order is SquadOrder.Attack or SquadOrder.Hold
                && Physics.Raycast(from, direction, out RaycastHit hit, Range, Victims.WorldMask | Victims.EnemyMask, QueryTriggerInteraction.Ignore))
            {
                var enemy = hit.collider.GetComponentInParent<Enemy>();
                point = enemy != null ? enemy.transform.position : hit.point;
            }
            World.Instance.OrderRpc(order, point);
            Fx.Ring(point, Tint(order), 1.2f, 0.6f);
            Fx.Number(from + direction * 1.5f, Title(order), Tint(order), 0.8f);
        }

        static Color Tint(SquadOrder order) => order switch
        {
            SquadOrder.Attack => new Color(1f, 0.35f, 0.25f), SquadOrder.Hold => new Color(1f, 0.85f, 0.3f),
            SquadOrder.Retreat => new Color(0.7f, 0.7f, 0.8f), _ => new Color(0.4f, 1f, 0.6f),
        };

        public static string Title(SquadOrder order) => order switch
        {
            SquadOrder.Attack => "В атаку!", SquadOrder.Hold => "Держать здесь!", SquadOrder.Retreat => "Назад!", _ => "За мной!",
        };
    }
}
