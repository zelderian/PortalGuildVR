using System.Collections.Generic;
using UnityEngine;

namespace Guild
{
    // New kinds go to the end: the number is saved and is an index of models.
    public enum ItemKind : byte
    {
        None, Sword, Hammer, Wand, Axe, Spear, Dagger, Shield, Bow, Potion, Pickaxe, Hatchet, Greatsword, Mace, Scythe, Katana, Glaive, Crossbow, Claws,
    }
    public enum Element : byte { None, Fire, Frost, Storm, Blood }
    public enum Swing { Left, Right, Overhead, Uppercut, Thrust }

    public class WeaponStats
    {
        public string Title;
        public float Damage, FullPowerSpeed = 5f, Rehit = 0.35f, SwingTime = 0.45f, Push = 2f, Stun;
        public float Thrust = 1.2f, Overhead = 1.3f, Backstab = 1.5f;
        public float Reach;      // grip to tip, metres
        public float GuardWidth; // how far from the weapon a blow is still blocked
        public float GuardPower; // part of damage that a block stops
        public bool BreaksShields;
        public float Chop, Mine; // share of a proper tool against trees and rocks, 0 means useless
        public string Super, SuperUse;
        public float SuperPower = 1.5f; // damage of the super move in usual blows
    }

    /// <summary>Numbers of every weapon in one place.</summary>
    public static class Arsenal
    {
        static readonly Dictionary<ItemKind, WeaponStats> Table = new()
        {
            [ItemKind.Sword] = new()
            {
                Title = "Меч", Damage = 35, Reach = 0.94f, GuardWidth = 0.3f, GuardPower = 0.75f,
                Super = "Волна клинка", SuperUse = "лезвие энергии летит вперёд сквозь врагов", SuperPower = 1.8f,
            },
            [ItemKind.Hammer] = new()
            {
                Title = "Молот", Damage = 28, Reach = 0.46f, Push = 4f, Stun = 0.5f, SwingTime = 0.5f, GuardWidth = 0.2f, GuardPower = 0.5f, Mine = 0.35f,
                Super = "Сотрясение", SuperUse = "оглушает всех вокруг и разом двигает все стройки рядом", SuperPower = 1.7f,
            },
            [ItemKind.Axe] = new()
            {
                Title = "Топор", Damage = 55, Reach = 0.72f, FullPowerSpeed = 6f, SwingTime = 0.7f, Push = 4f, Thrust = 0.4f, Overhead = 1.5f,
                GuardWidth = 0.25f, GuardPower = 0.6f, BreaksShields = true, Chop = 0.8f,
                Super = "Бумеранг", SuperUse = "топор улетает по кругу, рубит всех и возвращается", SuperPower = 1.2f,
            },
            [ItemKind.Spear] = new()
            {
                Title = "Копьё", Damage = 32, Reach = 1.45f, SwingTime = 0.55f, Thrust = 1.7f, Overhead = 0.8f, Push = 3f, GuardWidth = 0.22f, GuardPower = 0.6f,
                Super = "Пронзающий луч", SuperUse = "луч на 15 метров насквозь", SuperPower = 2.2f,
            },
            [ItemKind.Dagger] = new()
            {
                Title = "Кинжал", Damage = 18, Reach = 0.36f, FullPowerSpeed = 4f, Rehit = 0.15f, SwingTime = 0.28f, Push = 0.5f, Thrust = 1.4f, Backstab = 3f,
                GuardWidth = 0.15f, GuardPower = 0.4f, Super = "Шаг в тень", SuperUse = "переносит за спину врага и бьёт насмерть", SuperPower = 6f,
            },
            [ItemKind.Shield] = new()
            {
                Title = "Щит", Damage = 12, Reach = 0.3f, FullPowerSpeed = 3.5f, SwingTime = 0.4f, Push = 7f, Stun = 0.8f, GuardWidth = 0.5f, GuardPower = 1f,
                Super = "Ударная волна", SuperUse = "раскидывает и оглушает всех впереди", SuperPower = 2.5f,
            },
            [ItemKind.Bow] = new()
            {
                Title = "Лук", Damage = 45, Reach = 0.5f, GuardWidth = 0.15f, GuardPower = 0.3f,
                Super = "Дождь стрел", SuperUse = "передержи тетиву: стрелы падают на место прицела", SuperPower = 0.5f,
            },
            [ItemKind.Pickaxe] = new()
            {
                Title = "Кирка", Damage = 24, Reach = 0.62f, SwingTime = 0.6f, Push = 2f, Overhead = 1.4f, GuardWidth = 0.2f, GuardPower = 0.4f, Mine = 1f,
                Super = "Обвал", SuperUse = "раскалывает все камни и жилы рядом", SuperPower = 1.5f,
            },
            [ItemKind.Hatchet] = new()
            {
                Title = "Топорик", Damage = 26, Reach = 0.5f, SwingTime = 0.5f, Push = 2f, GuardWidth = 0.2f, GuardPower = 0.4f, Chop = 1f,
                Super = "Лесоповал", SuperUse = "валит все деревья рядом", SuperPower = 1.5f,
            },
            [ItemKind.Greatsword] = new()
            {
                Title = "Двуручный меч", Damage = 75, Reach = 1.35f, FullPowerSpeed = 6.5f, SwingTime = 0.85f, Push = 6f, Stun = 0.4f, Overhead = 1.5f, GuardWidth = 0.35f, GuardPower = 0.85f,
                BreaksShields = true, Chop = 0.4f, Super = "Разлом", SuperUse = "трещина в земле бежит вперёд и подбрасывает врагов", SuperPower = 1.8f,
            },
            [ItemKind.Mace] = new()
            {
                Title = "Дубина", Damage = 42, Reach = 0.65f, FullPowerSpeed = 5.5f, SwingTime = 0.6f, Push = 5f, Stun = 0.9f, Thrust = 0.7f, GuardWidth = 0.22f, GuardPower = 0.6f,
                BreaksShields = true, Mine = 0.4f, Super = "Небесный столп", SuperUse = "столп света падает туда, куда смотришь", SuperPower = 2.6f,
            },
            [ItemKind.Scythe] = new()
            {
                Title = "Коса", Damage = 46, Reach = 1.15f, FullPowerSpeed = 6f, SwingTime = 0.65f, Push = 1f, Thrust = 0.4f, Overhead = 1f, Backstab = 2f, GuardWidth = 0.22f, GuardPower = 0.5f,
                Super = "Жатва", SuperUse = "круг косы: каждый задетый лечит тебя", SuperPower = 1.6f,
            },
            [ItemKind.Katana] = new()
            {
                Title = "Катана", Damage = 38, Reach = 1f, FullPowerSpeed = 5f, Rehit = 0.22f, SwingTime = 0.36f, Push = 1f, Backstab = 2.2f, GuardWidth = 0.25f, GuardPower = 0.65f,
                Super = "Рассекающий рывок", SuperUse = "проносит сквозь врагов, раны кровоточат", SuperPower = 2f,
            },
            [ItemKind.Glaive] = new()
            {
                Title = "Глефа", Damage = 44, Reach = 1.5f, FullPowerSpeed = 6f, SwingTime = 0.6f, Push = 3f, Thrust = 1.3f, GuardWidth = 0.25f, GuardPower = 0.65f,
                Super = "Циклон", SuperUse = "вихрь лезвий едет вперёд и затягивает врагов", SuperPower = 0.5f,
            },
            [ItemKind.Crossbow] = new()
            {
                Title = "Арбалет", Damage = 60, Reach = 0.4f, GuardWidth = 0.15f, GuardPower = 0.3f,
                Super = "Взрывной болт", SuperUse = "держи спуск и отпусти: болт взрывается", SuperPower = 1.8f,
            },
            [ItemKind.Claws] = new()
            {
                Title = "Когти", Damage = 20, Reach = 0.3f, FullPowerSpeed = 3.8f, Rehit = 0.12f, SwingTime = 0.24f, Push = 0.3f, Backstab = 2f, GuardWidth = 0.2f, GuardPower = 0.4f,
                Super = "Шквал", SuperUse = "десять ударов подряд по всем впереди", SuperPower = 0.7f,
            },
        };

