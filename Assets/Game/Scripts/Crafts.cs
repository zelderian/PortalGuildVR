using System.Collections.Generic;
using UnityEngine;

namespace Guild
{
    public class CraftInfo
    {
        public string Use;
        public int Metal, Wood, Soft;   // amounts for the first tier, the rest grows by itself
        public int First = 1;           // the worst material it can be made of
        public Structure? Start;        // station of the first tier, null means bare hands
        public Structure Station = Structure.Anvil; // for the better ones
        public int Essence;             // for magic things, per tier
    }

    /// <summary>What players make themselves: every thing has four tiers - stone, bronze, iron, steel.</summary>
    public static class Crafts
    {
        public const int Tiers = 4, HitsToTemper = 5, PotionsPerBrew = 2;
        public const float StationRange = 12f;

        static readonly Dictionary<ItemKind, CraftInfo> Table = new()
        {
            [ItemKind.Hatchet] = new() { Use = "Рубит деревья", Metal = 2, Wood = 3, Soft = 1 },
            [ItemKind.Pickaxe] = new() { Use = "Дробит камни и жилы.\nЖелезу нужна бронзовая кирка, кристаллам железная", Metal = 3, Wood = 3, Soft = 1 },
            [ItemKind.Hammer] = new() { Use = "Без него ничего не построить", Metal = 3, Wood = 2, Soft = 1 },
            [ItemKind.Spear] = new() { Use = "Длинное, сильный укол", Metal = 2, Wood = 5, Soft = 2 },
            [ItemKind.Mace] = new() { Use = "Тяжёлая, оглушает и крушит щиты", Metal = 3, Wood = 6, Soft = 1 },
            [ItemKind.Shield] = new() { Use = "Держит любой удар, толкает и оглушает", Metal = 2, Wood = 8, Soft = 3, Start = Structure.Bench },
            [ItemKind.Bow] = new() { Use = "Бьёт издали, в голову вдвойне", Metal = 1, Wood = 8, Soft = 4, Start = Structure.Bench, Station = Structure.Bench },
            [ItemKind.Dagger] = new() { Use = "Быстрый, тройной урон в спину", Metal = 2, Wood = 1, Soft = 2, Start = Structure.Bench },
            [ItemKind.Wand] = new() { Use = "Рисует руны и колдует.\nЛучший жезл бьёт сильнее", Metal = 1, Wood = 6, Soft = 2, Start = Structure.Bench, Station = Structure.RuneTable, Essence = 8 },
            [ItemKind.Sword] = new() { Use = "Верный клинок: и бить, и парировать", Metal = 4, Wood = 2, Soft = 2, First = 2 },
            [ItemKind.Axe] = new() { Use = "Медленный, сильный, ломает щиты", Metal = 5, Wood = 5, Soft = 2, First = 2 },
            [ItemKind.Claws] = new() { Use = "Самые быстрые удары", Metal = 3, Wood = 1, Soft = 4, First = 2 },
            [ItemKind.Katana] = new() { Use = "Быстрая и острая, бьёт насмерть в спину", Metal = 5, Wood = 2, Soft = 2, First = 3 },
            [ItemKind.Crossbow] = new() { Use = "Стреляет сразу, потом долго взводится", Metal = 3, Wood = 6, Soft = 2, First = 3 },
            [ItemKind.Greatsword] = new() { Use = "Огромный и медленный, сносит всех", Metal = 7, Wood = 3, Soft = 3, First = 3 },
            [ItemKind.Glaive] = new() { Use = "Длинное лезвие, бьёт широко", Metal = 4, Wood = 6, Soft = 2, First = 3 },
            [ItemKind.Scythe] = new() { Use = "Сильна по сторонам, кровь лечит тебя", Metal = 5, Wood = 5, Soft = 2, First = 3 },
            [ItemKind.Potion] = new() { Use = "Лечит 60 здоровья, пьётся на H", Start = Structure.Kettle },
        };

        /// <summary>Everything that can be made, in the order of the list on the screen.</summary>
        public static IEnumerable<ItemKind> All => Table.Keys;

        public static CraftInfo Info(ItemKind kind) => Table[kind];

        /// <summary>What can be made next if the team has this tier now, 0 when it is the best already.</summary>
        public static int Next(ItemKind kind, int tier) => kind == ItemKind.Potion ? 1 : tier >= Tiers ? 0 : Mathf.Max(tier + 1, Table[kind].First);

        public static Structure? Station(ItemKind kind, int tier) => tier <= 1 ? Table[kind].Start : Table[kind].Station;

        public static Bundle Cost(ItemKind kind, int tier)
        {
            if (kind == ItemKind.Potion) return new Bundle(food: 2, herb: 3);
            CraftInfo info = Table[kind];
            int metal = info.Metal * 2, essence = info.Essence * (tier - 1);
            return tier switch
            {
                1 => new Bundle(wood: info.Wood, stone: metal, herb: info.Essence > 0 ? 3 : 0, fiber: info.Soft * 2),
                2 => new Bundle(wood: info.Wood, essence: essence, hide: info.Soft, bronze: metal),
                3 => new Bundle(essence: essence, hide: info.Soft * 2, iron: metal, plank: info.Wood),
                _ => new Bundle(essence: essence, crystal: 1 + info.Metal / 3, hide: info.Soft * 2, steel: metal, plank: info.Wood * 2),
            };
        }

        public static float Power(int tier) => tier switch { 1 => 0.7f, 2 => 1f, 3 => 1.3f, 4 => 1.65f, _ => 1f };

        public static string Material(int tier) => tier switch { 1 => "камень", 2 => "бронза", 3 => "железо", _ => "сталь" };

        public static string Title(ItemKind kind, int tier) => kind == ItemKind.Potion ? $"Зелье, {PotionsPerBrew} шт." : $"{Arsenal.Title(kind)}, {Material(tier)}";

        /// <summary>Hardening of all weapons in the forge of the fort.</summary>
        public static Bundle Temper(int level) => new Bundle(hide: 1, bronze: 2) * (level + 1) + new Bundle(iron: level >= 2 ? 2 * level : 0, steel: level >= 5 ? level : 0);

        public static Bundle Cost(Element element) => element switch
        {
            Element.Fire or Element.Frost => new Bundle(essence: 15, crystal: 1),
            Element.Storm => new Bundle(essence: 25, crystal: 2),
            _ => new Bundle(essence: 25, fang: 8, crystal: 2),
        };

        public static string Use(Element element) => element switch
        {
            Element.Fire => "Оружие поджигает", Element.Frost => "Оружие замедляет", Element.Storm => "Разряд бьёт по соседям", _ => "Удары лечат тебя",
        };

        /// <summary>Wakes the heart of the old fort: villagers, buildings and portals come with it.</summary>
        public static readonly Bundle Heart = new Bundle(stone: 20, plank: 10, bronze: 4);
        public static readonly Bundle Snack = new Bundle(food: 2);

        /// <summary>Weapon or armor of a villager, tiers 0..3.</summary>
        public static Bundle Gear(int tier) => tier switch
        {
            0 => new Bundle(hide: 3, bronze: 3), 1 => new Bundle(hide: 5, fang: 2, iron: 4), _ => new Bundle(hide: 8, fang: 4, steel: 4),
        };
        public const int MaxGear = 3;

        public static readonly Bundle Potion = new(food: 5, essence: 3);
    }
}
