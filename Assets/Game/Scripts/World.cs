using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Guild
{
    public enum PortalState { Closed, Open, Breach }

    /// <summary>
    /// Shared state of the settlement. The host decides everything, clients read it and send requests.
    /// This file: start, saving and stock. The rest is in WorldPortal, WorldVillagers, WorldBuildings, WorldStructures, WorldNature and Goals.
    /// </summary>
    public partial class World : NetworkBehaviour
    {
        const float IncomeInterval = 10f, SaveInterval = 60f;

        [SerializeField] Enemy enemyPrefab;
        [SerializeField] VillagerNpc villagerPrefab;

        public readonly NetworkVariable<FixedString128Bytes> Message = new();
        public readonly NetworkVariable<bool> Founded = new();    // the heart of the fort is awake
        public readonly NetworkVariable<Vector3> Landing = new(); // where everybody woke up the first time
        public NetworkList<int> Stock;
        public NetworkList<Plot> Plots;
        public NetworkList<Villager> Villagers;

        float incomeAt, saveAt;

        /// <summary>When this world appeared on this computer.</summary>
        public float Since { get; private set; }

        public static World Instance { get; private set; }

        static float Roll() => Random.value;

        void Awake()
        {
            Stock = new NetworkList<int>();
            Tiers = new NetworkList<int>();
            Plots = new NetworkList<Plot>();
            Villagers = new NetworkList<Villager>();
            Structures = new NetworkList<Placed>();
            Queues = new NetworkList<int>();
            Felled = new NetworkList<uint>();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            Since = Time.time;
            if (!IsServer) return;

            SaveData save = SaveStore.Load();
            foreach (int amount in save.Stock) Stock.Add(amount);
            foreach (Plot plot in save.Plots) Plots.Add(plot);
            foreach (int tier in save.Tiers) Tiers.Add(tier);
            Founded.Value = save.Founded;
            Landing.Value = save.Landed ? save.Landing : Relief.Landing(Roll);
            WeaponLevel.Value = save.WeaponLevel;
            Goal.Value = save.Goal;
            GoalProgress.Value = save.GoalProgress;
            nextStructure = save.NextStructure;
            foreach (Placed placed in save.Structures) Structures.Add(placed);
            for (int i = 0; i < Processes.Count; i++) Queues.Add(0);
            StartNature();
            Elements.Value = save.Elements;
            Potions.Value = save.Potions;
            closed = save.Closed;
            nextId = save.NextId;
            foreach (Villager saved in save.Villagers)
            {
                Villager v = saved;
                if (v.State == VillagerState.Guest) continue;
                if (v.State != VillagerState.Wounded) v.State = VillagerState.Home;
                Villagers.Add(v);
                SpawnNpc(v);
            }

            clock = FirstPortalDelay;
            incomeAt = Time.time + IncomeInterval;
            SpawnEnemy(EnemyKind.Dummy, Rank.E, Places.Instance.dummy.position, false);
            saveAt = Time.time + SaveInterval;
            Say(Founded.Value ? "С возвращением" : "Ты очнулся на незнакомом острове. С пустыми руками");
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer) Save();
            if (Instance == this) Instance = null;
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && IsSpawned && IsServer) Save(); // Quest may kill a sleeping app
        }

        void Save()
        {
            var data = new SaveData
            {
                WeaponLevel = WeaponLevel.Value, Elements = Elements.Value, Founded = Founded.Value, Landed = true, Landing = Landing.Value,
                Potions = Potions.Value, Closed = closed, NextId = nextId, Villagers = Copy(),
                Goal = Goal.Value, GoalProgress = GoalProgress.Value, NextStructure = nextStructure,
            };
            for (int i = 0; i < Tiers.Count; i++) data.Tiers[i] = Tiers[i];
            foreach (Placed placed in Structures) data.Structures.Add(placed);
            for (int i = 0; i < Stock.Count; i++) data.Stock[i] = Stock[i];
            foreach (Plot plot in Plots) data.Plots.Add(plot);
            SaveStore.Save(data);
        }

        /// <summary>One line for everybody. 128 bytes hold about 60 Russian letters, longer text is cut.</summary>
        void Say(string text)
        {
            var message = new FixedString128Bytes();
            foreach (char letter in text) if (message.Append(letter) != FormatError.None) break;
            Message.Value = message;
        }

        void Update()
        {
            if (!IsSpawned || !IsServer) return;
            UpdatePortal();
            UpdateTowers();
            UpdateStructures();
            UpdateNature();
            if (Time.time > saveAt)
            {
                saveAt = Time.time + SaveInterval;
                Save();
            }
            if (Time.time < incomeAt) return;
            // Once per interval, to keep network traffic low.
            incomeAt = Time.time + IncomeInterval;
            UpdateVillagers();
        }

        // ---------- stock ----------

        public int Count(Resource kind) => (int)kind < Stock.Count ? Stock[(int)kind] : 0;

        public bool CanPay(Bundle cost)
        {
            for (int i = 0; i < Bundle.Kinds; i++) if (Count((Resource)i) < cost[i]) return false;
            return true;
        }

        bool Pay(Bundle cost)
        {
            if (!CanPay(cost))
            {
                Say($"Не хватает: нужно {cost}");
                return false;
            }
            for (int i = 0; i < Bundle.Kinds; i++) if (cost[i] != 0) Stock[i] -= cost[i];
            return true;
        }

        public void Add(Bundle loot)
        {
            for (int i = 0; i < Bundle.Kinds; i++) if (loot[i] != 0) Stock[i] += loot[i];
        }

        public void Add(Resource kind, int amount)
        {
            if (amount != 0) Stock[(int)kind] = Mathf.Max(0, Stock[(int)kind] + amount);
        }

        // ---------- the fort and places to return to ----------

        /// <summary>Somebody paid the old heart: people come, buildings and portals begin.</summary>
        [Rpc(SendTo.Server)]
        public void FoundRpc()
        {
            if (Founded.Value || !Pay(Crafts.Heart)) return;
            Founded.Value = true;
            Plots[Buildings.ForgePlot] = new Plot { Type = Building.Forge, Level = 1, Health = Buildings.Health(1) };
            for (int i = 0; i < 3; i++) AddVillager();
            clock = FirstPortalDelay;
            guestAt = Time.time + FirstGuest;
            Say("Сердце крепости проснулось! К нему идут люди");
            BuiltRpc(Places.Instance.core.position + Vector3.up * 2f);
            SoundRpc(Sound.Victory, Vector3.zero);
            Progress(Deed.Found);
            Save();
        }

        /// <summary>The nearest tent, otherwise the fort, otherwise the place of the first awakening.</summary>
        public Vector3 ReturnPoint(Vector3 from)
        {
            float nearest = float.MaxValue;
            Vector3 best = Founded.Value ? Places.Instance.home.position : Landing.Value;
            foreach (Placed placed in Structures)
            {
                float far = Victims.Flat(placed.Position - from).sqrMagnitude;
                if (!placed.Built || placed.Type != Structure.Tent || far >= nearest) continue;
                nearest = far;
                best = placed.Position + placed.Rotation * new Vector3(0f, 0f, 2.2f);
            }
            return Relief.At(best);
        }

        // ---------- healing ----------

        /// <summary>Heals players and villagers around a point.</summary>
        [Rpc(SendTo.Server)]
        public void HealAreaRpc(Vector3 center, float radius, float amount) => HealArea(center, radius, amount);

        public void HealArea(Vector3 center, float radius, float amount)
        {
            foreach (IVictim victim in Victims.All)
                if (victim is IHealable patient && Victims.Flat(victim.Chest - center).magnitude < radius) patient.Heal(amount);
        }
    }
}
