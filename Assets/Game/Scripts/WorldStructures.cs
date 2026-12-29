using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Guild
{
    /// <summary>Structures placed by players: walls, camps, smelting and sawing, defence.</summary>
    public partial class World
    {
        const float TurretRange = 14f, TurretPause = 1.8f, FireRange = 4f;
        const int BannerMax = 3;

        public static readonly Bundle Stew = new(food: 3, herb: 1);

        public NetworkList<Placed> Structures;
        public NetworkList<int> Queues; // portions waiting, in Process order

        readonly float[] processing = new float[Processes.Count];
        readonly Dictionary<int, float> turretReady = new Dictionary<int, float>();
        int nextStructure = 1;
        float structureTick;

        /// <summary>Portions of sawing or smelting that wait.</summary>
        public int Queue(int process) => process < Queues.Count ? Queues[process] : 0;

        public bool TryGetStructure(int id, out Placed found)
        {
            foreach (Placed placed in Structures)
                if (placed.Id == id)
                {
                    found = placed;
                    return true;
                }
            found = default;
            return false;
        }

        public int CountOf(Structure type)
        {
            int count = 0;
            foreach (Placed placed in Structures) if (placed.Type == type && placed.Built) count++;
            return count;
        }

        void Change(Placed updated)
        {
            for (int i = 0; i < Structures.Count; i++)
                if (Structures[i].Id == updated.Id)
                {
                    Structures[i] = updated;
                    return;
                }
        }

        void RemoveStructure(int id)
        {
            for (int i = 0; i < Structures.Count; i++)
                if (Structures[i].Id == id)
                {
                    Structures.RemoveAt(i);
                    return;
                }
        }

        // ---------- requests ----------

        /// <summary>Puts a blueprint. Paid at once, finished with the hammer or by builders.</summary>
        [Rpc(SendTo.Server)]
        public void PlaceRpc(Structure type, Vector3 position, float yaw)
        {
            StructureInfo info = Constructions.Info(type);
            if (Structures.Count >= Constructions.Limit)
            {
                Say("Построек слишком много, разбери лишние");
                return;
            }
            if (!Placement.Free(type, position, yaw))
            {
                Say("Здесь нет места");
                return;
            }
            if (!Pay(info.Cost)) return;
            Structures.Add(new Placed { Id = nextStructure++, Type = type, Position = position, Yaw = yaw, Health = info.Health });
            SoundRpc(Sound.Chop, position);
        }

        [Rpc(SendTo.Server)]
        public void HammerStructureRpc(int id, bool strong) => BuildStructure(id, strong ? 2 : 1);

        /// <summary>Host only.</summary>
        public void BuildStructure(int id, int hits)
        {
            if (!TryGetStructure(id, out Placed placed)) return;
            StructureInfo info = Constructions.Info(placed.Type);
            if (placed.Built)
            {
                placed.Health = Mathf.Min(info.Health, placed.Health + info.Health * 0.2f * hits);
                Change(placed);
                return;
            }
            placed.Hits += hits;
            placed.Built = placed.Hits >= info.Hits;
            Change(placed);
            if (!placed.Built) return;
            Say($"Готово: {info.Title}");
            Progress(Deed.Build, (int)placed.Type);
            Save();
        }

        [Rpc(SendTo.Server)]
        public void RemoveStructureRpc(int id)
        {
            if (!TryGetStructure(id, out Placed placed)) return;
            Add(Constructions.Info(placed.Type).Cost * (placed.Built ? 0.5f : 1f));
            RemoveStructure(id);
            SoundRpc(Sound.Collapse, placed.Position);
        }

        /// <summary>Host only.</summary>
        public void DamageStructure(int id, float damage)
        {
            if (!TryGetStructure(id, out Placed placed) || !placed.Built) return;
            placed.Health -= damage;
            if (placed.Health > 0f)
            {
                Change(placed);
                return;
            }
            RemoveStructure(id);
            Say($"{Constructions.Info(placed.Type).Title}: сломано!");
            SoundRpc(Sound.Collapse, placed.Position);
        }

        /// <summary>Puts several portions into the queue of the smelter or the bench.</summary>
        [Rpc(SendTo.Server)]
        public void ProcessRpc(Process process, int count)
        {
            ProcessInfo info = Processes.Info(process);
            if (CountOf(info.Station) == 0) return;
            count = Mathf.Min(count, Processes.MaxQueue - Queues[(int)process]);
            if (count <= 0 || !Pay(info.In * count)) return;
            Queues[(int)process] += count;
        }

        /// <summary>A bowl of stew for the player who asks.</summary>
        [Rpc(SendTo.Server)]
        public void EatRpc(RpcParams rpc = default)
        {
            NetworkPlayer player = NetworkPlayer.Of(rpc.Receive.SenderClientId);
            if (player == null || CountOf(Structure.Kettle) == 0 || !Pay(Stew)) return;
            player.Heal(100f);
            player.FeedRpc();
        }

        // ---------- work of structures, host only ----------

        void UpdateStructures()
        {
            for (int i = 0; i < Processes.Count; i++)
            {
                if (Queues[i] <= 0) continue;
                ProcessInfo info = Processes.Info((Process)i);
                int stations = CountOf(info.Station);
                if (stations == 0) continue;
                processing[i] += Time.deltaTime * stations * (1f + 0.6f * Workers(Work.Smelter));
                if (processing[i] < info.Time) continue;
                processing[i] = 0f;
                Queues[i]--;
                Add(info.Out);
                for (int kind = 0; kind < Bundle.Kinds; kind++) if (info.Out[kind] > 0) Progress(Deed.Make, kind, info.Out[kind]);
            }

            structureTick -= Time.deltaTime;
            if (structureTick > 0f) return;
            structureTick = 0.5f;
            foreach (Placed placed in Structures)
            {
                if (!placed.Built) continue;
                switch (placed.Type)
                {
                    case Structure.Campfire:
                        Warm(placed.Position);
                        break;
                    case Structure.Spikes:
                        foreach (Enemy enemy in Enemy.All.ToArray())
                            if (!enemy.IsDead && enemy.Kind != EnemyKind.Dummy && Victims.Flat(enemy.transform.position - placed.Position).magnitude < 1.5f) enemy.Damage(7f);
                        break;
                    case Structure.Turret:
                        if (turretReady.TryGetValue(placed.Id, out float ready) && Time.time < ready) break;
                        Vector3 top = placed.Position + Vector3.up * 1.8f;
                        Enemy target = Enemy.Nearest(top, TurretRange);
                        if (target == null || !Victims.Sees(top, target.Chest)) break;
                        turretReady[placed.Id] = Time.time + TurretPause;
                        NetworkPlayer.ShowArrow(top, target.Chest);
                        target.Damage(16f);
                        break;
                }
            }
        }

        static void Warm(Vector3 center)
        {
            foreach (IVictim victim in Victims.All)
            {
                if (Victims.Flat(victim.Chest - center).magnitude > FireRange) continue;
                if (victim is VillagerNpc npc) npc.Heal(2f);
                else if (victim is NetworkPlayer { HealthShare: < 0.99f } player) player.WarmRpc(3f);
            }
        }

        /// <summary>Light scares the raiders of the night away.</summary>
        public bool LitNear(Vector3 place, float range)
        {
            foreach (Placed placed in Structures)
                if (placed.Built && placed.Type == Structure.Torch && Victims.Flat(placed.Position - place).magnitude < range) return true;
            return false;
        }

        /// <summary>Banners of the settlement make meals merrier.</summary>
        int BannerMood => Mathf.Min(BannerMax, CountOf(Structure.Banner));
    }
}
