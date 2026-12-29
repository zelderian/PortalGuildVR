using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Guild
{
    public enum SquadOrder : byte { Follow, Hold, Attack, Retreat }

    /// <summary>Villagers: awakening, work, mood, friendship, gear and orders.</summary>
    public partial class World
    {
        const int MealTicks = 6;
        const float TalkPause = 60f;

        public readonly NetworkVariable<SquadOrder> Order = new();
        public readonly NetworkVariable<Vector3> OrderPoint = new();

        readonly Dictionary<int, float> nextTalk = new Dictionary<int, float>();
        readonly float[] produced = new float[Bundle.Kinds];
        int npcCount, nextId, mealTick;

        public int Capacity => Rules.Capacity(LevelOf(Building.House)) + CountOf(Structure.Tent);

        void UpdateVillagers()
        {
            bool meal = ++mealTick % MealTicks == 0;
            bool cheerful = false;
            foreach (Villager v in Villagers) cheerful |= v.Trait == Trait.Cheerful && v.State == VillagerState.Home;

            foreach (Villager v in Copy())
            {
                if (v.State == VillagerState.Guest) continue;
                if (meal) Eat(v, cheerful);
                if (v.State == VillagerState.Wounded)
                {
                    float speed = 1f + 0.5f * LevelOf(Building.Infirmary) + 0.5f * Workers(Work.Medic);
                    Change(v.Id, x =>
                    {
                        x.Timer -= IncomeInterval * speed;
                        if (x.Timer <= 0f) x.State = VillagerState.Home;
                        return x;
                    });
                    continue;
                }
                if (v.State == VillagerState.Home) Labour(v);
            }
            for (int i = 0; i < produced.Length; i++)
            {
                int whole = Mathf.FloorToInt(produced[i]);
                produced[i] -= whole;
                Add((Resource)i, whole);
            }
        }

        void Eat(Villager v, bool cheerful)
        {
            int portion = v.Trait == Trait.Glutton ? 2 : 1;
            bool fed = Count(Resource.Food) >= portion;
            if (fed) Add(Resource.Food, -portion);
            Cheer(v.Id, (fed ? 2 : -8) + (cheerful ? 1 : 0) + (v.Work == Work.Rest ? 2 : 0) + BannerMood);
        }

        void Labour(Villager v)
        {
            if (Portal.Value == PortalState.Breach || Daylight.IsNight) return;
            float rate = Rules.WorkRate(v);
            // Woodcutters, miners, gatherers and builders do real work with their own hands: see VillagerWork.cs.
            switch (v.Work)
            {
                case Work.Farmer: Produce(Resource.Food, Building.Farm, 1.6f); break;
                case Work.Scholar: Produce(Resource.Essence, Building.MageTower, 0.7f); break;

                case Work.Trainee when LevelOf(Building.Yard) > 0:
                    Change(v.Id, x => Rules.AddXp(x, 4 + 2 * LevelOf(Building.Yard), Roll));
                    return;
                case Work.Rest:
                    // Nobody is completely idle, so the settlement can always recover.
                    produced[(int)Resource.Wood] += 0.4f;
                    produced[(int)Resource.Food] += 0.4f;
                    break;
            }
            Change(v.Id, x => Rules.AddXp(x, 1, Roll));

            void Produce(Resource kind, Building where, float perTick)
            {
                int level = LevelOf(where);
                if (level > 0) produced[(int)kind] += rate * perTick * (1f + 0.25f * (level - 1));
            }
        }

        int Workers(Work work)
        {
            int count = 0;
            foreach (Villager v in Villagers) if (v.Work == work && v.State == VillagerState.Home) count++;
            return count;
        }

        // ---------- list helpers ----------

        List<Villager> Copy()
        {
            var copy = new List<Villager>(Villagers.Count);
            foreach (Villager v in Villagers) copy.Add(v);
            return copy;
        }

        public bool TryGet(int id, out Villager villager)
        {
            foreach (Villager v in Villagers)
                if (v.Id == id)
                {
                    villager = v;
                    return true;
                }
            villager = default;
            return false;
        }

        void Change(int id, Func<Villager, Villager> change)
        {
            for (int i = 0; i < Villagers.Count; i++)
                if (Villagers[i].Id == id)
                {
                    Villager updated = change(Villagers[i]);
                    if (!updated.Equals(Villagers[i])) Villagers[i] = updated;
                    return;
                }
        }

        void SetState(int id, VillagerState state, float timer = 0f) => Change(id, v =>
        {
            v.State = state;
            v.Timer = timer;
            return v;
        });

        /// <summary>Changes mood and friendship.</summary>
        public void Cheer(int id, int mood, int bond = 0) => Change(id, v =>
        {
            int floor = v.Trait == Trait.Lazy ? 50 : 0;
            v.Mood = Mathf.Clamp(v.Mood + mood, floor, 100);
            v.Bond = Mathf.Clamp(v.Bond + bond, 0, 100);
            return v;
        });

        public void Wound(int id) => SetState(id, VillagerState.Wounded, Rules.WoundTime);

        public void AddVillager() => AddVillager(null, false);

        /// <param name="from">Where the newcomer appears; the way home is on foot.</param>
        public int AddVillager(Vector3? from, bool awakened, bool guest = false)
        {
            var v = new Villager { Id = nextId, NameIndex = nextId - 1, Level = 1, Mood = 70, Trait = (Trait)UnityEngine.Random.Range(0, 7) };
            if (awakened)
            {
                v.Awakened = true;
                v.Rank = Rules.RollRank(Mathf.Lerp(0.3f, 1f, Roll()));
                v.Job = (Job)UnityEngine.Random.Range(0, 6);
            }
            if (guest)
            {
                v.State = VillagerState.Guest;
                v.Timer = Rules.GuestTime;
            }
            nextId++;
            Villagers.Add(v);
            SpawnNpc(v, from);
            return v.Id;
        }

        void RemoveVillager(int id)
        {
            for (int i = 0; i < Villagers.Count; i++)
                if (Villagers[i].Id == id)
                {
                    Villagers.RemoveAt(i);
                    break;
                }
            VillagerNpc npc = VillagerNpc.Find(id);
            if (npc != null) npc.NetworkObject.Despawn();
        }

        void SpawnNpc(Villager v, Vector3? from = null)
        {
            Transform[] spots = Places.Instance.villagerSpots;
            Vector3 spot = spots[npcCount++ % spots.Length].position;
            VillagerNpc npc = Instantiate(villagerPrefab, from ?? spot, Quaternion.Euler(0f, 180f, 0f));
            npc.Setup(v.Id, spot);
            npc.NetworkObject.Spawn();
        }

        /// <summary>A guest is not needed, or a villager is sent away.</summary>
        [Rpc(SendTo.Server)]
        public void SendAwayRpc(int id)
        {
            if (TryGet(id, out Villager v) && v.State is VillagerState.Guest or VillagerState.Home) RemoveVillager(id);
        }

        // ---------- requests from players ----------

        [Rpc(SendTo.Server)]
        public void AwakenRpc(int id)
        {
            if (!TryGet(id, out Villager v) || v.Awakened) return;
            if (!Pay(new Bundle(essence: Rules.AwakenCost))) return;
            v.Awakened = true;
            v.Rank = Rules.RollRank(Roll());
            v.Job = (Job)UnityEngine.Random.Range(0, 6);
            v.Mood = Mathf.Min(100, v.Mood + 15);
            v.Bond = Mathf.Min(100, v.Bond + 5);
            Change(id, _ => v);
            Say($"{v.Name} пробуждается: {Rules.Title(v.Job)}, ранг {v.Rank}!");
            AwakenedRpc(id, v.Rank);
            Progress(Deed.Awaken);
            Save();
        }

        [Rpc(SendTo.ClientsAndHost)]
        void AwakenedRpc(int id, Rank rank)
        {
            VillagerNpc npc = VillagerNpc.Find(id);
            if (npc == null) return;
            Sfx.Play(Sound.Awaken, npc.Chest);
            Fx.Burst(npc.Chest, Fx.RankColor(rank), 30 + 15 * (int)rank, 3f);
            Fx.Ring(npc.transform.position, Fx.RankColor(rank), 2f + (int)rank * 0.5f, 0.8f);
        }

        /// <summary>Calls a villager into the squad or lets them go.</summary>
        [Rpc(SendTo.Server)]
        public void SquadRpc(int id)
        {
            if (!TryGet(id, out Villager v) || !v.Awakened || raidStarted) return;
            if (v.State == VillagerState.Squad) SetState(id, VillagerState.Home);
            else if (v.State == VillagerState.Home)
            {
                int size = 0;
                foreach (Villager other in Villagers) if (other.State == VillagerState.Squad) size++;
                if (size >= Rules.SquadLimit) Say($"В отряде уже {Rules.SquadLimit}, больше нельзя");
                else if (v.Mood < 20) Say($"{v.Name} не хочет в бой: плохое настроение");
                else SetState(id, VillagerState.Squad);
            }
        }

        [Rpc(SendTo.Server)]
        public void WorkRpc(int id, Work work)
        {
            VillagerNpc npc = VillagerNpc.Find(id);
            if (npc != null) npc.WorkPlace = null;
            SetWork(id, work);
        }

        bool SetWork(int id, Work work)
        {
            if (!TryGet(id, out Villager v) || v.State == VillagerState.Guest) return false;
            if (v.Work == work) return true;
            if (!HasRoom(work))
            {
                Say("Там нет свободных мест: построй или улучши здание");
                return false;
            }
            Change(id, x =>
            {
                x.Work = work;
                return x;
            });
            if (work != Work.Rest) Progress(Deed.Assign);
            return true;
        }

        /// <summary>Order to gather around a place. Without a node the villager keeps the work and only moves.</summary>
        [Rpc(SendTo.Server)]
        public void GatherHereRpc(int id, Work work, Vector3 place)
        {
            VillagerNpc npc = VillagerNpc.Find(id);
            if (npc == null || !SetWork(id, work)) return;
            if (TryGet(id, out Villager v) && v.State == VillagerState.Squad) SetState(id, VillagerState.Home);
            npc.WorkPlace = place;
            SoundRpc(Sound.Order, npc.Chest);
            Say($"{npc.Title}: {Rules.Title(work)}, место запомнил");
        }

        public bool HasRoom(Work work)
        {
            if (work is Work.Rest or Work.Builder or Work.Forager or Work.Guard) return true;
            // A forest needs no building, but a sawmill or a mine gives place for more hands.
            int slots = work is Work.Woodcutter or Work.Miner ? 2 : work == Work.Smelter ? 2 * (CountOf(Structure.Smelter) + CountOf(Structure.Bench)) : 0;
            foreach (Plot plot in Plots)
                if (plot.Works && Buildings.Info(plot.Type).Work == work) slots += Buildings.WorkSlots(plot.Level);
            int taken = 0;
            foreach (Villager v in Villagers) if (v.Work == work) taken++;
            return taken < slots;
        }

        [Rpc(SendTo.Server)]
        public void TalkRpc(int id)
        {
            if (nextTalk.TryGetValue(id, out float time) && Time.time < time) return;
            nextTalk[id] = Time.time + TalkPause;
            Cheer(id, 3, 2);
        }

        [Rpc(SendTo.Server)]
        public void TreatRpc(int id)
        {
            if (TryGet(id, out Villager v) && Pay(new Bundle(food: 5))) Cheer(id, 15, v.Trait == Trait.Glutton ? 8 : 5);
        }

        [Rpc(SendTo.Server)]
        public void FeastRpc()
        {
            if (!Pay(new Bundle(food: 4 * Villagers.Count))) return;
            foreach (Villager v in Copy()) Cheer(v.Id, 25, 3);
            Say("Пир! Все довольны");
            SoundRpc(Sound.Victory, Places.Instance.core.position);
        }

        [Rpc(SendTo.Server)]
        public void GearRpc(int id, bool armor)
        {
            if (!TryGet(id, out Villager v) || !v.Awakened) return;
            int tier = armor ? v.Armor : v.Weapon;
            if (tier >= Crafts.MaxGear) return;
            if (tier >= LevelOf(Building.Forge))
            {
                Say($"Нужна кузница уровня {tier + 1}");
                return;
            }
            if (!Pay(Crafts.Gear(tier))) return;
            Change(id, x =>
            {
                if (armor) x.Armor++;
                else x.Weapon++;
                return x;
            });
            Cheer(id, 5, 3);
            SoundRpc(Sound.Anvil, Places.Instance.Site(Buildings.ForgePlot).Chest);
        }

        [Rpc(SendTo.Server)]
        public void OrderRpc(SquadOrder order, Vector3 point)
        {
            Order.Value = order;
            OrderPoint.Value = point;
            SoundRpc(Sound.Order, point);
        }
    }
}
