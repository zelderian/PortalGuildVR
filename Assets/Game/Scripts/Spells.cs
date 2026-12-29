using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Guild
{
    /// <summary>
    /// What spells do. Every computer shows them; only the caster's copy (mine = true) deals damage.
    /// </summary>
    public class Spells : MonoBehaviour
    {
        const float DomeRadius = 1.7f, BreathRange = 7.5f, DrainRange = 6f, HealRange = 5f, WellRadius = 4f, MeteorRadius = 3.2f, MeteorDelay = 1.1f;

        [SerializeField] RuneShield shieldPrefab;
        [SerializeField] GameObject bladePrefab;

        public static Spells Instance { get; private set; }

        void Awake() => Instance = this;

        /// <param name="from">Tip of the wand.</param>
        /// <param name="to">Aimed point.</param>
        public void Cast(Rune rune, Vector3 from, Vector3 to, float power)
        {
            Show(rune, from, to, power, true);
            if (NetworkPlayer.Local != null) NetworkPlayer.Local.SpellRpc(rune, from, to, power);
        }

        public void Show(Rune rune, Vector3 from, Vector3 to, float power, bool mine)
        {
            Color color = Spellbook.Info(rune).Color;
            Vector3 direction = (to - from).normalized;
            Vector3 level = Victims.Flat(direction).sqrMagnitude > 0.01f ? Victims.Flat(direction).normalized : Vector3.forward;
            switch (rune)
            {
                case Rune.Triangle:
                    Sfx.Play(Sound.Fire, from);
                    Vector3 start = from + direction * 0.2f;
                    if (mine) Missile.AtEnemies(Fx.Ball, start, direction * 13f, color, Magic(40f * power, Element.Fire, direction * 3f, from), 1.8f);
                    else Missile.Show(Fx.Ball, start, direction * 13f, color);
                    break;
                case Rune.Circle:
                    Sfx.Play(Sound.ShieldUp, from);
                    // Walls stand around the player; the copies on the host really block strikes.
                    Fx.Ring(Ground(from), color, DomeRadius, 0.6f);
                    for (int i = 0; i < 7; i++)
                    {
                        Vector3 side = Quaternion.Euler(0f, i * 360f / 7f, 0f) * level;
                        RuneShield wall = Instantiate(shieldPrefab, from + side * DomeRadius, Quaternion.LookRotation(side));
                        wall.transform.localScale = new Vector3(1.05f, 1.2f, 1f);
                    }
                    break;
                case Rune.Zigzag:
                    Lightning(from, to, color, power, mine);
                    break;
                case Rune.Vee:
                    Sfx.Play(Sound.Ice, from);
                    Vector3 spear = from + direction * 0.2f;
                    for (int i = 0; i < 6; i++) Fx.Puff(spear, direction * Random.Range(4f, 9f) + Random.insideUnitSphere, color, 0.06f, 0.3f);
                    if (mine) Missile.AtEnemies(Fx.Ball, spear, direction * 26f, color, Magic(34f * power, Element.Frost, direction * 2f, from), 0.9f, 1.5f);
                    else Missile.Show(Fx.Ball, spear, direction * 26f, color);
                    break;
                case Rune.Peak:
                    Sfx.Play(Sound.Heal, from);
                    Fx.Burst(from, color, 40, 2f);
                    Fx.Ring(new Vector3(from.x, from.y - 1.2f, from.z), color, HealRange, 0.7f);
                    if (mine && World.Instance != null) World.Instance.HealAreaRpc(from, HealRange, 35f * power);
                    break;
                case Rune.Bolt:
                    StartCoroutine(Breath(from, level, color, power, mine));
                    break;
                case Rune.Spiral:
                    StartCoroutine(Tornado(from, to, color, power, mine));
                    break;
                case Rune.Star:
                    StartCoroutine(Meteor(to, color, power, mine));
                    break;
                case Rune.Hourglass:
                    Drain(from, color, power, mine);
                    break;
            }
        }

        static Hit Magic(float damage, Element element, Vector3 push, Vector3 from) =>
            new Hit { Damage = damage, Element = element, Push = push, From = from, Magic = true };

        static Vector3 Away(Enemy enemy, Vector3 from) => Victims.Flat(enemy.transform.position - from).normalized;

        static void InCone(Vector3 from, Vector3 level, float range, float angle, System.Action<Enemy> action)
        {
            foreach (Enemy enemy in Enemy.All.ToArray())
            {
                Vector3 to = Victims.Flat(enemy.transform.position - from);
                if (!enemy.IsDead && to.magnitude < range && (to.magnitude < 1f || Vector3.Angle(level, to) < angle)) action(enemy);
            }
        }

        static void Lightning(Vector3 from, Vector3 to, Color color, float power, bool mine)
        {
            Sfx.Play(Sound.Zap, from);
            Vector3 point = from;
            Enemy next = Closest(to, 1.8f, null);
            if (next == null)
            {
                Fx.Beam(from, to, color);
                return;
            }
            // The chain is found again on every computer, small differences do not matter: damage is counted once.
            var struck = new List<Enemy>();
            for (int i = 0; i < 4 && next != null; i++)
            {
                struck.Add(next);
                Fx.Beam(point, next.Chest, color, 0.3f);
                Fx.Burst(next.Chest, color, 10, 3f);
                if (mine) next.HitRpc(Magic(38f * power * Mathf.Pow(0.7f, i), Element.None, Vector3.zero, point));
                point = next.Chest;
                next = Closest(point, 5f, struck);
            }
        }

        static Enemy Closest(Vector3 point, float range, List<Enemy> except)
        {
            Enemy best = null;
            foreach (Enemy enemy in Enemy.All)
            {
                if (enemy.IsDead || (except != null && except.Contains(enemy))) continue;
                float distance = Vector3.Distance(enemy.Chest, point);
                if (distance >= range) continue;
                range = distance;
                best = enemy;
            }
            return best;
        }

        /// <summary>Fire from the mouth of the caster: follows where they look.</summary>
        static IEnumerator Breath(Vector3 from, Vector3 level, Color color, float power, bool mine)
        {
            float until = Time.time + 2f, burnAt = 0f, soundAt = 0f;
            while (Time.time < until)
            {
                Vector3 mouth = from, way = level;
                if (mine && Camera.main != null)
                {
                    mouth = Camera.main.transform.position + Vector3.down * 0.2f;
                    way = Camera.main.transform.forward;
                }
                if (Time.time >= soundAt)
                {
                    soundAt = Time.time + 0.5f;
                    Sfx.Play(Sound.Fire, mouth, 0.7f);
                }
                for (int i = 0; i < 4; i++)
                {
                    Vector3 spread = Quaternion.LookRotation(way) * (Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(-14f, 14f), 0f) * Vector3.forward);
                    Fx.Puff(mouth + way * 0.4f, spread * Random.Range(7f, 11f), Color.Lerp(color, new Color(1f, 0.85f, 0.3f), Random.value), Random.Range(0.12f, 0.22f), 0.55f);
                }
                if (mine && Time.time >= burnAt)
                {
                    burnAt = Time.time + 0.15f;
                    Vector3 flat = Victims.Flat(way).sqrMagnitude > 0.01f ? Victims.Flat(way).normalized : level;
                    InCone(mouth, flat, BreathRange, 24f, e => e.HitRpc(Magic(6f * power, Element.Fire, Vector3.zero, mouth)));
                }
                yield return null;
            }
        }

        /// <summary>Takes health from everything near and gives it to the caster.</summary>
        static void Drain(Vector3 from, Color color, float power, bool mine)
        {
            Sfx.Play(Sound.Gravity, from);
            Fx.Ring(Ground(from), color, DrainRange, 0.7f);
            float taken = 0f;
            foreach (Enemy enemy in Enemy.All.ToArray())
            {
                if (enemy.IsDead || Vector3.Distance(enemy.Chest, from) > DrainRange) continue;
                Fx.Beam(enemy.Chest, from, color, 0.5f, 0.1f);
                for (int i = 0; i < 6; i++) Fx.Puff(enemy.Chest, (from - enemy.Chest) * Random.Range(1.5f, 2.5f), color, 0.08f, 0.45f);
                if (!mine) continue;
                enemy.HitRpc(Magic(20f * power, Element.None, Vector3.zero, from));
                taken += 20f * power;
            }
            if (mine && PlayerBody.Local != null && taken > 0f)
            {
                PlayerBody.Local.Health.Heal(taken * 0.6f);
                Fx.Number(from + Vector3.up * 0.6f, $"+{Mathf.RoundToInt(taken * 0.6f)}", new Color(0.5f, 1f, 0.5f), 0.6f);
            }
        }

        /// <summary>A whirl that walks to the aimed point, pulls enemies in and grinds them.</summary>
        static IEnumerator Tornado(Vector3 from, Vector3 target, Color color, float power, bool mine)
        {
            Vector3 center = Ground(from + Victims.Flat(target - from).normalized * 1.5f);
            target = Ground(target);
            Sfx.Play(Sound.Gravity, center);
            float until = Time.time + 4.5f, pullAt = 0f;
            while (Time.time < until)
            {
                center = Vector3.MoveTowards(center, target, 4f * Time.deltaTime);
                for (int i = 0; i < 5; i++)
                {
                    float up = Random.value * 3.5f, angle = Random.value * 360f;
                    Vector3 edge = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * (0.3f + up * 0.35f);
                    Fx.Puff(center + edge + Vector3.up * up, Vector3.Cross(Vector3.up, edge).normalized * 5f + Vector3.up * 1.5f, color, 0.12f, 0.35f);
                }
                if (mine && Time.time >= pullAt)
                {
                    pullAt = Time.time + 0.25f;
                    foreach (Enemy enemy in Enemy.All.ToArray())
                    {
                        Vector3 to = Victims.Flat(center - enemy.transform.position);
                        if (enemy.IsDead || to.magnitude > WellRadius) continue;
                        Vector3 pull = to.magnitude > 0.8f ? to.normalized * 5f : Vector3.zero;
                        enemy.HitRpc(Magic(5f * power, Element.None, pull, center));
                    }
                }
                yield return null;
            }
        }

        static IEnumerator Meteor(Vector3 target, Color color, float power, bool mine)
        {
            target = Ground(target);
            Sfx.Play(Sound.Meteor, target);
            Fx.Zone(target, color, MeteorRadius, MeteorDelay);
            Vector3 sky = target + new Vector3(3f, 14f, -3f);
            Missile rock = Instantiate(Fx.Ball, sky, Quaternion.identity);
            rock.enabled = false;
            rock.transform.localScale *= 5f;
            for (float t = 0f; t < MeteorDelay; t += Time.deltaTime)
            {
                rock.transform.position = Vector3.Lerp(sky, target, t / MeteorDelay);
                Fx.Puff(rock.transform.position, Random.insideUnitSphere, color, 0.5f, 0.6f);
                yield return null;
            }
            Destroy(rock.gameObject);
            Sfx.Play(Sound.Explosion, target);
            Fx.Burst(target + Vector3.up * 0.5f, color, 90, 7f, 0.14f, 0.9f);
            Fx.Ring(target, color, MeteorRadius * 1.3f, 0.5f);
            if (!mine) yield break;
            foreach (Enemy enemy in Enemy.All.ToArray())
            {
                if (enemy.IsDead || Victims.Flat(enemy.transform.position - target).magnitude > MeteorRadius) continue;
                Hit hit = Magic(110f * power, Element.Fire, Away(enemy, target) * 5f, target);
                hit.Stun = 1f;
                enemy.HitRpc(hit);
            }
        }

        static Vector3 Ground(Vector3 point) =>
            Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 12f, Victims.WorldMask, QueryTriggerInteraction.Ignore) ? hit.point : point;
    }
}
