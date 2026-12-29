using System.Collections.Generic;
using UnityEngine;

namespace Guild
{
    /// <summary>Turns a blow of the local player into damage and follows chains of blows.</summary>
    public static class Swordplay
    {
        static readonly List<Swing> Chain = new List<Swing>();
        static float lastBlow;
        static int blowFrame = -1;
        static Technique ready;

        /// <summary>Last finished technique, for the training board and tests.</summary>
        public static Technique Last { get; private set; }

        /// <summary>Blows of the current chain.</summary>
        public static IReadOnlyList<Swing> Moves => Chain;

        public static void Reset()
        {
            Chain.Clear();
            Last = null;
        }

        public static void Land(Enemy enemy, Blow blow)
        {
            WeaponStats stats = blow.Weapon.Stats;
            Technique technique = blow.Weapon.IsThrown ? null : Follow(blow.Swing);

            Vector3 eye = PlayerBody.Local != null ? PlayerBody.Local.HeadPosition : blow.Point;
            float damage = blow.Weapon.Damage * blow.Power * PlayerSkills.Bonus(Skill.Combat) * Mastery.Bonus(blow.Weapon.Kind) * SkillTree.Melee;
            if (PlayerBody.Local != null)
            {
                PlayerBody.Local.AddEnergy(6f * blow.Power * SkillTree.If("breath", 1.5f));
                if (Time.time < PlayerBody.Local.RiposteUntil) damage *= 2f;
            }
            Vector3 push = Victims.Flat(blow.Direction).normalized * (stats.Push * blow.Power);
            float stun = blow.Power > 0.7f ? stats.Stun : 0f;

            switch (blow.Swing)
            {
                case Swing.Thrust:
                    damage *= stats.Thrust;
                    break;
                case Swing.Overhead:
                    damage *= stats.Overhead;
                    if (blow.Power > 0.8f) stun = Mathf.Max(stun, 0.3f); // breaks the enemy's swing
                    break;
                case Swing.Uppercut:
                    push = Victims.Flat(enemy.transform.position - eye).normalized * (stats.Push + 3f);
                    break;
            }
            bool behind = Vector3.Dot(enemy.transform.forward, Victims.Flat(enemy.transform.position - eye).normalized) > 0.5f;
            if (behind && enemy.Kind != EnemyKind.Dummy)
            {
                damage *= stats.Backstab;
                if (stats.Backstab > 2f) Fx.Number(enemy.Chest + Vector3.up * 0.8f, "В спину!", new Color(1f, 0.4f, 0.4f));
            }

            var hit = new Hit
            {
                Damage = damage, Push = push, Stun = stun, From = eye, Element = blow.Weapon.Element, BreaksShield = stats.BreaksShields && blow.Power > 0.5f,
            };
            if (technique != null) Finish(technique, enemy, ref hit);
            enemy.HitRpc(hit);
            if (hit.Element == Element.Blood && PlayerBody.Local != null) PlayerBody.Local.Health.Heal(hit.Damage * 0.08f);

            Sfx.Play(hit.Damage > 45f ? Sound.HitHeavy : Sound.Hit, blow.Point, Mathf.Clamp01(0.4f + blow.Power * 0.6f));
            Fx.Burst(blow.Point, hit.Element == Element.None ? new Color(1f, 0.9f, 0.7f) : Arsenal.Tint(hit.Element), 6, 2.5f, 0.04f, 0.25f);
            // A dummy does not fight back, so it teaches slower.
            if (enemy.Kind == EnemyKind.Dummy && Random.value < 0.5f) return;
            PlayerSkills.Train(Skill.Combat);
            Mastery.Train(blow.Weapon.Kind);
        }

        static Technique Follow(Swing swing)
        {
            if (Time.time - lastBlow > Techniques.ChainPause) Chain.Clear();
            // One swing that goes through several enemies is still one blow.
            bool sameSwing = Time.time - lastBlow < 0.12f && Chain.Count > 0;
            lastBlow = Time.time;
            if (sameSwing) return blowFrame == Time.frameCount ? ready : null;
            blowFrame = Time.frameCount;
            Chain.Add(swing);
            if (Chain.Count > 6) Chain.RemoveAt(0);
            ready = Techniques.Find(Chain, PlayerSkills.Level(Skill.Combat));
            if (ready != null)
            {
                Last = ready;
                Chain.Clear();
                Chain.Add(swing); // the last blow may start the next chain
            }
            return ready;
        }

        static void Finish(Technique technique, Enemy enemy, ref Hit hit)
        {
            Vector3 center = PlayerBody.Local != null ? PlayerBody.Local.HeadPosition : enemy.Chest;
            Fx.Number(enemy.Chest + Vector3.up * 0.9f, technique.Title + "!", new Color(1f, 0.85f, 0.3f), 1.4f);
            Sfx.Play(Sound.Empowered, enemy.Chest);
            if (technique == Techniques.Cross)
            {
                hit.Damage *= 1.9f;
                hit.Push *= 2f;
                Fx.Ring(enemy.transform.position, new Color(1f, 0.85f, 0.3f), 1.5f);
            }
            else if (technique == Techniques.Comet)
            {
                hit.Damage *= 2f;
                hit.Stun = 2f;
                Fx.Ring(enemy.transform.position, new Color(0.6f, 0.8f, 1f), 1.5f);
            }
            else if (technique == Techniques.Rain) hit.Bleed = hit.Damage * 1.5f;
            else if (technique == Techniques.Whirl)
            {
                Vector3 floor = new Vector3(center.x, enemy.transform.position.y, center.z);
                Fx.Ring(floor, new Color(1f, 0.85f, 0.3f), 2.8f);
                foreach (Enemy other in Enemy.All)
                {
                    Vector3 to = Victims.Flat(other.transform.position - center);
                    if (other == enemy || other.IsDead || to.magnitude > 2.8f) continue;
                    other.HitRpc(new Hit { Damage = hit.Damage, Push = to.normalized * 5f, From = center, Element = hit.Element });
                }
                hit.Push *= 2f;
            }
        }
    }
}
