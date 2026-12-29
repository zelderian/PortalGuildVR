using System.Collections.Generic;
using UnityEngine;

namespace Guild
{
    /// <summary>Safe ways to grow: the straw dummy, the target, the bookshelf and lessons from villagers.</summary>
    public static class Training
    {
        public const float ReadPause = 180f, LessonPause = 240f, TargetHeight = 1.25f;
        static readonly Color Straw = new Color(0.92f, 0.8f, 0.45f), Gain = new Color(1f, 0.88f, 0.45f);
        static readonly Dictionary<string, float> ReadyAt = new();
        static float meleeAt;

        /// <summary>A blow on the dummy: combat and mastery, without danger and without loot.</summary>
        public static bool Melee(Blow blow)
        {
            if (Time.time < meleeAt) return true;
            meleeAt = Time.time + 0.35f;
            int xp = blow.Power > 0.7f ? 2 : 1;
            PlayerSkills.Train(Skill.Combat, xp);
            Mastery.Train(blow.Weapon.Kind);
            if (PlayerBody.Local != null) PlayerBody.Local.AddEnergy(4f * blow.Power);
            Sfx.Play(xp > 1 ? Sound.HitHeavy : Sound.Hit, blow.Point, 0.6f);
            Fx.Burst(blow.Point, Straw, 12, 2.5f, 0.05f, 0.45f);
            Fx.Number(blow.Point + Vector3.up * 0.35f, $"+{xp} бой", Gain, 0.45f);
            return true;
        }

        /// <summary>An arrow or a spell in the target: closer to the middle is worth more.</summary>
        public static int Shot(Transform target, Vector3 point, bool magic)
        {
            Vector3 middle = target.position + Vector3.up * TargetHeight;
            float off = Vector3.ProjectOnPlane(point - middle, target.forward).magnitude;
            int xp = off < 0.14f ? 4 : off < 0.32f ? 2 : 1;
            PlayerSkills.Train(magic ? Skill.Magic : Skill.Archery, xp);
            Fx.Number(point + Vector3.up * 0.3f, xp == 4 ? "В яблочко! +4" : $"+{xp} {(magic ? "магия" : "стрельба")}", Gain, xp == 4 ? 0.7f : 0.45f);
            Sfx.Play(xp == 4 ? Sound.Empowered : Sound.Hit, point, 0.6f);
            return xp;
        }

        /// <summary>Seconds until this lesson can be taken again.</summary>
        public static float Wait(string key) => ReadyAt.TryGetValue(key, out float at) ? Mathf.Max(0f, at - Time.time) : 0f;

        public static void Study(string key, Skill skill, int xp, float pause)
        {
            if (Wait(key) > 0f) return;
            ReadyAt[key] = Time.time + pause;
            PlayerSkills.Train(skill, xp);
            if (PlayerBody.Local == null) return;
            Sfx.Play(Sound.Empowered, PlayerBody.Local.HeadPosition, 0.6f);
            Transform head = Camera.main.transform;
            Fx.Number(head.position + head.forward * 1.4f + Vector3.down * 0.2f, $"+{xp} {PlayerSkills.Title(skill)}", Gain, 0.5f);
        }

        /// <summary>Text for a button that waits.</summary>
        public static string Later(string key) => $"через {Mathf.CeilToInt(Wait(key) / 60f)} мин";

        public static int ReadXp(Skill skill) => 25 + 5 * PlayerSkills.Level(skill);

        public static Skill Teaches(Job job) => job switch
        {
            Job.Mage or Job.Healer => Skill.Magic, Job.Smith => Skill.Craft, Job.Archer => Skill.Archery, _ => Skill.Combat,
        };
    }
}
