using System;
using System.Collections.Generic;
using UnityEngine;

namespace Guild
{
    // New kinds go to the end: the number is an index of the visual in the prefab.
    public enum EnemyKind : byte
    {
        Dummy, Goblin, Brute, Boss, Archer, Wolf, Shaman, Bomber, Skeleton, Shieldbearer, Wraith, Imp, Lich, Colossus,
        Deer, Boar, Spider, Bat, Bandit, Marksman, Slime, Slimelet, Treant, Golem, Troll,
    }

    public enum Attack { None, Melee, Shot, Leap, Explode, Slam }
    public enum Theme : byte { Cave, Crypt, Ruins }
    public enum Elite : byte { None, Swift, Stone, Vampire, Fury }

    public class EnemyStats
    {
        public string Title;
        public float Health, Damage, Speed, Range = 1.3f, Windup = 0.6f, Recovery = 1f, Scale = 1f;
        public float MagicDamage = 1f, WeaponDamage = 1f; // how much gets through
        public Attack Attack = Attack.Melee;
        public bool Boss, Flies, FrontShield, LikesBuildings;
        public bool Timid, Calm; // runs away; fights only when hurt
        public Resource Loot;
        public int LootCount = 1;
        public Bundle Bonus; // one more kind of loot
        public Color Shot = new Color(1f, 0.6f, 0.2f);
    }

    /// <summary>Numbers of every mob and the composition of portals.</summary>
    public static class Bestiary
    {
        static readonly EnemyStats[] Table =
        {
            new() { Title = "Манекен", Health = 100, Attack = Attack.None },
            new() { Title = "Гоблин", Health = 50, Damage = 10, Speed = 2.8f, Range = 1.2f, Scale = 0.8f, Loot = Resource.Hide },
            new() { Title = "Громила", Health = 130, Damage = 24, Speed = 1.6f, Range = 1.6f, Windup = 0.9f, Recovery = 1.5f, Scale = 1.2f, LikesBuildings = true, Loot = Resource.Hide, LootCount = 2 },
            new() { Title = "Король гоблинов", Health = 420, Damage = 30, Speed = 2f, Range = 2.1f, Windup = 0.9f, Recovery = 1.2f, Scale = 1.6f, Boss = true, Loot = Resource.Fang, LootCount = 6 },
            new() { Title = "Гоблин-лучник", Health = 35, Damage = 9, Speed = 2.6f, Range = 10f, Windup = 0.9f, Recovery = 1.8f, Scale = 0.8f, Attack = Attack.Shot, Loot = Resource.Wood, LootCount = 2, Shot = new Color(0.8f, 0.75f, 0.6f) },
            new() { Title = "Волк", Health = 40, Damage = 12, Speed = 4.2f, Range = 3.6f, Windup = 0.45f, Recovery = 1.6f, Scale = 0.9f, Attack = Attack.Leap, Loot = Resource.Fang },
            new() { Title = "Шаман", Health = 55, Damage = 10, Speed = 2f, Range = 9f, Windup = 1f, Recovery = 2.2f, Scale = 0.9f, Attack = Attack.Shot, Loot = Resource.Essence, LootCount = 3, Shot = new Color(0.4f, 1f, 0.4f) },
            new() { Title = "Подрывник", Health = 30, Damage = 35, Speed = 3.6f, Range = 1.6f, Windup = 1.1f, Scale = 0.75f, Attack = Attack.Explode, LikesBuildings = true, Loot = Resource.Ore, LootCount = 2 },
            new() { Title = "Скелет", Health = 45, Damage = 12, Speed = 2.2f, Range = 1.4f, Windup = 0.55f, Loot = Resource.Ore },
            new() { Title = "Щитоносец", Health = 80, Damage = 16, Speed = 1.7f, Range = 1.4f, Windup = 0.7f, Recovery = 1.3f, Scale = 1.05f, FrontShield = true, Loot = Resource.Ore, LootCount = 2 },
            new() { Title = "Призрак", Health = 50, Damage = 14, Speed = 2.4f, Range = 1.4f, Windup = 0.5f, Flies = true, WeaponDamage = 0.4f, MagicDamage = 1.5f, Loot = Resource.Essence, LootCount = 2 },
            new() { Title = "Бес", Health = 35, Damage = 11, Speed = 3f, Range = 9f, Windup = 0.7f, Recovery = 1.6f, Scale = 0.8f, Attack = Attack.Shot, Flies = true, Loot = Resource.Essence, LootCount = 2, Shot = new Color(1f, 0.35f, 0.1f) },
            new() { Title = "Лич", Health = 360, Damage = 14, Speed = 1.8f, Range = 12f, Windup = 1f, Recovery = 1.6f, Scale = 1.3f, Attack = Attack.Shot, Boss = true, Flies = true, Loot = Resource.Crystal, LootCount = 2, Shot = new Color(0.4f, 0.9f, 1f) },
            new() { Title = "Колосс", Health = 520, Damage = 40, Speed = 1.4f, Range = 3f, Windup = 1.4f, Recovery = 2.2f, Scale = 1.7f, WeaponDamage = 0.6f, Attack = Attack.Slam, Boss = true, LikesBuildings = true, Loot = Resource.Crystal, LootCount = 2 },
            new() { Title = "Олень", Health = 40, Speed = 5.4f, Attack = Attack.None, Timid = true, Loot = Resource.Food, LootCount = 5, Bonus = new(hide: 2) },
            new() { Title = "Кабан", Health = 80, Damage = 16, Speed = 4f, Range = 3f, Windup = 0.6f, Recovery = 1.8f, Attack = Attack.Leap, Calm = true, Loot = Resource.Food, LootCount = 4, Bonus = new(hide: 1, fang: 1) },
            new() { Title = "Паук", Health = 45, Damage = 11, Speed = 3.6f, Range = 3.2f, Windup = 0.4f, Recovery = 1.3f, Attack = Attack.Leap, Loot = Resource.Fang, Bonus = new(herb: 1) },
            new() { Title = "Летучая мышь", Health = 20, Damage = 7, Speed = 4.8f, Range = 2.6f, Windup = 0.3f, Recovery = 1.1f, Scale = 0.7f, Attack = Attack.Leap, Flies = true, Loot = Resource.Hide },
            new() { Title = "Разбойник", Health = 70, Damage = 14, Speed = 3f, Range = 1.5f, Windup = 0.5f, Recovery = 0.9f, Loot = Resource.Iron, Bonus = new(food: 1) },
            new() { Title = "Разбойник-стрелок", Health = 50, Damage = 12, Speed = 2.8f, Range = 11f, Windup = 0.9f, Recovery = 1.7f, Attack = Attack.Shot, Loot = Resource.Iron, Bonus = new(wood: 2), Shot = new Color(0.8f, 0.75f, 0.6f) },
            new() { Title = "Слизень", Health = 70, Damage = 12, Speed = 1.9f, Range = 1.3f, Windup = 0.6f, Scale = 1.15f, WeaponDamage = 0.8f, MagicDamage = 1.3f, Loot = Resource.Essence, LootCount = 2 },
            new() { Title = "Слизнёнок", Health = 22, Damage = 6, Speed = 2.8f, Range = 1.1f, Windup = 0.4f, Scale = 0.6f, MagicDamage = 1.3f, Loot = Resource.Essence },
            new() { Title = "Леший", Health = 150, Damage = 22, Speed = 1.6f, Range = 1.9f, Windup = 0.9f, Recovery = 1.4f, Scale = 1.3f, WeaponDamage = 0.8f, MagicDamage = 1.4f, Loot = Resource.Wood, LootCount = 10, Bonus = new(essence: 2, herb: 2) },
            new() { Title = "Голем", Health = 170, Damage = 26, Speed = 1.4f, Range = 2.6f, Windup = 1.2f, Recovery = 2f, Scale = 1.25f, WeaponDamage = 0.7f, Attack = Attack.Slam, LikesBuildings = true, Loot = Resource.Stone, LootCount = 8, Bonus = new(coal: 3, iron: 2) },
            new() { Title = "Тролль", Health = 620, Damage = 38, Speed = 2.2f, Range = 2.9f, Windup = 1.1f, Recovery = 1.7f, Scale = 1.7f, Attack = Attack.Slam, Boss = true, Loot = Resource.Crystal, LootCount = 3, Bonus = new(hide: 8, steel: 2), Shot = new Color(0.5f, 0.48f, 0.45f) },
        };

