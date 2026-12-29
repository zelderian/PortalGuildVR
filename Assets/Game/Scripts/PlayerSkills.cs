using UnityEngine;

namespace Guild
{
    public enum Skill { Combat, Magic, Craft, Archery, Gather }

    /// <summary>The player gets better at what they actually do. Stored per computer, not per settlement.</summary>
    public static class PlayerSkills
    {
        public static string Prefix = "Guild.Skill."; // tests use their own
        static string Key(Skill skill) => Prefix + skill;

        public static int Level(Skill skill) => LevelFor(PlayerPrefs.GetInt(Key(skill), 0));
        public static int LevelFor(int xp) => 1 + Mathf.FloorToInt(Mathf.Sqrt(xp / 20f));
        public static float Bonus(Skill skill) => 1f + 0.05f * (Level(skill) - 1);

        public static string Title(Skill skill) => skill switch { Skill.Combat => "Бой", Skill.Magic => "Магия", Skill.Craft => "Ремесло", Skill.Archery => "Стрельба", _ => "Добыча" };

        public static void Train(Skill skill, int xp = 1)
        {
            int before = Level(skill);
            PlayerPrefs.SetInt(Key(skill), PlayerPrefs.GetInt(Key(skill), 0) + xp);
            if (Level(skill) == before || PlayerBody.Local == null) return;
            Transform head = Camera.main.transform;
            Fx.Number(head.position + head.forward * 1.6f, $"{Title(skill)}: уровень {Level(skill)}", new Color(1f, 0.9f, 0.4f), 0.35f);
            Sfx.Play(Sound.Empowered, head.position);
        }
    }

    /// <summary>Experience with one kind of weapon: more damage and a cheaper super move.</summary>
    public static class Mastery
    {
        static string Key(ItemKind kind) => PlayerSkills.Prefix + "Mastery." + kind;

        public static int Level(ItemKind kind) => PlayerSkills.LevelFor(PlayerPrefs.GetInt(Key(kind), 0));
        public static float Bonus(ItemKind kind) => 1f + 0.04f * (Level(kind) - 1);
        public static float SuperCost(ItemKind kind) => Mathf.Max(15f, 42f - 2f * Level(kind)
            - (kind is ItemKind.Bow or ItemKind.Crossbow ? (SkillTree.Has("hunter") ? 10f : 0f) : SkillTree.Has("guard") ? 8f : 0f));

        public static void Train(ItemKind kind, int xp = 1)
        {
            int before = Level(kind);
            PlayerPrefs.SetInt(Key(kind), PlayerPrefs.GetInt(Key(kind), 0) + xp);
            if (Level(kind) == before || PlayerBody.Local == null) return;
            Transform head = Camera.main.transform;
            Fx.Number(head.position + head.forward * 1.6f + Vector3.up * 0.15f, $"{Arsenal.Title(kind)}: мастерство {Level(kind)}", new Color(0.6f, 0.9f, 1f), 0.35f);
            Sfx.Play(Sound.Empowered, head.position);
        }
    }
}
