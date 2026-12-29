using System;
using Unity.Netcode;
using UnityEngine;

namespace Guild
{
    public enum Rank { E, D, C, B, A, S }
    public enum Job { Fighter, Mage, Smith, Guardian, Archer, Healer }
    public enum VillagerState { Home, Squad, Raid, Wounded, Guest }
    public enum Work : byte { Rest, Farmer, Woodcutter, Miner, Scholar, Trainee, Medic, Builder, Forager, Smelter, Guard }
    public enum Trait : byte { Brave, Hardy, Diligent, Lazy, Clever, Glutton, Cheerful }

    /// <summary>One settler. Plain data: the same struct is saved to disk and sent over the network.</summary>
    [Serializable]
    public struct Villager : INetworkSerializeByMemcpy, IEquatable<Villager>
    {
        public int Id;
        public int NameIndex;
        public bool Awakened;
        public Rank Rank;
        public Job Job;
        public int Level;
        public int Xp;
        public VillagerState State;
        public float Timer;
        public Trait Trait;
        public Work Work;
        public int Mood;   // 0..100
        public int Bond;   // 0..100, friendship with players
        public int Weapon; // gear tiers 0..3
        public int Armor;

        public string Name => Rules.Names[NameIndex % Rules.Names.Length];

        public bool Equals(Villager o) =>
            Id == o.Id && NameIndex == o.NameIndex && Awakened == o.Awakened && Rank == o.Rank && Job == o.Job &&
            Level == o.Level && Xp == o.Xp && State == o.State && Timer == o.Timer && Trait == o.Trait && Work == o.Work &&
            Mood == o.Mood && Bond == o.Bond && Weapon == o.Weapon && Armor == o.Armor;

        public override bool Equals(object other) => other is Villager v && Equals(v);
        public override int GetHashCode() => Id;
    }

    /// <summary>Balance numbers and formulas of the settlement. No scene access, covered by tests.</summary>
    public static class Rules
    {
        public static readonly string[] Names =
        {
            "Ярик", "Мила", "Тихон", "Злата", "Борис", "Веда", "Савва", "Лада", "Прохор", "Агата", "Игнат", "Рада",
            "Лукьян", "Нежана", "Дан", "Ульяна", "Фрол", "Искра", "Гордей", "Майя",
        };

        static readonly float[] RankChance = { 0.45f, 0.27f, 0.16f, 0.08f, 0.03f, 0.01f };

        public const int AwakenCost = 5;
        public const int BaseCapacity = 4;
        public const int CapacityPerHouse = 2;
        public const float CoreHealth = 500f;
        public const float WoundTime = 90f;
        public const float SquadRaidTime = 30f;
        public const int SquadLimit = 4;
        public const float BleedTime = 25f;
        public const int AbilityLevel = 3;
        public const int RescueBond = 50;
        public const int InviteCost = 8;      // food for a guest who stays
        public const float GuestTime = 180f;  // a guest waits for an answer

        /// <param name="roll">Random number 0..1.</param>
        public static Rank RollRank(float roll)
        {
            for (int i = 0; i < RankChance.Length; i++)
            {
                if (roll < RankChance[i]) return (Rank)i;
                roll -= RankChance[i];
            }
            return Rank.E;
        }

        /// <summary>Unhappy villagers do 75% of their best, happy ones 125%.</summary>
        public static float MoodScale(int mood) => 0.75f + 0.5f * Mathf.Clamp01(mood / 100f);

        public static float Power(Villager v)
        {
            if (!v.Awakened) return 0f;
            float power = 10f * Mathf.Pow(1.6f, (int)v.Rank) * (1f + 0.1f * (v.Level - 1)) * (1f + 0.2f * v.Weapon) * MoodScale(v.Mood);
            if (v.Trait == Trait.Brave) power *= 1.15f;
            if (v.Trait == Trait.Glutton) power *= 1.2f;
            return power * v.Job switch { Job.Smith => 0.7f, Job.Guardian => 0.7f, Job.Healer => 0.5f, _ => 1f };
        }

        public static float Toughness(Villager v)
        {
            float health = (60f + 8f * v.Level) * Mathf.Pow(1.3f, (int)v.Rank) * (1f + 0.25f * v.Armor);
            if (v.Trait == Trait.Hardy) health *= 1.3f;
            return v.Job == Job.Guardian ? health * 1.8f : health;
        }

        public static int XpToNext(int level) => 20 * level;