        // First kinds are weak and common, later ones appear with higher rank.
        static readonly EnemyKind[][] Dwellers =
        {
            new[] { EnemyKind.Goblin, EnemyKind.Wolf, EnemyKind.Archer, EnemyKind.Slime, EnemyKind.Brute, EnemyKind.Spider, EnemyKind.Bomber, EnemyKind.Shaman },
            new[] { EnemyKind.Skeleton, EnemyKind.Bat, EnemyKind.Archer, EnemyKind.Wraith, EnemyKind.Shieldbearer, EnemyKind.Spider, EnemyKind.Shaman },
            new[] { EnemyKind.Imp, EnemyKind.Wolf, EnemyKind.Skeleton, EnemyKind.Brute, EnemyKind.Golem, EnemyKind.Shieldbearer, EnemyKind.Bomber },
        };

        public static EnemyStats Stats(EnemyKind kind) => Table[(int)kind];
        public static int Count => Table.Length;

        public static EnemyKind BossOf(Theme theme) => theme switch { Theme.Cave => EnemyKind.Boss, Theme.Crypt => EnemyKind.Lich, _ => EnemyKind.Colossus };

        public static string Title(Theme theme) => theme switch { Theme.Cave => "Пещера гоблинов", Theme.Crypt => "Склеп", _ => "Руины" };

        public static string Title(Elite elite) => elite switch
        {
            Elite.Swift => "быстрый ", Elite.Stone => "каменный ", Elite.Vampire => "кровавый ", Elite.Fury => "яростный ", _ => "",
        };

        public static int RaidSize(Rank rank) => 4 + (int)rank * 2;
        public static int BreachSize(Rank rank) => 5 + (int)rank * 2;

        /// <summary>Random mobs of a portal, boss not included.</summary>
        public static List<EnemyKind> Band(Theme theme, Rank rank, int count, Func<float> random)
        {
            EnemyKind[] kinds = Dwellers[(int)theme];
            int known = Math.Min(kinds.Length, 3 + (int)rank);
            var band = new List<EnemyKind>(count);
            for (int i = 0; i < count; i++)
            {
                // The square keeps common kinds common.
                float roll = random();
                band.Add(kinds[Math.Min(known - 1, (int)(roll * roll * known))]);
            }
            // At least two different kinds, otherwise a fight is dull.
            if (count > 2 && band.TrueForAll(k => k == band[0])) band[count - 1] = kinds[1];
            return band;
        }

        public static Elite RollElite(Rank rank, Func<float> random) =>
            random() < 0.05f + 0.05f * (int)rank ? (Elite)(1 + Math.Min(3, (int)(random() * 4f))) : Elite.None;
    }
}
