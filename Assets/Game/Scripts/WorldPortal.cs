using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace Guild
{
    /// <summary>Portals, raids with players, raids of the squad alone, breaches.</summary>
    public partial class World
    {
        const float FirstPortalDelay = 60f, PortalDelay = 90f, PortalLifetime = 240f, VictoryTime = 120f, VictoryPause = 3f;

        public readonly NetworkVariable<float> Core = new(Rules.CoreHealth);
        public readonly NetworkVariable<PortalState> Portal = new();
        public readonly NetworkVariable<Rank> PortalRank = new();
        public readonly NetworkVariable<Theme> PortalTheme = new();
        public readonly NetworkVariable<int> Seconds = new();
        public readonly NetworkVariable<int> MobsLeft = new();
        public readonly NetworkVariable<bool> SquadInside = new();
        public readonly NetworkVariable<bool> RaidWon = new();
        public readonly NetworkVariable<bool> ChestOpened = new();

        readonly List<Enemy> raidMobs = new List<Enemy>();
        readonly List<Enemy> breachMobs = new List<Enemy>();
        float clock, squadTimer, finishAt;
        bool raidStarted;
        int closed;

        public bool CanEnterPortal => Portal.Value == PortalState.Open && !SquadInside.Value && !RaidWon.Value;

        void UpdatePortal()
        {
            if (!Founded.Value) return; // the fort sleeps
            raidMobs.RemoveAll(m => m == null || m.IsDead);
            breachMobs.RemoveAll(m => m == null || m.IsDead);

            switch (Portal.Value)
            {
                case PortalState.Closed:
                    clock -= Time.deltaTime;
                    if (clock <= 0f) OpenPortal(Rules.NextPortal(closed, Roll()));
                    break;
                case PortalState.Open when SquadInside.Value:
                    squadTimer -= Time.deltaTime;
                    if (squadTimer <= 0f) ResolveSquadRaid();
                    break;
                case PortalState.Open when RaidWon.Value:
                    // Time to open the chest; ends as soon as everybody has left.
                    if (Time.time < finishAt - VictoryTime + VictoryPause || (NetworkPlayer.InRaid() != null && Time.time < finishAt)) break;
                    ReturnHomeRpc();
                    ClosePortal();
                    break;
                case PortalState.Open when raidStarted && raidMobs.Count == 0:
                    WinRaid();
                    break;
                case PortalState.Open:
                    if (NetworkPlayer.InRaid() != null) break; // the clock waits for the raid
                    clock -= Time.deltaTime;
                    if (clock <= 0f) StartBreach();
                    break;
                case PortalState.Breach when breachMobs.Count == 0:
                    GiveReward("Прорыв отбит", 0.6f);
                    foreach (Villager v in Copy()) Cheer(v.Id, 10);
                    ClosePortal();
                    break;
            }
            Seconds.Value = Mathf.Max(0, Mathf.CeilToInt(SquadInside.Value ? squadTimer : RaidWon.Value ? finishAt - Time.time : clock));
            MobsLeft.Value = raidMobs.Count + breachMobs.Count;
        }

        public void OpenPortal(Rank rank) => OpenPortal(rank, (Theme)Random.Range(0, 3));

        public void OpenPortal(Rank rank, Theme theme)
        {
            PortalRank.Value = rank;
            PortalTheme.Value = theme;
            Portal.Value = PortalState.Open;
            clock = PortalLifetime;
            Say($"Открылся портал: {Bestiary.Title(theme)}, ранг {rank}");
            SoundRpc(Sound.PortalOpen, Places.Instance.portal.position);
        }

        /// <summary>For players who do not want to wait.</summary>
        [Rpc(SendTo.Server)]
        public void CallPortalRpc()
        {
            if (Founded.Value && Portal.Value == PortalState.Closed) clock = 0f;
        }

        public void StartBreach()
        {
            ClearRaid();
            Portal.Value = PortalState.Breach;
            Core.Value = Rules.CoreHealth;
            Say("ПРОРЫВ! Защищай сердце поселения");
            SoundRpc(Sound.Horn, Places.Instance.core.position);
            List<EnemyKind> band = Bestiary.Band(PortalTheme.Value, PortalRank.Value, Bestiary.BreachSize(PortalRank.Value), Roll);
            if (PortalRank.Value >= Rank.C) band.Add(Bestiary.BossOf(PortalTheme.Value));
            for (int i = 0; i < band.Count; i++)
            {
                Vector3 position = Places.Instance.portal.position + Quaternion.Euler(0f, i * 47f, 0f) * Vector3.back * 1.8f;
                breachMobs.Add(SpawnEnemy(band[i], PortalRank.Value, position, true, Bestiary.RollElite(PortalRank.Value, Roll)));
            }
        }

        void WinRaid()
        {
            RaidWon.Value = true;
            finishAt = Time.time + VictoryTime;
            GiveReward("Рейд пройден", 1f);
            SoundRpc(Sound.Victory, Vector3.zero);
            foreach (Villager v in Copy())
            {
                if (v.State != VillagerState.Squad) continue;
                Change(v.Id, x => Rules.AddXp(x, 40, Roll));
                Cheer(v.Id, 10, 5);
            }
        }

        void ClosePortal()
        {
            ClearRaid();
            foreach (Enemy mob in breachMobs) if (mob != null && mob.IsSpawned) mob.NetworkObject.Despawn();
            breachMobs.Clear();
            Portal.Value = PortalState.Closed;
            clock = PortalDelay;
            closed++;
            Core.Value = Rules.CoreHealth;
            Progress(Deed.Close);
            // The squad stays chosen for the next raid.
            if (Villagers.Count < Capacity) AddVillager();
            Save();
        }

        void ClearRaid()
        {
            foreach (Enemy mob in raidMobs) if (mob != null && mob.IsSpawned) mob.NetworkObject.Despawn();
            raidMobs.Clear();
            raidStarted = false;
            RaidWon.Value = false;
            ChestOpened.Value = false;
            Order.Value = SquadOrder.Follow;
        }

        void GiveReward(string title, float scale)
        {
            Bundle reward = Rules.Reward(PortalRank.Value) * scale;
            Add(reward);
            Say($"{title}! +{reward}");
        }

        /// <summary>A player walked into the portal.</summary>
        [Rpc(SendTo.Server)]
        public void EnterPortalRpc()
        {
            if (!CanEnterPortal || raidStarted) return;
            raidStarted = true;
            DungeonMap map = Places.Instance.Dungeon(PortalTheme.Value);
            int count = Mathf.Min(map.mobSpots.Length, Bestiary.RaidSize(PortalRank.Value));
            List<EnemyKind> band = Bestiary.Band(PortalTheme.Value, PortalRank.Value, count, Roll);
            for (int i = 0; i < count; i++)
                raidMobs.Add(SpawnEnemy(band[i], PortalRank.Value, map.mobSpots[i].position, false, Bestiary.RollElite(PortalRank.Value, Roll)));
            raidMobs.Add(SpawnEnemy(Bestiary.BossOf(PortalTheme.Value), PortalRank.Value, map.bossSpot.position, false));
            Say("Зачисти подземелье и убей вожака. Где-то здесь есть сундук");
        }

        /// <summary>Mobs called by a boss belong to the same fight.</summary>
        public void Summon(EnemyKind kind, Vector3 position, bool breach, Enemy parent)
        {
            if (parent.Lair != null)
            {
                CallWild(kind, position, parent);
                return;
            }
            List<Enemy> side = breach ? breachMobs : raidMobs;
            if (side.Count < 14) side.Add(SpawnEnemy(kind, parent.Rank, position, breach));
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ReturnHomeRpc()
        {
            if (PlayerBody.Local != null) PlayerBody.Local.LeaveDungeon();
        }

        /// <param name="position">Zero means "right here", for news that everybody must hear.</param>
        [Rpc(SendTo.ClientsAndHost)]
        public void SoundRpc(Sound sound, Vector3 position) => Sfx.Play(sound, position == Vector3.zero ? Sfx.Ear : position);

        /// <param name="lair">Wild mobs live around this place and do not run far from it.</param>
        public Enemy SpawnEnemy(EnemyKind kind, Rank rank, Vector3 position, bool breach, Elite elite = Elite.None, Vector3? lair = null)
        {
            Enemy enemy = Instantiate(enemyPrefab, position, Quaternion.Euler(0f, 180f, 0f));
            enemy.Setup(kind, rank, breach, elite, lair);
            enemy.NetworkObject.Spawn();
            return enemy;
        }

        public void MobKilled(Enemy mob)
        {
            if (mob.Kind == EnemyKind.Dummy) return;
            EnemyStats stats = Bestiary.Stats(mob.Kind);
            Add(stats.Loot, stats.LootCount * (mob.Elite == Elite.None ? 1 : 3));
            Add(stats.Bonus);
            if (mob.Lair != null) Progress(Deed.Hunt, (int)mob.Kind);
        }

        [Rpc(SendTo.Server)]
        public void OpenChestRpc()
        {
            if (!raidStarted || ChestOpened.Value) return;
            ChestOpened.Value = true;
            Bundle loot = Rules.ChestReward(PortalRank.Value);
            Add(loot);
            Say($"Сундук: {loot}");
        }

        public void DamageCore(float damage)
        {
            if (Portal.Value != PortalState.Breach) return;
            Core.Value = Mathf.Max(0f, Core.Value - damage * Rules.CoreDamageScale(LevelOf(Building.Walls)));
            if (Core.Value > 0f) return;
            for (int i = 0; i < Stock.Count; i++) Stock[i] /= 2;
            foreach (Villager v in Copy()) Cheer(v.Id, -20);
            ClosePortal();
            Say("Сердце пало. Половина запасов потеряна");
        }

        // ---------- squad without players ----------

        public float SquadPower() => Power(VillagerState.Squad);

        float Power(VillagerState state)
        {
            float power = 0f, bonus = 1f;
            bool guardian = false, healer = false;
            foreach (Villager v in Villagers)
            {
                if (v.State != state) continue;
                power += Rules.Power(v);
                guardian |= v.Job == Job.Guardian;
                healer |= v.Job == Job.Healer;
            }
            // A guardian and a healer make the whole squad stronger.
            if (guardian) bonus += 0.15f;
            if (healer) bonus += 0.25f;
            return power * bonus;
        }

        /// <summary>Sends the squad into the portal without players.</summary>
        [Rpc(SendTo.Server)]
        public void SendSquadRpc()
        {
            if (!CanEnterPortal || raidStarted)
            {
                Say("Сейчас отряд отправить некуда");
                return;
            }
            float power = SquadPower();
            if (power <= 0f)
            {
                Say("Отряд пуст: позови пробуждённых жителей");
                return;
            }
            Say($"Отряд ушёл в портал. Шанс {Mathf.RoundToInt(Rules.SquadChance(power, PortalRank.Value) * 100f)}%");
            foreach (Villager v in Copy()) if (v.State == VillagerState.Squad) SetState(v.Id, VillagerState.Raid);
            SquadInside.Value = true;
            squadTimer = Rules.SquadRaidTime;
        }

        void ResolveSquadRaid()
        {
            List<Villager> squad = Copy().Where(v => v.State == VillagerState.Raid).ToList();
            bool won = Roll() < Rules.SquadChance(Power(VillagerState.Raid), PortalRank.Value);
            SquadInside.Value = false;
            foreach (Villager v in squad)
            {
                if (won) SetState(v.Id, VillagerState.Squad);
                else Wound(v.Id);
                Change(v.Id, x => Rules.AddXp(x, won ? 40 : 15, Roll));
                Cheer(v.Id, won ? 10 : -15);
            }
            if (!won)
            {
                Say("Отряд разбит и вернулся раненым");
                return;
            }
            foreach (EnemyKind kind in Bestiary.Band(PortalTheme.Value, PortalRank.Value, Bestiary.RaidSize(PortalRank.Value), Roll))
                Add(Bestiary.Stats(kind).Loot, Bestiary.Stats(kind).LootCount);
            GiveReward("Отряд победил", 1f);
            ClosePortal();
        }
    }
}
