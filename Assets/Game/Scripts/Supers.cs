using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace Guild
{
    /// <summary>
    /// Super moves of weapons. Every computer shows them; only the copy of the player who did the move
    /// (mine = true) deals damage.
    /// </summary>
    public class Supers : MonoBehaviour
    {
        static readonly Color Energy = new Color(1f, 0.85f, 0.35f);
        static readonly int Tint = Shader.PropertyToID("_BaseColor");

        static Supers instance;
        static Mesh crescent;

        /// <summary>Last move of the local player, for tests.</summary>
        public static ItemKind Last { get; set; }

        static Supers Instance
        {
            get
            {
                if (instance == null) instance = new GameObject("Supers").AddComponent<Supers>();
                return instance;
            }
        }

        /// <summary>The move goes where the player looks. Energy is already paid.</summary>
        public static void Launch(ItemKind kind, float damage, Element element)
        {
            Transform head = Camera.main.transform;
            Vector3 from = head.position + Vector3.down * 0.35f;
            Vector3 to = AimDot.Target(head.position, head.forward, out _);
            bool archery = kind is ItemKind.Bow or ItemKind.Crossbow;
            damage *= PlayerSkills.Bonus(archery ? Skill.Archery : Skill.Combat) * Mastery.Bonus(kind);
            Last = kind;
            Mastery.Train(kind, 3);
            Fx.Number(head.position + head.forward * 1.8f + Vector3.up * 0.35f, Arsenal.Stats(kind).Super + "!", Energy, 0.4f);
            Show(kind, from, to, damage, element, true);
            if (NetworkPlayer.Local != null) NetworkPlayer.Local.SuperRpc(kind, from, to, element);
            if (World.Instance != null) World.Instance.SuperDoneRpc();
        }

        public static void Show(ItemKind kind, Vector3 from, Vector3 to, float damage, Element element, bool mine)
        {
            Color color = element == Element.None ? Energy : Arsenal.Tint(element);
            Vector3 direction = (to - from).normalized, level = Victims.Flat(direction).normalized;
            if (level == Vector3.zero) level = Vector3.forward;
            var move = new Move { From = from, To = to, Direction = direction, Level = level, Floor = Floor(from), Damage = damage, Element = element, Color = color, Mine = mine };
            Supers all = Instance;
            switch (kind)
            {
                case ItemKind.Sword: all.StartCoroutine(Wave(move)); break;
                case ItemKind.Katana: all.StartCoroutine(Rush(move)); break;
                case ItemKind.Greatsword: all.StartCoroutine(Rift(move)); break;
                case ItemKind.Axe: all.StartCoroutine(Boomerang(move)); break;
                case ItemKind.Hammer: Quake(move); break;
                case ItemKind.Mace: all.StartCoroutine(Pillar(move)); break;
                case ItemKind.Spear: Pierce(move); break;
                case ItemKind.Dagger: ShadowStep(move); break;
                case ItemKind.Claws: all.StartCoroutine(Flurry(move)); break;
                case ItemKind.Scythe: all.StartCoroutine(Reap(move)); break;
                case ItemKind.Glaive: all.StartCoroutine(Cyclone(move)); break;
                case ItemKind.Shield: Shockwave(move); break;
                case ItemKind.Bow: all.StartCoroutine(ArrowRain(move)); break;
                case ItemKind.Crossbow: BlastBolt(move); break;
                case ItemKind.Hatchet: Fell(move, true); break;
                case ItemKind.Pickaxe: Fell(move, false); break;
            }
        }

        struct Move
        {
            public Vector3 From, To, Direction, Level, Floor;
            public float Damage;
            public Element Element;
            public Color Color;
            public bool Mine;

            public void Strike(Enemy enemy, float scale, Vector3 push, float stun = 0f, float bleed = 0f)
            {
                if (Mine) enemy.HitRpc(new Hit { Damage = Damage * scale, Push = push, Stun = stun, Bleed = bleed, From = From, Element = Element, BreaksShield = true });
            }
        }

        // ---------- helpers ----------

        static Vector3 Floor(Vector3 point) =>
            Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 12f, Victims.WorldMask, QueryTriggerInteraction.Ignore) ? hit.point : Victims.Flat(point);

        static void Around(Vector3 center, float radius, Action<Enemy> action)
        {
            foreach (Enemy enemy in Enemy.All.ToArray())
                if (!enemy.IsDead && Victims.Flat(enemy.transform.position - center).magnitude < radius && Mathf.Abs(enemy.Chest.y - center.y) < 4f) action(enemy);
        }

        static Vector3 Away(Enemy enemy, Vector3 from) => Victims.Flat(enemy.transform.position - from).normalized;

        /// <summary>Distance without a wall on the way.</summary>
        static float Free(Vector3 from, Vector3 direction, float range) =>
            Physics.Raycast(from, direction, out RaycastHit hit, range, Victims.WorldMask, QueryTriggerInteraction.Ignore) ? hit.distance : range;

        static GameObject Glowing(Mesh mesh, Color color, float scale)
        {
            var made = new GameObject("Super");
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Fx.Glow;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            made.transform.localScale = Vector3.one * scale;
            Paint(made, color);
            return made;
        }

        static void Paint(GameObject thing, Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor(Tint, color);
            thing.GetComponent<Renderer>().SetPropertyBlock(block);
        }

        /// <summary>Flat blade of energy, a metre to each side, bent backwards.</summary>
        static Mesh Crescent()
        {
            if (crescent != null) return crescent;
            const int parts = 18;
            var points = new Vector3[(parts + 1) * 2];
            var colors = new Color[points.Length];
            var triangles = new List<int>();
            for (int i = 0; i <= parts; i++)
            {
                float angle = Mathf.Lerp(-75f, 75f, i / (float)parts) * Mathf.Deg2Rad, thickness = 0.45f * Mathf.Cos(angle * 1.15f);
                Vector3 rim = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                points[i * 2] = rim;
                points[i * 2 + 1] = rim * (1f - Mathf.Max(0.02f, thickness));
                colors[i * 2] = colors[i * 2 + 1] = Color.white;
                if (i == parts) continue;
                int a = i * 2;
                triangles.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3, a, a + 2, a + 1, a + 2, a + 3, a + 1 });
            }
            crescent = new Mesh { name = "Crescent", vertices = points, colors = colors };
            crescent.SetTriangles(triangles, 0);
            crescent.RecalculateBounds();
            return crescent;
        }

        // ---------- moves ----------

        static IEnumerator Wave(Move m)
        {
            const float speed = 17f, range = 15f;
            Sfx.Play(Sound.Slash, m.From);
            GameObject blade = Glowing(Crescent(), m.Color, 1.5f), core = Glowing(Crescent(), Color.white, 1.25f);
            Quaternion turn = Quaternion.LookRotation(m.Direction) * Quaternion.Euler(0f, 0f, 24f);
            float length = Free(m.From, m.Direction, range);
            var struck = new HashSet<Enemy>();
            for (float gone = 0f; gone < length; gone += speed * Time.deltaTime)
            {
                Vector3 place = m.From + m.Direction * gone;
                blade.transform.SetPositionAndRotation(place, turn);
                core.transform.SetPositionAndRotation(place - m.Direction * 0.1f, turn);
                Fx.Puff(place + turn * new Vector3(Random.Range(-1.4f, 1.4f), 0f, 0f), -m.Direction, m.Color, 0.09f, 0.4f);
                foreach (Enemy enemy in Enemy.All.ToArray())
                {
                    if (enemy.IsDead || struck.Contains(enemy) || Victims.DistanceToSegment(enemy.Chest, place, place + m.Direction * 0.8f) > 1.5f) continue;
                    struck.Add(enemy);
                    m.Strike(enemy, 1f, m.Level * 5f);
                    Fx.Burst(enemy.Chest, m.Color, 14, 3f);
                }
                yield return null;
            }
            Fx.Burst(m.From + m.Direction * length, m.Color, 25, 4f);
            Destroy(blade);
            Destroy(core);
        }

        static IEnumerator Rush(Move m)
        {
            float length = Mathf.Max(0f, Free(m.From, m.Level, 7f) - 0.6f);
            Sfx.Play(Sound.Slash, m.From);
            if (m.Mine && PlayerBody.Local != null) PlayerBody.Local.Rush(m.Level * length, 0.18f);
            Vector3 end = m.From + m.Level * length;
            for (int i = 0; i < 4; i++) Fx.Beam(m.From + Random.insideUnitSphere * 0.4f, end + Random.insideUnitSphere * 0.4f, m.Color, 0.35f, 0.1f);
            yield return new WaitForSeconds(0.28f);
            foreach (Enemy enemy in Enemy.All.ToArray())
            {
                if (enemy.IsDead || Victims.DistanceToSegment(enemy.Chest, m.From, end + m.Level) > 1.5f) continue;
                m.Strike(enemy, 1f, Vector3.zero, 0.5f, m.Damage * 0.6f);
                Vector3 side = Quaternion.Euler(0f, 60f, 0f) * m.Level;
                Fx.Beam(enemy.Chest - side + Vector3.up * 0.5f, enemy.Chest + side - Vector3.up * 0.5f, Color.white, 0.3f, 0f);
                Fx.Burst(enemy.Chest, new Color(0.9f, 0.1f, 0.15f), 16, 4f);
                Sfx.Play(Sound.HitHeavy, enemy.Chest);
            }
        }

        static IEnumerator Rift(Move m)
        {
            const int steps = 9;
            float length = Free(m.From, m.Level, 10f);
            var struck = new HashSet<Enemy>();
            for (int i = 1; i <= steps && i * 1.1f < length + 1f; i++)
            {
                Vector3 place = Floor(m.From + m.Level * (i * 1.1f));
                Sfx.Play(Sound.Push, place, 0.6f);
                Fx.Burst(place, new Color(0.5f, 0.42f, 0.35f), 18, 4f, 0.14f, 0.7f);
                Fx.Burst(place + Vector3.up * 0.2f, m.Color, 8, 3f);
                Fx.Beam(place, place + Vector3.up * 1.8f + Random.insideUnitSphere * 0.5f, m.Color, 0.3f, 0.2f);
                Around(place, 1.5f, enemy =>
                {
                    if (struck.Add(enemy)) m.Strike(enemy, 1f, m.Level * 4f, 1.4f);
                });
                yield return new WaitForSeconds(0.05f);
            }
        }

        static IEnumerator Boomerang(Move m)
        {
            const float range = 10f, time = 1.3f;
            GameObject axe = NetworkPlayer.Look(ItemKind.Axe);
            if (axe == null) axe = Glowing(Crescent(), m.Color, 0.5f);
            Vector3 side = Vector3.Cross(Vector3.up, m.Level);
            float length = Mathf.Min(range, Free(m.From, m.Level, range)), whoosh = 0f;
            var next = new Dictionary<Enemy, float>();
            for (float t = 0f; t < 1f; t += Time.deltaTime / time)
            {
                float angle = t * Mathf.PI * 2f;
                Vector3 place = m.From + m.Level * (length * 0.5f * (1f - Mathf.Cos(angle))) + side * (Mathf.Sin(angle) * (t < 0.5f ? 0.3f : 2.2f)); // straight there, a wide arc back
                axe.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, Time.time * 1400f, 90f));
                Fx.Puff(place, Vector3.zero, m.Color, 0.1f, 0.3f);
                if (Time.time > whoosh)
                {
                    whoosh = Time.time + 0.2f;
                    Sfx.Play(Sound.Swing, place);
                }
                Around(place, 1.4f, enemy =>
                {
                    if (next.TryGetValue(enemy, out float ready) && Time.time < ready) return;
                    next[enemy] = Time.time + 0.45f;
                    m.Strike(enemy, 1f, Away(enemy, place) * 2f);
                    Sfx.Play(Sound.HitHeavy, place, 0.7f);
                });
                yield return null;
            }
            Destroy(axe);
        }

        static void Quake(Move m)
        {
            const float radius = 4.5f;
            Sfx.Play(Sound.Explosion, m.Floor);
            for (int i = 1; i <= 3; i++) Fx.Ring(m.Floor, m.Color, radius * i / 3f, 0.25f + 0.12f * i);
            for (int i = 0; i < 14; i++) Fx.Burst(m.Floor + Quaternion.Euler(0f, i * 26f, 0f) * Vector3.forward * (radius * 0.6f), new Color(0.5f, 0.42f, 0.35f), 5, 3f, 0.12f, 0.7f);
            Around(m.Floor, radius, enemy => m.Strike(enemy, 1f, Away(enemy, m.Floor) * 6f, 1.6f));
            if (!m.Mine || World.Instance == null) return;
            // The same blow drives all nails around.
            foreach (StructureView view in StructureSet.Instance.Views)
                if (Victims.Flat(view.transform.position - m.Floor).magnitude < radius + 1f) World.Instance.HammerStructureRpc(view.Data.Id, true);
            BuildSite[] sites = Places.Instance.sites;
            for (int i = 0; i < sites.Length; i++)
                if (World.Instance.PlotAt(i).UnderWork && Victims.Flat(sites[i].Chest - m.Floor).magnitude < radius + 2f) World.Instance.HammerPlotRpc(i, true);
        }

        static IEnumerator Pillar(Move m)
        {
            Vector3 place = Floor(m.To + Vector3.up * 0.5f);
            Sfx.Play(Sound.Charge, place);
            Fx.Zone(place, m.Color, 2.4f, 0.45f);
            yield return new WaitForSeconds(0.45f);
            GameObject light = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(light.GetComponent<Collider>());
            light.GetComponent<Renderer>().sharedMaterial = Fx.Glow;
            Sfx.Play(Sound.Explosion, place);
            Fx.Burst(place + Vector3.up * 0.5f, m.Color, 60, 6f, 0.1f, 0.8f);
            Fx.Ring(place, m.Color, 3.5f);
            Around(place, 2.6f, enemy => m.Strike(enemy, 1f, Away(enemy, place) * 3f, 1.5f));
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
            {
                light.transform.position = place + Vector3.up * 8f;
                light.transform.localScale = new Vector3(3.6f * (1f - t), 8f, 3.6f * (1f - t));
                Paint(light, new Color(m.Color.r, m.Color.g, m.Color.b, 0.6f * (1f - t)));
                yield return null;
            }
            Destroy(light);
        }

        static void Pierce(Move m)
        {
            float length = Free(m.From, m.Direction, 15f);
            Vector3 end = m.From + m.Direction * length;
            Sfx.Play(Sound.Zap, m.From);
            Sfx.Play(Sound.Slash, m.From);
            for (int i = 0; i < 5; i++) Fx.Beam(m.From, end, i == 0 ? Color.white : m.Color, 0.45f, 0.06f * i);
            for (float d = 1f; d < length; d += 0.7f) Fx.Burst(m.From + m.Direction * d, m.Color, 3, 1.5f);
            foreach (Enemy enemy in Enemy.All.ToArray())
                if (!enemy.IsDead && Victims.DistanceToSegment(enemy.Chest, m.From, end) < 1f) m.Strike(enemy, 1f, m.Level * 7f, 0.4f);
        }

        static void ShadowStep(Move m)
        {
            Enemy best = null;
            float angle = 25f;
            foreach (Enemy enemy in Enemy.All)
            {
                Vector3 to = enemy.Chest - m.From;
                if (enemy.IsDead || to.magnitude > 12f || Vector3.Angle(to, m.Direction) > angle || !Victims.Sees(m.From, enemy.Chest)) continue;
                angle = Vector3.Angle(to, m.Direction);
                best = enemy;
            }
            Sfx.Play(Sound.Slash, m.From);
            Fx.Burst(m.From, new Color(0.25f, 0.15f, 0.35f), 40, 3f, 0.15f, 0.8f);
            if (best == null)
            {
                // Nobody to step to: a fan of blades.
                if (m.Mine)
                    for (int i = -2; i <= 2; i++)
                    {
                        Vector3 way = Quaternion.Euler(0f, i * 9f, 0f) * m.Direction;
                        Missile.AtEnemies(Fx.Arrow, m.From + way * 0.4f, way * 24f, m.Color, new Hit { Damage = m.Damage * 0.4f, Push = way, From = m.From, Element = m.Element });
                    }
                return;
            }
            if (m.Mine && PlayerBody.Local != null && best.Kind != EnemyKind.Dummy)
            {
                Vector3 behind = best.transform.position - best.transform.forward * 1.3f;
                if (NavMesh.SamplePosition(behind, out NavMeshHit spot, 1.5f, NavMesh.AllAreas))
                {
                    PlayerBody.Local.TeleportTo(spot.position);
                    PlayerBody.Local.LookAt(best.Chest);
                }
            }
            for (int i = 0; i < 3; i++) Fx.Beam(best.Chest + Random.onUnitSphere, best.Chest - Random.onUnitSphere, m.Color, 0.35f, 0f);
            Fx.Burst(best.Chest, new Color(0.9f, 0.1f, 0.15f), 25, 4f);
            Sfx.Play(Sound.HitHeavy, best.Chest);
            m.Strike(best, 1f, Vector3.zero, 0.8f, m.Damage * 0.3f);
        }

        static IEnumerator Flurry(Move m)
        {
            for (int i = 0; i < 10; i++)
            {
                Vector3 center = m.Mine && PlayerBody.Local != null ? PlayerBody.Local.HeadPosition + Vector3.down * 0.35f : m.From;
                Vector3 level = m.Mine && Camera.main != null ? Victims.Flat(Camera.main.transform.forward).normalized : m.Level;
                Vector3 front = center + level * 1.5f, side = Quaternion.AngleAxis(Random.Range(0f, 180f), level) * Vector3.Cross(Vector3.up, level);
                Vector3 place = front + Random.insideUnitSphere * 0.5f;
                for (int claw = -1; claw <= 1; claw++) Fx.Beam(place - side + Vector3.up * (claw * 0.13f), place + side + Vector3.up * (claw * 0.13f), m.Color, 0.18f, 0f);
                Sfx.Play(Sound.Swing, front);
                Around(center + level * 1.6f, 2.2f, enemy =>
                {
                    m.Strike(enemy, 1f, Vector3.zero, 0.15f);
                    Fx.Burst(enemy.Chest, m.Color, 5, 2.5f);
                });
                yield return new WaitForSeconds(0.11f);
            }
        }

        static IEnumerator Reap(Move m)
        {
            const float radius = 4.2f;
            Sfx.Play(Sound.Slash, m.From);
            GameObject blade = Glowing(Crescent(), m.Color, radius);
            int count = 0;
            Around(m.Floor, radius, enemy =>
            {
                m.Strike(enemy, 1f, Away(enemy, m.From) * 2f);
                Fx.Beam(enemy.Chest, m.From, new Color(0.9f, 0.1f, 0.2f), 0.5f, 0.2f);
                if (enemy.Kind != EnemyKind.Dummy) count++;
            });
            if (m.Mine && count > 0 && PlayerBody.Local != null) PlayerBody.Local.Health.Heal(12f * count);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
            {
                blade.transform.SetPositionAndRotation(m.From + Vector3.down * 0.2f, Quaternion.LookRotation(m.Level) * Quaternion.Euler(0f, -360f * t, 0f));
                yield return null;
            }
            Destroy(blade);
        }

        static IEnumerator Cyclone(Move m)
        {
            const float time = 2.6f, radius = 2.6f;
            float length = Mathf.Max(0f, Free(m.From, m.Level, 9f) - 1f), hitAt = 0f;
            var blades = new GameObject[3];
            for (int i = 0; i < blades.Length; i++) blades[i] = Glowing(Crescent(), m.Color, 1.2f + i * 0.4f);
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                Vector3 center = Floor(m.From + m.Level * (length * t / time));
                for (int i = 0; i < blades.Length; i++)
                    blades[i].transform.SetPositionAndRotation(center + Vector3.up * (0.5f + i * 0.55f), Quaternion.Euler(0f, Time.time * 900f + i * 120f, 0f));
                Vector3 edge = Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * radius;
                Fx.Puff(center + edge + Vector3.up * Random.value * 1.5f, -edge * 1.5f + Vector3.Cross(Vector3.up, edge) * 2f, m.Color, 0.1f, 0.5f);
                if (Time.time >= hitAt)
                {
                    hitAt = Time.time + 0.28f;
                    Sfx.Play(Sound.Swing, center, 0.7f);
                    Around(center, radius, enemy => m.Strike(enemy, 1f, -Away(enemy, center) * 3f));
                }
                yield return null;
            }
            foreach (GameObject blade in blades) Destroy(blade);
        }

        static void Shockwave(Move m)
        {
            Sfx.Play(Sound.Push, m.From);
            Sfx.Play(Sound.Explosion, m.From, 0.5f);
            for (int i = 0; i < 70; i++)
            {
                Vector3 way = Quaternion.Euler(Random.Range(-10f, 10f), Random.Range(-45f, 45f), 0f) * Vector3.forward;
                Fx.Puff(m.From, Quaternion.LookRotation(m.Level) * way * Random.Range(10f, 18f), m.Color, 0.12f, 0.45f);
            }
            Around(m.Floor, 7f, enemy =>
            {
                if (Vector3.Angle(m.Level, Away(enemy, m.From)) < 55f) m.Strike(enemy, 1f, Away(enemy, m.From) * 11f, 1.8f);
            });
        }

        static IEnumerator ArrowRain(Move m)
        {
            const float radius = 3.2f;
            Vector3 place = Floor(m.To + Vector3.up * 0.5f);
            Sfx.Play(Sound.BowShot, m.From);
            Fx.Zone(place, m.Color, radius, 0.6f);
            yield return new WaitForSeconds(0.6f);
            for (int volley = 0; volley < 6; volley++)
            {
                for (int i = 0; i < 6; i++)
                {
                    Vector2 spot = Random.insideUnitCircle * radius;
                    Missile.Show(Fx.Arrow, place + new Vector3(spot.x, 7f, spot.y), Vector3.down * 28f, m.Color);
                }
                Sfx.Play(Sound.BowShot, place, 0.6f);
                yield return new WaitForSeconds(0.24f);
                Around(place, radius, enemy => m.Strike(enemy, 1f, Vector3.zero, 0.15f));
            }
        }

        static void BlastBolt(Move m)
        {
            Sfx.Play(Sound.BowShot, m.From);
            Vector3 velocity = m.Direction * 34f;
            if (!m.Mine)
            {
                Missile.Show(Fx.Ball, m.From, velocity, m.Color);
                return;
            }
            var hit = new Hit { Damage = m.Damage, Push = m.Direction * 5f, Stun = 0.8f, From = m.From, Element = m.Element == Element.None ? Element.Fire : m.Element, BreaksShield = true };
            Missile.AtEnemies(Fx.Ball, m.From + m.Direction * 0.3f, velocity, m.Color, hit, 3.4f);
        }

        /// <summary>Tools: everything of the right sort around falls apart.</summary>
        static void Fell(Move m, bool trees)
        {
            const float radius = 6f;
            Sfx.Play(Sound.Slash, m.From);
            Fx.Ring(m.Floor, m.Color, radius, 0.4f);
            Around(m.Floor, radius * 0.6f, enemy => m.Strike(enemy, 1f, Away(enemy, m.Floor) * 4f, 1f));
            if (!m.Mine || World.Instance == null) return;
            int level = World.Instance.Tier(trees ? ItemKind.Hatchet : ItemKind.Pickaxe);
            foreach (HarvestNode node in Places.Instance.nodes)
                if (!node.Felled && (trees ? node.Info.Tree : node.Info.Rock) && level >= node.Info.Tier && Victims.Flat(node.transform.position - m.Floor).magnitude < radius)
                    World.Instance.HarvestRpc(node.index, HarvestNode.Power(level) * 3f, m.From);
            PlayerSkills.Train(Skill.Gather, 3);
        }
    }
}