        /// <summary>
        /// Every fifth level may raise the rank. The lowest rank has the best chance,
        /// so an E villager is a late bloomer and not garbage.
        /// </summary>
        public static Villager AddXp(Villager v, int amount, Func<float> random)
        {
            if (!v.Awakened) return v;
            v.Xp += v.Trait == Trait.Clever ? amount + (amount + 1) / 2 : amount;
            while (v.Xp >= XpToNext(v.Level))
            {
                v.Xp -= XpToNext(v.Level);
                v.Level++;
                float chance = v.Rank == Rank.E ? 0.6f : 0.25f;
                if (v.Level % 5 == 0 && v.Rank < Rank.S && random() < chance) v.Rank++;
            }
            return v;
        }

        /// <summary>Output of one worker per income tick, before the building bonus.</summary>
        public static float WorkRate(Villager v)
        {
            float rate = (1f + 0.4f * (int)v.Rank + 0.05f * (v.Level - 1)) * MoodScale(v.Mood);
            if (!v.Awakened) rate *= 0.5f;
            if (v.Trait == Trait.Diligent) rate *= 1.3f;
            if (v.Trait == Trait.Lazy) rate *= 0.8f;
            return Suits(v.Job, v.Work) && v.Awakened ? rate * 1.5f : rate;
        }

        public static bool Suits(Job job, Work work) => work switch
        {
            Work.Miner or Work.Builder or Work.Smelter => job == Job.Smith,
            Work.Woodcutter => job is Job.Fighter or Job.Guardian,
            Work.Farmer or Work.Forager => job is Job.Archer or Job.Healer,
            Work.Guard => job is Job.Guardian or Job.Fighter or Job.Archer,
            Work.Scholar => job == Job.Mage,
            Work.Medic => job == Job.Healer,
            _ => false,
        };

        public static float PortalPower(Rank rank) => 20f * Mathf.Pow(1.8f, (int)rank);

        public static float SquadChance(float squadPower, Rank portal) =>
            squadPower <= 0f ? 0f : Mathf.Clamp(0.6f * squadPower / PortalPower(portal), 0.05f, 0.95f);

        /// <summary>Portals get stronger as the settlement closes more of them.</summary>
        public static Rank NextPortal(int closed, float roll)
        {
            int top = Mathf.Min(closed / 3, (int)Rank.S);
            return (Rank)Mathf.Clamp(Mathf.FloorToInt(roll * (top + 1)), 0, top);
        }

        public static float EnemyHealthScale(Rank rank) => Mathf.Pow(1.35f, (int)rank);
        public static float EnemyDamageScale(Rank rank) => Mathf.Pow(1.25f, (int)rank);

        public static Bundle Reward(Rank rank) =>
            new Bundle(ore: 12, wood: 10, food: 10, essence: 8) * (1 + (int)rank) + new Bundle(crystal: (int)rank / 2);

        public static Bundle ChestReward(Rank rank) => new Bundle(ore: 6, essence: 6, crystal: 1) + new Bundle(ore: 4, essence: 3) * (int)rank;

        public static float WeaponScale(int level) => 1f + 0.2f * level;

        /// <summary>Walls reduce damage to the core.</summary>
        public static float CoreDamageScale(int walls) => 1f - 0.2f * walls;

        public static int Capacity(int houseLevels) => BaseCapacity + CapacityPerHouse * houseLevels;

        public static string Title(Job job) => job switch
        {
            Job.Fighter => "боец", Job.Mage => "маг", Job.Smith => "кузнец", Job.Guardian => "страж", Job.Archer => "лучник", _ => "целитель",
        };

        public static string Ability(Job job) => job switch
        {
            Job.Fighter => "вихрь: бьёт всех вокруг", Job.Mage => "огненный взрыв", Job.Smith => "оглушающий удар",
            Job.Guardian => "вызов: мобы бьют его, а не тебя", Job.Archer => "двойной выстрел", _ => "волна лечения",
        };

        public static string Title(Work work) => work switch
        {
            Work.Farmer => "фермер", Work.Woodcutter => "лесоруб", Work.Miner => "рудокоп", Work.Scholar => "учёный",
            Work.Trainee => "тренируется", Work.Medic => "лекарь", Work.Builder => "строитель", Work.Forager => "собиратель",
            Work.Smelter => "плавильщик", Work.Guard => "дозорный", _ => "отдыхает",
        };

        public static string Title(Trait trait) => trait switch
        {
            Trait.Brave => "храбрый: +15% силы", Trait.Hardy => "крепкий: +30% здоровья", Trait.Diligent => "трудяга: +30% к работе",
            Trait.Lazy => "лентяй: -20% к работе, но всегда доволен", Trait.Clever => "смышлёный: +50% опыта",
            Trait.Glutton => "обжора: ест вдвое, +20% силы", _ => "весельчак: поднимает настроение другим",
        };
    }
}
