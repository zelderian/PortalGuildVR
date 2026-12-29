using System.Collections.Generic;
using UnityEngine;

namespace Guild
{
    public class SpellInfo
    {
        public string Title, Use;
        public float Mana;
        public bool Held; // drawn, waits on the tip of the wand, flies where the second press aims
        public Color Color;
    }

    /// <summary>Numbers and names of all spells.</summary>
    public static class Spellbook
    {
        static readonly Dictionary<Rune, SpellInfo> Table = new()
        {
            [Rune.Triangle] = new() { Title = "Огненный шар", Use = "взрывается там, куда прицелишься", Mana = 18, Held = true, Color = new Color(1f, 0.45f, 0.1f) },
            [Rune.Peak] = new() { Title = "Лечение", Use = "тебе и друзьям рядом", Mana = 30, Color = new Color(0.4f, 1f, 0.45f) },
            [Rune.Vee] = new() { Title = "Ледяное копьё", Use = "пробивает насквозь и морозит", Mana = 20, Held = true, Color = new Color(0.55f, 0.88f, 1f) },
            [Rune.Circle] = new() { Title = "Купол", Use = "стены вокруг тебя на 6 секунд", Mana = 26, Color = new Color(0.3f, 0.7f, 1f) },
            [Rune.Zigzag] = new() { Title = "Цепная молния", Use = "бьёт цель и прыгает ещё на троих", Mana = 24, Held = true, Color = new Color(0.95f, 0.9f, 0.4f) },
            [Rune.Hourglass] = new() { Title = "Кража жизни", Use = "тянет здоровье врагов рядом в тебя", Mana = 32, Color = new Color(0.9f, 0.15f, 0.3f) },
            [Rune.Spiral] = new() { Title = "Смерч", Use = "идёт к цели, кружит и тянет врагов", Mana = 34, Held = true, Color = new Color(0.65f, 0.3f, 1f) },
            [Rune.Bolt] = new() { Title = "Дыхание дракона", Use = "пламя изо рта 2 секунды, куда смотришь", Mana = 40, Color = new Color(1f, 0.35f, 0.05f) },
            [Rune.Star] = new() { Title = "Метеор", Use = "огромный камень с неба", Mana = 55, Held = true, Color = new Color(1f, 0.3f, 0.1f) },
        };

        public static SpellInfo Info(Rune rune) => Table[rune];

        /// <summary>Spells are learned in the tree of magic.</summary>
        public static bool Known(Rune rune) => SkillTree.Knows(rune);
    }
}
