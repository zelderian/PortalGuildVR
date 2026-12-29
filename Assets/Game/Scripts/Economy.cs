using System;
using System.Collections.Generic;
using System.Text;
using Unity.Netcode;

namespace Guild
{
    // New resources go to the end: the number is a place in the saved stock.
    public enum Resource { Ore, Wood, Food, Essence, Hide, Fang, Crystal, Stone, Coal, Iron, Steel, Plank, Herb, Fiber, Copper, Bronze }

    /// <summary>Price or reward: an amount of every resource.</summary>
    public readonly struct Bundle
    {
        static readonly string[] Names =
        {
            "руды", "дерева", "еды", "эссенции", "шкур", "клыков", "кристаллов", "камня", "угля", "железа", "стали", "досок", "трав", "волокна", "медной руды", "бронзы",
        };
        public static readonly int Kinds = Names.Length;

        readonly int[] amounts; // null means nothing

        public Bundle(int ore = 0, int wood = 0, int food = 0, int essence = 0, int hide = 0, int fang = 0, int crystal = 0,
            int stone = 0, int coal = 0, int iron = 0, int steel = 0, int plank = 0, int herb = 0, int fiber = 0, int copper = 0, int bronze = 0) =>
            amounts = new[] { ore, wood, food, essence, hide, fang, crystal, stone, coal, iron, steel, plank, herb, fiber, copper, bronze };

        Bundle(int[] amounts) => this.amounts = amounts;

        public static Bundle Of(Resource kind, int amount)
        {
            var made = new int[Kinds];
            made[(int)kind] = amount;
            return new Bundle(made);
        }

        public int this[int kind] => amounts == null ? 0 : amounts[kind];
        public int this[Resource kind] => this[(int)kind];

        public static Bundle operator *(Bundle b, float scale)
        {
            var made = new int[Kinds];
            for (int i = 0; i < Kinds; i++) made[i] = (int)MathF.Round(b[i] * scale);
            return new Bundle(made);
        }

        public static Bundle operator +(Bundle a, Bundle b)
        {
            var made = new int[Kinds];
            for (int i = 0; i < Kinds; i++) made[i] = a[i] + b[i];
            return new Bundle(made);
        }

        public static string Name(Resource kind) => Names[(int)kind];

        static readonly string[] Titles =
        {
            "Железная руда", "Дерево", "Еда", "Эссенция", "Шкура", "Клык", "Кристалл", "Камень", "Уголь", "Железо", "Сталь", "Доски", "Травы", "Волокно", "Медная руда", "Бронза",
        };

        static readonly string[] Sources =
        {
            "жилы в горах и на пустоши, бронзовая кирка", "ветки, деревья", "ягоды, грибы, охота", "слизни, шаманы, призраки, кристаллы", "олени, кабаны, гоблины", "волки, пауки", "жилы кристалла, железная кирка",
            "камни на земле, валуны", "чёрные жилы или дерево в плавильне", "плавильня: руда и уголь", "плавильня: железо и уголь", "верстак: дерево", "травы и грибы", "лён на лугах", "рыжие жилы", "плавильня: медь и уголь",
        };

        public static string Title(Resource kind) => Titles[(int)kind];

        /// <summary>Where it comes from, for the hint on the screen.</summary>
        public static string From(Resource kind) => Sources[(int)kind];

        public override string ToString()
        {
            var text = new StringBuilder();
            for (int i = 0; i < Kinds; i++)
            {
                if (this[i] == 0) continue;
                if (text.Length > 0) text.Append(", ");
                text.Append(this[i]).Append(' ').Append(Names[i]);
            }
            return text.Length == 0 ? "бесплатно" : text.ToString();
        }
    }

    // ---------- buildings ----------

    public enum Building : byte { None, Forge, Walls, House, Farm, Sawmill, Mine, Infirmary, Yard, MageTower, WatchTower }

    /// <summary>One place for a building. The first two always belong to the forge and the walls.</summary>
    [Serializable]
    public struct Plot : INetworkSerializeByMemcpy, IEquatable<Plot>
    {
        public Building Type;
        public int Level;
        public bool UnderWork;  // construction, upgrade or repair is paid and waits for the hammer
        public int Hits;
        public float Health;

        public bool Works => Level > 0 && Health > 0f;
        public bool Broken => Level > 0 && Health <= 0f;

        public bool Equals(Plot o) =>
            Type == o.Type && Level == o.Level && UnderWork == o.UnderWork && Hits == o.Hits && Health == o.Health;

