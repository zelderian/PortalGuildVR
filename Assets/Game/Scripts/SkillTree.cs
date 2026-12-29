using System.Collections.Generic;
using UnityEngine;

namespace Guild
{
    public class SkillNode
    {
        public string Id, Title, Use, Needs;
        public Skill Branch;
        public Rune Spell;
        public ItemKind Look;
        public Vector2 Place; // on the board, from 0 to 1
        public int Cost = 1;
    }

    /// <summary>
    /// What a player learned. Every level of a branch gives one point of that branch; points buy nodes:
    /// spells, techniques and lasting bonuses. Stored on the computer with the levels.
    /// </summary>
    public static class SkillTree
    {
        public static readonly Skill[] Branches = { Skill.Combat, Skill.Archery, Skill.Magic, Skill.Gather, Skill.Craft };

        public static readonly SkillNode[] Nodes =
        {
            Node(Skill.Combat, "fury", "Тяжёлая рука", "урон в ближнем бою +15%", null, ItemKind.Sword, 0.5f, 0.1f),
            Node(Skill.Combat, "breath", "Второе дыхание", "энергии за удары в полтора раза больше", "fury", ItemKind.Mace, 0.25f, 0.45f),
            Node(Skill.Combat, "riposte", "Ответный удар", "после парирования 3 секунды бьёшь вдвое сильнее", "fury", ItemKind.Shield, 0.75f, 0.45f),
            Node(Skill.Combat, "guard", "Стойкость", "суперприёмы оружия на 8 энергии дешевле", "riposte", ItemKind.Shield, 0.75f, 0.8f, 2),
            Node(Skill.Combat, "giant", "Сила великана", "урон в ближнем бою ещё +20%", "breath", ItemKind.Greatsword, 0.25f, 0.8f, 2),

            Node(Skill.Archery, "eye", "Меткий глаз", "урон луком и арбалетом +20%", null, ItemKind.Bow, 0.5f, 0.1f),
            Node(Skill.Archery, "quick", "Быстрая тетива", "лук натягивается на треть быстрее", "eye", ItemKind.Bow, 0.25f, 0.45f),
            Node(Skill.Archery, "hunter", "Охотник", "суперприёмы лука и арбалета на 10 энергии дешевле", "eye", ItemKind.Crossbow, 0.75f, 0.45f),
            Node(Skill.Archery, "deadly", "Смертельный выстрел", "урон луком и арбалетом ещё +25%", "quick", ItemKind.Crossbow, 0.5f, 0.8f, 2),

            Spell(Rune.Vee, null, 0.2f, 0.1f),
            Spell(Rune.Circle, null, 0.8f, 0.1f),
            Spell(Rune.Zigzag, Rune.Vee, 0.12f, 0.4f),
            Node(Skill.Magic, "well", "Глубокий колодец", "маны 140 вместо 100", null, ItemKind.Wand, 0.5f, 0.3f),
            Spell(Rune.Hourglass, Rune.Circle, 0.88f, 0.4f),
            Spell(Rune.Spiral, Rune.Zigzag, 0.12f, 0.72f, 2),
            Node(Skill.Magic, "runes", "Сила рун", "заклинания сильнее на 25%", "well", ItemKind.Wand, 0.5f, 0.62f, 2),
            Spell(Rune.Bolt, Rune.Hourglass, 0.88f, 0.72f, 2),
            Spell(Rune.Star, "runes", 0.5f, 0.92f, 3),

            Node(Skill.Gather, "swing", "Сильный замах", "рубишь и копаешь на 30% быстрее", null, ItemKind.Hatchet, 0.5f, 0.1f),
            Node(Skill.Gather, "legs", "Лёгкие ноги", "бег на 12% быстрее", "swing", ItemKind.None, 0.25f, 0.45f),
            Node(Skill.Gather, "lumber", "Лесоруб", "рубишь и копаешь ещё на 40% быстрее", "swing", ItemKind.Axe, 0.75f, 0.45f, 2),

            Node(Skill.Craft, "builder", "Мастер стройки", "каждый удар молотом по стройке сильный", null, ItemKind.Hammer, 0.5f, 0.1f),
            Node(Skill.Craft, "smith", "Твёрдая рука", "каждый удар по закалке считается за лишний", "builder", ItemKind.Hammer, 0.5f, 0.45f),
        };

        static SkillNode Node(Skill branch, string id, string title, string use, string needs, ItemKind look, float x, float y, int cost = 1) =>
            new SkillNode { Branch = branch, Id = id, Title = title, Use = use, Needs = needs, Look = look, Place = new Vector2(x, y), Cost = cost };

        static SkillNode Spell(Rune rune, Rune needs, float x, float y, int cost = 1) => Spell(rune, "spell." + needs, x, y, cost);

        static SkillNode Spell(Rune rune, string needs, float x, float y, int cost = 1) =>
            new SkillNode { Branch = Skill.Magic, Id = "spell." + rune, Title = Spellbook.Info(rune).Title, Use = Spellbook.Info(rune).Use, Needs = needs, Spell = rune, Place = new Vector2(x, y), Cost = cost };

        static string Key(string id) => PlayerSkills.Prefix + "Tree." + id;

        public static SkillNode Find(string id) => System.Array.Find(Nodes, n => n.Id == id);

        public static bool Has(string id) => PlayerPrefs.GetInt(Key(id), 0) == 1;

        /// <summary>Fire and healing come with the wand.</summary>
        public static bool Knows(Rune rune) => rune is Rune.Triangle or Rune.Peak || Has("spell." + rune);

        public static int Spent(Skill branch)
        {
            int spent = 0;
            foreach (SkillNode node in Nodes)
                if (node.Branch == branch && Has(node.Id)) spent += node.Cost;
            return spent;
        }

        public static int Points(Skill branch) => PlayerSkills.Level(branch) - Spent(branch);

        /// <summary>Why the node cannot be learned now, or null.</summary>
        public static string Problem(SkillNode node) =>
            Has(node.Id) ? "Изучено" : node.Needs != null && !Has(node.Needs) ? $"Сначала: {Find(node.Needs).Title}"
            : Points(node.Branch) < node.Cost ? $"Нужно очков: {node.Cost}" : null;

        public static void Learn(SkillNode node)
        {
            if (Problem(node) != null) return;
            PlayerPrefs.SetInt(Key(node.Id), 1);
            PlayerPrefs.Save();
            if (PlayerBody.Local == null) return;
            Sfx.Play(Sound.Empowered, PlayerBody.Local.HeadPosition);
        }

        public static float If(string id, float bonus) => Has(id) ? bonus : 1f;

        // Numbers used by the game.
        public static float Melee => If("fury", 1.15f) * If("giant", 1.2f);
        public static float Ranged => If("eye", 1.2f) * If("deadly", 1.25f);
        public static float SpellPower => If("runes", 1.25f);
        public static float Gathering => If("swing", 1.3f) * If("lumber", 1.4f);
    }
}