        public static readonly ItemKind[] Melee =
        {
            ItemKind.Sword, ItemKind.Axe, ItemKind.Spear, ItemKind.Dagger, ItemKind.Shield, ItemKind.Hatchet, ItemKind.Pickaxe,
            ItemKind.Greatsword, ItemKind.Mace, ItemKind.Scythe, ItemKind.Katana, ItemKind.Glaive, ItemKind.Claws,
        };


        public static IEnumerable<ItemKind> All => Table.Keys;

        public static bool Has(ItemKind kind) => Table.ContainsKey(kind);
        public static WeaponStats Stats(ItemKind kind) => Table[kind];

        public static string Title(ItemKind kind) => Table.TryGetValue(kind, out WeaponStats s) ? s.Title : kind == ItemKind.Wand ? "Жезл" : "Зелье";

        public static string Title(Element element) => element switch
        {
            Element.Fire => "огонь", Element.Frost => "лёд", Element.Storm => "гроза", Element.Blood => "кровь", _ => "без чар",
        };

        public static Color Tint(Element element) => element switch
        {
            Element.Fire => new Color(1f, 0.4f, 0.1f), Element.Frost => new Color(0.5f, 0.85f, 1f),
            Element.Storm => new Color(0.95f, 0.9f, 0.4f), Element.Blood => new Color(0.9f, 0.1f, 0.2f), _ => Color.white,
        };