        public override bool Equals(object other) => other is Plot p && Equals(p);
        public override int GetHashCode() => (int)Type * 31 + Level;
    }

    public class BuildingInfo
    {
        public string Title, Use;
        public Bundle Cost;
        public Work Work; // what villagers do here
    }

    public static class Buildings
    {
        public const int MaxLevel = 3;
        public const int ForgePlot = 0, WallsPlot = 1, FreePlots = 8, PlotCount = 2 + FreePlots;

        public static readonly Building[] Choice =
        {
            Building.House, Building.Farm, Building.Sawmill, Building.Mine,
            Building.Infirmary, Building.Yard, Building.MageTower, Building.WatchTower,
        };

        static readonly Dictionary<Building, BuildingInfo> Table = new()
        {
            [Building.Forge] = new() { Title = "Кузница", Use = "Закалка оружия, снаряжение отряда", Cost = new(ore: 25, wood: 20) },
            [Building.Walls] = new() { Title = "Частокол", Use = "Держит мобов у ворот, колья ранят, сердце прочнее", Cost = new(ore: 10, wood: 25) },
            [Building.House] = new() { Title = "Дом", Use = "+2 места для жителей", Cost = new(wood: 20) },
            [Building.Farm] = new() { Title = "Ферма", Use = "Фермеры растят еду", Cost = new(wood: 15), Work = Work.Farmer },
            [Building.Sawmill] = new() { Title = "Лесопилка", Use = "Лесорубов больше, дерева с каждого ствола тоже", Cost = new(ore: 5, wood: 10), Work = Work.Woodcutter },
            [Building.Mine] = new() { Title = "Шахта", Use = "Рудокопов больше, добычи с каждой жилы тоже", Cost = new(wood: 20), Work = Work.Miner },
            [Building.Infirmary] = new() { Title = "Лазарет", Use = "Раненые лечатся быстрее, варка зелий", Cost = new(wood: 25, food: 10), Work = Work.Medic },
            [Building.Yard] = new() { Title = "Плац", Use = "Тренировка: опыт без риска", Cost = new(wood: 20, hide: 4), Work = Work.Trainee },
            [Building.MageTower] = new() { Title = "Башня магов", Use = "Учёные собирают эссенцию, слова силы", Cost = new(ore: 20, wood: 10, essence: 10), Work = Work.Scholar },
            [Building.WatchTower] = new() { Title = "Сторожевая башня", Use = "Сама стреляет по мобам", Cost = new(ore: 20, wood: 20) },
        };

        public static BuildingInfo Info(Building type) => Table[type];

        public static Bundle Cost(Building type, int level) =>
            Table[type].Cost * (level + 1) + (level == 1 ? new Bundle(stone: 10, plank: 4) : level >= 2 ? new Bundle(crystal: 2, stone: 15, plank: 8, iron: 5) : default);

        public static Bundle RepairCost(Building type, int level) => Cost(type, level - 1) * 0.3f;

        public static int HitsNeeded(Plot plot) => plot.Broken ? 4 : 5 + 2 * plot.Level;
        public static float Health(int level) => 120f * level;
        public static int WorkSlots(int level) => 1 + level;
    }

    // ---------- slow work: sawing and smelting ----------

    public enum Process { Planks, Coal, Iron, Steel, Bronze }

    public class ProcessInfo
    {
        public string Title;
        public Structure Station;
        public Bundle In, Out;
        public float Time; // seconds for one portion
    }

    public static class Processes
    {
        public const int MaxQueue = 20;

        static readonly ProcessInfo[] Table =
        {
            new() { Title = "Доски", Station = Structure.Bench, In = new(wood: 2), Out = new(plank: 2), Time = 5f },
            new() { Title = "Древесный уголь", Station = Structure.Smelter, In = new(wood: 3), Out = new(coal: 2), Time = 7f },
            new() { Title = "Железо", Station = Structure.Smelter, In = new(ore: 2, coal: 1), Out = new(iron: 1), Time = 7f },
            new() { Title = "Сталь", Station = Structure.Smelter, In = new(coal: 2, iron: 2), Out = new(steel: 1), Time = 12f },
            new() { Title = "Бронза", Station = Structure.Smelter, In = new(coal: 1, copper: 2), Out = new(bronze: 1), Time = 7f },
        };

        public static readonly int Count = Table.Length;
        public static ProcessInfo Info(Process process) => Table[(int)process];
    }
}