        /// <summary>Angle between an item and the controller's up axis, towards forward.</summary>
        public static float Tilt(ItemKind kind) => kind switch
        {
            ItemKind.Sword or ItemKind.Dagger or ItemKind.Katana or ItemKind.Greatsword => 50f,
            ItemKind.Hammer or ItemKind.Axe or ItemKind.Pickaxe or ItemKind.Hatchet or ItemKind.Mace or ItemKind.Scythe => 55f,
            ItemKind.Spear or ItemKind.Wand or ItemKind.Glaive => 70f, ItemKind.Claws => 80f, _ => 0f,
        };

        /// <summary>Names the movement by its direction as the player sees it.</summary>
        /// <param name="blade">From grip to tip.</param>
        public static Swing Classify(Vector3 direction, Vector3 blade, Vector3 playerForward)
        {
            direction.Normalize();
            if (Vector3.Dot(direction, blade.normalized) > 0.72f) return Swing.Thrust;
            Vector3 right = Vector3.Cross(Vector3.up, new Vector3(playerForward.x, 0f, playerForward.z).normalized);
            float side = Vector3.Dot(direction, right);
            if (Mathf.Abs(direction.y) > Mathf.Abs(side)) return direction.y < 0f ? Swing.Overhead : Swing.Uppercut;
            return side < 0f ? Swing.Left : Swing.Right;
        }
    }

    public class Technique
    {
        public string Title, Use;
        public Swing[][] Moves;
        public int Level;
    }

    /// <summary>Sword techniques: a chain of different blows ends with a special effect.</summary>
    public static class Techniques
    {
        public const float ChainPause = 1.4f;

        public static readonly Technique Cross = new()
        {
            Title = "Крест", Use = "вправо, влево, сверху: сильный удар", Level = 1,
            Moves = new[] { new[] { Swing.Left, Swing.Right, Swing.Overhead }, new[] { Swing.Right, Swing.Left, Swing.Overhead } },
        };
        public static readonly Technique Whirl = new()
        {
            Title = "Вихрь", Use = "три удара по сторонам: бьёт всех вокруг", Level = 2,
            Moves = new[] { new[] { Swing.Left, Swing.Right, Swing.Left }, new[] { Swing.Right, Swing.Left, Swing.Right } },
        };
        public static readonly Technique Comet = new()
        {
            Title = "Падающая звезда", Use = "снизу, затем сверху: оглушает", Level = 3,
            Moves = new[] { new[] { Swing.Uppercut, Swing.Overhead } },
        };
        public static readonly Technique Rain = new()
        {
            Title = "Кровавый дождь", Use = "три укола: моб истекает кровью", Level = 4,
            Moves = new[] { new[] { Swing.Thrust, Swing.Thrust, Swing.Thrust } },
        };

        public static readonly Technique[] All = { Cross, Whirl, Comet, Rain };

        /// <returns>Technique completed by the last blow, or null.</returns>
        public static Technique Find(IReadOnlyList<Swing> chain, int combatLevel)
        {
            foreach (Technique technique in All)
            {
                if (combatLevel < technique.Level) continue;
                foreach (Swing[] moves in technique.Moves) if (EndsWith(chain, moves)) return technique;
            }
            return null;
        }

        static bool EndsWith(IReadOnlyList<Swing> chain, Swing[] moves)
        {
            if (chain.Count < moves.Length) return false;
            for (int i = 0; i < moves.Length; i++)
                if (chain[chain.Count - moves.Length + i] != moves[i]) return false;
            return true;
        }
    }
}
