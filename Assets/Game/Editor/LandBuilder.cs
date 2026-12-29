using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static Guild.Editor.Kit;
using static Guild.Editor.VillageModels;

namespace Guild.Editor
{
    /// <summary>
    /// The island around the old fort: hills, beaches, a snowy mountain, a swamp, forests and a burnt waste.
    /// Its shape is in Relief; here are the meshes, trees, rocks, plants, wild packs and camps.
    /// </summary>
    public static class LandBuilder
    {
        const float Half = Relief.Half, Cliff = 23.2f;

        static readonly (string title, EnemyKind[] guards, bool treasure, int danger)[] CampPlan =
        {
            ("Разорённый хутор", new[] { EnemyKind.Bandit, EnemyKind.Marksman, EnemyKind.Bandit }, false, 0),
            ("Становище гоблинов", new[] { EnemyKind.Goblin, EnemyKind.Goblin, EnemyKind.Archer, EnemyKind.Shaman }, false, 0),
            ("Старое кладбище", new[] { EnemyKind.Skeleton, EnemyKind.Skeleton, EnemyKind.Shieldbearer, EnemyKind.Marksman }, false, 1),
            ("Логово тролля", new[] { EnemyKind.Troll }, true, 1),
            ("Затонувший храм", new[] { EnemyKind.Wraith, EnemyKind.Spider, EnemyKind.Spider, EnemyKind.Wraith }, true, 1),
            ("Круг камней", new[] { EnemyKind.Golem, EnemyKind.Treant }, true, 1),
            ("Разбитый корабль", new[] { EnemyKind.Skeleton, EnemyKind.Skeleton, EnemyKind.Skeleton }, true, 0),
        };

        static readonly Dictionary<Biome, (int danger, EnemyKind[] kinds)[]> Wild = new()
        {
            [Biome.Meadow] = new[]
            {
                (0, new[] { EnemyKind.Deer, EnemyKind.Deer, EnemyKind.Deer }), (0, new[] { EnemyKind.Boar, EnemyKind.Boar }), (0, new[] { EnemyKind.Deer, EnemyKind.Deer }),
                (0, new[] { EnemyKind.Goblin, EnemyKind.Goblin }), (0, new[] { EnemyKind.Slime, EnemyKind.Slime }),
            },
            [Biome.Grove] = new[] { (0, new[] { EnemyKind.Deer, EnemyKind.Deer, EnemyKind.Deer }), (0, new[] { EnemyKind.Wolf, EnemyKind.Wolf }), (0, new[] { EnemyKind.Bat, EnemyKind.Bat, EnemyKind.Bat }), (0, new[] { EnemyKind.Boar, EnemyKind.Boar }) },
            [Biome.Forest] = new[] { (0, new[] { EnemyKind.Wolf, EnemyKind.Wolf, EnemyKind.Wolf }), (1, new[] { EnemyKind.Spider, EnemyKind.Spider, EnemyKind.Spider }), (0, new[] { EnemyKind.Goblin, EnemyKind.Goblin, EnemyKind.Archer }), (1, new[] { EnemyKind.Treant }) },
            [Biome.Swamp] = new[] { (0, new[] { EnemyKind.Slime, EnemyKind.Slime, EnemyKind.Slime }), (1, new[] { EnemyKind.Spider, EnemyKind.Spider, EnemyKind.Bat }), (1, new[] { EnemyKind.Wraith }) },
            [Biome.Peaks] = new[] { (1, new[] { EnemyKind.Golem }), (1, new[] { EnemyKind.Wolf, EnemyKind.Wolf, EnemyKind.Wolf, EnemyKind.Wolf }), (1, new[] { EnemyKind.Bat, EnemyKind.Bat, EnemyKind.Bat, EnemyKind.Bat }) },
            [Biome.Waste] = new[] { (1, new[] { EnemyKind.Skeleton, EnemyKind.Skeleton, EnemyKind.Skeleton }), (1, new[] { EnemyKind.Imp, EnemyKind.Imp, EnemyKind.Imp }), (1, new[] { EnemyKind.Wraith, EnemyKind.Wraith }) },
        };

        public static void Build(Places places)
        {
            Transform root = new GameObject("Land").transform;
            Ground(root);
            Sea(root);
            Ruins(root);
            places.camps = new Camp[CampPlan.Length];
            for (int i = 0; i < CampPlan.Length; i++) places.camps[i] = BuildCamp(root, i);
            places.zones = Zones(root);
            places.nodes = PlantNodes(root);
            Scenery(root);
            Plants(root);
            places.map = Map();
            places.guestRoad = Point("Guest Road", root, Relief.At(6f, -62f));
            places.guestSpot = Point("Guest Spot", root, new Vector3(0f, 0f, -20.5f));
            places.watchSpots = new Transform[4];
            for (int i = 0; i < 4; i++) places.watchSpots[i] = Point($"Watch {i + 1}", root, new[] { new Vector3(1.5f, 0f, -21f), new Vector3(20.5f, 0f, -4f), new Vector3(-1.5f, 0f, 5.5f), new Vector3(-20.5f, 0f, -4f) }[i]);
            root.gameObject.AddComponent<Nature>();
        }

        // ---------- ground ----------

        static Color Grass(Biome biome) => biome switch
        {
            Biome.Forest => new Color(0.2f, 0.3f, 0.14f), Biome.Swamp => new Color(0.27f, 0.28f, 0.14f), Biome.Peaks => new Color(0.3f, 0.36f, 0.24f),
            Biome.Waste => new Color(0.36f, 0.27f, 0.19f), Biome.Grove => new Color(0.46f, 0.4f, 0.14f), _ => new Color(0.31f, 0.42f, 0.14f),
        };

        static readonly Vector2[] Around = { new(0f, 0f), new(6f, 0f), new(-6f, 0f), new(0f, 6f), new(0f, -6f), new(3f, 3f), new(-3f, -3f), new(3f, -3f), new(-3f, 3f) };

        static Color Blend(float x, float z)
        {
            Color mixed = Color.clear;
            foreach (Vector2 step in Around) mixed += Grass(Relief.BiomeAt(x + step.x, z + step.y)) / Around.Length;
            return mixed * (0.85f + 0.3f * Mathf.PerlinNoise(x * 0.05f + 20f, z * 0.05f + 20f));
        }

        static float Ramp(float from, float to, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));

        /// <summary>Layers of the ground: red is dirt, green is rock, blue is sand, alpha is snow.</summary>
        static Color Layers(Vector3 p, Vector3 normal)
        {
            Biome biome = Relief.BiomeAt(p.x, p.z);
            float noise = Mathf.PerlinNoise(p.x * 0.11f + 70f, p.z * 0.11f + 70f);
            float dirt = 1f - Ramp(1.1f, 2.6f, Relief.ToRoad(p.x, p.z));
            if (Places.OnPath(p.x, p.z)) dirt = 1f;
            foreach (Vector3 camp in Relief.Clearings) dirt = Mathf.Max(dirt, 0.9f * (1f - Ramp(3f, 8f, (new Vector2(camp.x - p.x, camp.z - p.z)).magnitude)));
            if (biome == Biome.Waste) dirt = Mathf.Max(dirt, Ramp(0.35f, 0.65f, noise) * 0.95f);
            if (biome == Biome.Swamp) dirt = Mathf.Max(dirt, 1f - Ramp(-2.5f, -1.7f, p.y));
            if (biome == Biome.Forest) dirt = Mathf.Max(dirt, 0.55f * Ramp(0.55f, 0.8f, noise));
            float rock = Mathf.Max(1f - Ramp(0.72f, 0.87f, normal.y), biome == Biome.Peaks ? Ramp(0.45f, 0.75f, noise) * 0.8f : 0f);
            float sand = biome == Biome.Swamp ? 0f : (1f - Ramp(-1.7f, -0.9f, p.y + (noise - 0.5f) * 0.6f)) * Ramp(90f, 104f, new Vector2(p.x, p.z).magnitude);
            float snow = Ramp(11f, 16f, p.y + (noise - 0.5f) * 6f) * Ramp(0.6f, 0.78f, normal.y);
            return new Color(dirt, rock * (1f - dirt * 0.8f), sand, snow);
        }

        static void Ground(Transform root)
        {
            Material material = Asset("Ground", "Guild/Ground");
            foreach ((string slot, string file) in new[] { ("_Grass", "Grass"), ("_Moss", "Moss"), ("_Dirt", "Dirt"), ("_Rock", "Rock"), ("_Sand", "Sand") }) material.SetTexture(slot, Packs.Texture("Ground/" + file));
            EditorUtility.SetDirty(material);
            var solid = new GameObject("Ground");
            solid.transform.SetParent(root, false);
            const int pieces = 10, cells = 20;
            const float span = Half * 2f / pieces, tile = span / cells;
            for (int px = 0; px < pieces; px++)
                for (int pz = 0; pz < pieces; pz++)
                {
                    var corner = new Vector3(-Half + px * span, 0f, -Half + pz * span);
                    int side = cells + 1;
                    var vertices = new Vector3[side * side];
                    var normals = new Vector3[vertices.Length];
                    var colors = new Color[vertices.Length];
                    var tints = new Vector3[vertices.Length];
                    for (int z = 0; z < side; z++)
                        for (int x = 0; x < side; x++)
                        {
                            int i = z * side + x;
                            Vector3 p = Relief.At(corner.x + x * tile, corner.z + z * tile);
                            vertices[i] = p - corner;
                            normals[i] = Relief.Normal(p.x, p.z);
                            colors[i] = Layers(p, normals[i]);
                            Color tint = Blend(p.x, p.z);
                            tints[i] = new Vector3(tint.r, tint.g, tint.b);
                        }
                    var triangles = new int[cells * cells * 6];
                    for (int z = 0, t = 0; z < cells; z++)
                        for (int x = 0; x < cells; x++, t += 6)
                        {
                            int i = z * side + x;
                            (triangles[t], triangles[t + 1], triangles[t + 2], triangles[t + 3], triangles[t + 4], triangles[t + 5]) = (i, i + side, i + 1, i + 1, i + side, i + side + 1);
                        }
                    var mesh = new Mesh { name = $"Ground {px}-{pz}", vertices = vertices, normals = normals, colors = colors, triangles = triangles };
                    mesh.SetUVs(1, tints);
                    mesh.RecalculateBounds();
                    Shape.Store(mesh);
                    GameObject made = Shape.Make(mesh, solid.transform, corner, material);
                    made.AddComponent<MeshCollider>().sharedMesh = mesh;
                }
            WorldScene.Walkable(solid);
        }

        static void Sea(Transform root)
        {
            // Nobody can swim: the water ends where it gets too deep.
            Transform border = Point("Border", root, Vector3.zero);
            const int parts = 96;
            for (int i = 0; i < parts; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, i * 360f / parts, 0f);
                float far = 100f;
                while (far < Half - 3f && Relief.Height((turn * Vector3.forward).x * far, (turn * Vector3.forward).z * far) > Relief.Wade) far += 0.5f;
                Transform wall = Point("Deep", border, turn * Vector3.forward * far);
                wall.localRotation = turn;
                Collider(wall.gameObject, Vector3.zero, new Vector3(far * 0.0654f + 5f, 30f, 1f));
            }

            const float tile = 2.5f, half = 170f;
            int side = Mathf.RoundToInt(half * 2f / tile) + 1;
            var place = new int[side * side];
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            for (int i = 0; i < place.Length; i++)
            {
                float x = -half + i % side * tile, z = -half + i / side * tile;
                place[i] = vertices.Count;
                vertices.Add(new Vector3(x, 0f, z));
                colors.Add(new Color(Mathf.Clamp01(1f - (Relief.Sea - Relief.Height(x, z)) / 3.2f), Relief.Muddy(x, z), 0f));
            }
            for (int z = 0; z < side - 1; z++)
                for (int x = 0; x < side - 1; x++)
                {
                    int a = z * side + x;
                    float lowest = new[] { a, a + 1, a + side, a + side + 1 }.Min(i => Relief.Height(vertices[i].x, vertices[i].z));
                    if (lowest > Relief.Sea + 0.3f) continue;
                    triangles.AddRange(new[] { a, a + side, a + 1, a + 1, a + side, a + side + 1 });
                }
            // The open sea up to the horizon.
            foreach (Vector3 way in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left })
            {
                Vector3 along = Vector3.Cross(Vector3.up, way);
                const float end = 520f;
                int start = vertices.Count;
                const int steps = 12;
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps * 2f - 1f;
                    vertices.Add(way * half + along * t * half);
                    vertices.Add(way * end + along * t * end);
                    colors.Add(Color.black);
                    colors.Add(Color.black);
                    if (i > 0) triangles.AddRange(new[] { start + i * 2 - 2, start + i * 2 - 1, start + i * 2, start + i * 2, start + i * 2 - 1, start + i * 2 + 1 });
                }
            }
            var mesh = new Mesh { name = "Sea", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            Shape.Store(mesh);
            GameObject sea = Shape.Make(mesh, root, Vector3.up * Relief.Sea, Asset("Water", "Guild/Water"));
            sea.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static Texture2D Map()
        {
            const int size = 256;
            var picture = new Texture2D(size, size, TextureFormat.RGB24, false);
            for (int i = 0; i < size * size; i++)
            {
                float x = ((i % size + 0.5f) / size * 2f - 1f) * Half, z = ((i / size + 0.5f) / size * 2f - 1f) * Half;
                Vector3 p = Relief.At(x, z), normal = Relief.Normal(x, z);
                Color layers = Layers(p, normal), color = Blend(x, z) * 1.15f;
                color = Color.Lerp(color, new Color(0.42f, 0.34f, 0.24f), layers.r);
                color = Color.Lerp(color, new Color(0.5f, 0.5f, 0.52f), layers.g);
                color = Color.Lerp(color, new Color(0.82f, 0.74f, 0.54f), layers.b);
                color = Color.Lerp(color, Color.white, layers.a);
                color *= 0.7f + 0.5f * Mathf.Clamp01(Vector3.Dot(normal, new Vector3(-0.6f, 0.6f, 0.5f)));
                if (p.y < Relief.Sea) color = Color.Lerp(new Color(0.3f, 0.55f, 0.6f), new Color(0.12f, 0.27f, 0.4f), (Relief.Sea - p.y) / 3f);
                picture.SetPixel(i % size, i / size, color);
            }
            string path = Art + "/Map.png";
            File.WriteAllBytes(path, picture.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------- the old fort ----------

        /// <summary>Broken walls around the fort with ways out to the west, east and south. The portal yard is closed.</summary>
        static void Ruins(Transform root)
        {
            var random = new System.Random(21);
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var runs = new List<(Vector3 from, Vector3 to)>
            {
                (new(-Cliff, 0f, Cliff), new(Cliff, 0f, Cliff)), (new(-Cliff, 0f, -Cliff), new(-3.4f, 0f, -Cliff)), (new(3.4f, 0f, -Cliff), new(Cliff, 0f, -Cliff)),
            };
            foreach (float side in new[] { -1f, 1f })
            {
                runs.Add((new(side * Cliff, 0f, -1f), new(side * Cliff, 0f, Cliff)));
                runs.Add((new(side * Cliff, 0f, -Cliff), new(side * Cliff, 0f, -7f)));
            }
            Transform ruins = Point("Ruins", root, Vector3.zero);
            foreach ((Vector3 from, Vector3 to) in runs)
            {
                float length = (to - from).magnitude, yaw = Mathf.Abs(to.x - from.x) > 1f ? 0f : 90f;
                Vector3 way = (to - from) / length, outside = Victims.Flat((from + to) / 2f).normalized;
                bool portalYard = from.z > 20f || to.z > 20f;
                for (float d = 1.2f; d < length; d += 2.35f)
                {
                    Vector3 at = from + way * d;
                    int roll = random.Next(10);
                    if (roll < 7)
                    {
                        string look = roll < 4 ? "Straight" : roll == 4 ? "Window_Thin_Round" : "Straight";
                        GameObject wall = Packs.Put("Village/Wall_UnevenBrick_" + look, ruins, at + Vector3.down * (roll < 3 ? Next(0.1f, 0.9f) : Next(0.8f, 2f)), yaw + (random.Next(2) * 180f), 1.2f);
                        wall.transform.localRotation *= Quaternion.Euler(Next(-3f, 3f), 0f, Next(-2f, 2f));
                        if (roll == 1) Packs.Put("Village/Prop_Vine" + (1 + random.Next(2)), wall.transform, new Vector3(0f, 2.6f, 0.15f));
                    }
                    if (roll >= 5)
                    {
                        GameObject rock = Packs.Put("Nature/Rock_Medium_" + (1 + random.Next(3)), ruins, at + outside * Next(0.2f, 0.9f) + Vector3.down * 0.4f, Next(0f, 360f), Next(1f, 1.5f));
                        rock.transform.localScale = Vector3.Scale(rock.transform.localScale, new Vector3(1f, Next(1.1f, 1.8f), 1f));
                    }
                }
                foreach (Vector3 end in new[] { from, to })
                    if (Mathf.Abs(end.x) < 5f || Mathf.Abs(end.z) < 8f) Packs.Put("Village/Prop_Chimney", ruins, end + way * (end == from ? -0.2f : 0.2f), 0f, 1.35f);
                var solid = Point("Ruin", ruins, Vector3.zero);
                Vector3 size = Victims.Flat(to - from);
                Collider(solid.gameObject, (from + to) / 2f + Vector3.up * 2.5f, new Vector3(Mathf.Abs(size.x) + 1.4f, 5f, Mathf.Abs(size.z) + 1.4f));
            }
            // Left by those who lived here.
            foreach ((string model, Vector3 at, float yaw) in new[]
            {
                ("Village/Prop_Wagon", new Vector3(-9f, 0f, -20.3f), 100f), ("Props/Crate_Wooden", new Vector3(19.8f, 0f, -11f), 20f), ("Props/Barrel", new Vector3(20.6f, 0f, -12.2f), 0f),
                ("Props/Barrel", new Vector3(-20.4f, 0f, 5f), 0f), ("Village/Prop_Crate", new Vector3(-20f, 0f, 6.5f), 15f), ("Props/Dummy", new Vector3(8.5f, 0f, -20.6f), 10f),
            }) Piece(model, ruins, at, yaw);
            foreach (Vector3 spot in new[] { new Vector3(-4.6f, 0f, -21.2f), new Vector3(4.6f, 0f, -21.2f), new Vector3(21.2f, 0f, -0.2f), new Vector3(21.2f, 0f, -7.8f), new Vector3(-21.2f, 0f, -0.2f), new Vector3(-21.2f, 0f, -7.8f) })
                StructureModels.Look(Structure.Torch, ruins).transform.localPosition = spot;
            Looks(ruins, TreeLayer);
        }

        // ---------- wild packs ----------

        static WildZone[] Zones(Transform root)
        {
            var random = new System.Random(404);
            var made = new List<WildZone>();
            var turns = new Dictionary<Biome, int>();
            for (int attempt = 0; attempt < 6000 && made.Count < 34; attempt++)
            {
                Vector3 p = Relief.At(((float)random.NextDouble() * 2f - 1f) * 130f, ((float)random.NextDouble() * 2f - 1f) * 130f);
                Biome biome = Relief.BiomeAt(p.x, p.z);
                if (p.y < Relief.Sea + (biome == Biome.Swamp ? 0.1f : 1.2f) || p.y > 20f || Relief.Normal(p.x, p.z).y < 0.86f || Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < 40f) continue;
                if (Relief.Clearings.Any(c => Victims.Flat(c - p).magnitude < 24f) || made.Any(z => Victims.Flat(z.transform.position - p).magnitude < 25f)) continue;
                turns.TryGetValue(biome, out int turn);
                turns[biome] = turn + 1;
                (int danger, EnemyKind[] kinds) = Wild[biome][turn % Wild[biome].Length];
                WildZone zone = Point($"{biome} Pack {made.Count + 1}", root, p).gameObject.AddComponent<WildZone>();
                zone.kinds = kinds;
                zone.danger = danger;
                made.Add(zone);
            }
            return made.ToArray();
        }

        // ---------- things to gather ----------

        static readonly Dictionary<Biome, (float density, (NodeKind kind, int weight)[] mix)> Growth = new()
        {
            [Biome.Meadow] = (0.42f, new[] { (NodeKind.Birch, 30), (NodeKind.Pine, 6), (NodeKind.Boulder, 9), (NodeKind.Bush, 8), (NodeKind.Herb, 6), (NodeKind.Flax, 13), (NodeKind.Branch, 16), (NodeKind.Pebble, 12) }),
            [Biome.Grove] = (0.72f, new[] { (NodeKind.Birch, 58), (NodeKind.Bush, 7), (NodeKind.Mushroom, 6), (NodeKind.Branch, 12), (NodeKind.Pebble, 5), (NodeKind.Flax, 6), (NodeKind.Boulder, 6) }),
            [Biome.Forest] = (0.95f, new[] { (NodeKind.Pine, 66), (NodeKind.Birch, 8), (NodeKind.Mushroom, 8), (NodeKind.Herb, 4), (NodeKind.Branch, 8), (NodeKind.Boulder, 4), (NodeKind.Copper, 5) }),
            [Biome.Swamp] = (0.6f, new[] { (NodeKind.DeadTree, 42), (NodeKind.Mushroom, 18), (NodeKind.Herb, 16), (NodeKind.Boulder, 8), (NodeKind.Ore, 8), (NodeKind.Crystal, 4), (NodeKind.Flax, 6) }),
            [Biome.Peaks] = (0.55f, new[] { (NodeKind.Boulder, 22), (NodeKind.Copper, 16), (NodeKind.Ore, 17), (NodeKind.Coal, 14), (NodeKind.Crystal, 6), (NodeKind.Pine, 24), (NodeKind.Pebble, 4) }),
            [Biome.Waste] = (0.5f, new[] { (NodeKind.DeadTree, 34), (NodeKind.Boulder, 18), (NodeKind.Ore, 15), (NodeKind.Coal, 17), (NodeKind.Crystal, 10), (NodeKind.Mushroom, 6) }),
        };

        static HarvestNode[] PlantNodes(Transform root)
        {
            var random = new System.Random(77);
            Transform holder = Point("Nodes", root, Vector3.zero);
            var made = new List<HarvestNode>();
            var near = new Dictionary<Vector2Int, List<Vector3>>();
            for (int attempt = 0; attempt < 13000 && made.Count < 1150; attempt++)
            {
                Vector3 p = Relief.At(((float)random.NextDouble() * 2f - 1f) * 140f, ((float)random.NextDouble() * 2f - 1f) * 140f);
                Biome biome = Relief.BiomeAt(p.x, p.z);
                (float density, (NodeKind, int)[] mix) = Growth[biome];
                // Trees stand in groups with glades between them.
                float grove = Mathf.PerlinNoise(p.x * 0.035f + 33f, p.z * 0.035f + 33f);
                if (random.NextDouble() > density * Mathf.Lerp(0.35f, 1.45f, grove)) continue;
                if (p.y < Relief.Sea + (biome == Biome.Swamp ? 0.1f : 1.1f) || p.y > 24f || Relief.Normal(p.x, p.z).y < 0.8f) continue;
                if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < Places.Settlement + 3f || Relief.ToRoad(p.x, p.z) < 2.8f || Relief.Clearings.Any(c => Victims.Flat(c - p).magnitude < 14f)) continue;
                var cell = new Vector2Int(Mathf.FloorToInt(p.x / 4f), Mathf.FloorToInt(p.z / 4f));
                bool taken = false;
                for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++)
                        if (near.TryGetValue(cell + new Vector2Int(x, z), out List<Vector3> others)) taken |= others.Any(o => Victims.Flat(o - p).sqrMagnitude < 2.9f * 2.9f);
                if (taken) continue;
                if (!near.TryGetValue(cell, out List<Vector3> list)) near[cell] = list = new List<Vector3>();
                list.Add(p);
                made.Add(Node(holder, made.Count, Pick(mix, random), biome, p, random));
            }
            Debug.Log("Nodes: " + string.Join(", ", made.GroupBy(n => n.kind).Select(g => $"{g.Key} {g.Count()}")));
            return made.ToArray();
        }

        static NodeKind Pick((NodeKind kind, int weight)[] table, System.Random random)
        {
            int roll = random.Next(table.Sum(row => row.weight));
            foreach (var row in table)
            {
                roll -= row.weight;
                if (roll < 0) return row.kind;
            }
            return table[0].kind;
        }

        static HarvestNode Node(Transform holder, int index, NodeKind kind, Biome biome, Vector3 place, System.Random random)
        {
            NodeInfo info = Nodes.Info(kind);
            Transform root = Point($"{kind} {index}", holder, place);
            Quaternion turn = Quaternion.Euler(0f, random.Next(360), 0f);
            root.localRotation = info.Tree ? turn : Quaternion.FromToRotation(Vector3.up, Relief.Normal(place.x, place.z)) * turn;
            root.localScale = Vector3.one * (0.8f + 0.5f * (float)random.NextDouble());
            GameObject whole = NatureModels.Look(kind, index, biome, root);
            SetLayer(whole, info.Tree ? TreeLayer : SmallLayer);
            var node = root.gameObject.AddComponent<HarvestNode>();
            node.index = index;
            node.kind = kind;
            node.whole = whole;
            if (info.Tree)
            {
                node.stump = NatureModels.Stump(kind, root);
                node.stump.layer = SmallLayer;
                node.stump.SetActive(false);
                var trunk = root.gameObject.AddComponent<CapsuleCollider>();
                trunk.center = Vector3.up * 2f;
                trunk.radius = 0.34f;
                trunk.height = 4.4f;
                node.body = trunk;
            }
            else if (info.Rock) node.body = Collider(root.gameObject, new Vector3(0.05f, 0.5f, 0.1f), new Vector3(1.6f, 1.3f, 1.5f));
            else
            {
                // Plants are taken by hand and do not stop anyone.
                root.gameObject.layer = ItemLayer;
                var ball = root.gameObject.AddComponent<SphereCollider>();
                ball.center = Vector3.up * 0.25f;
                ball.radius = 0.5f;
                node.body = ball;
                root.gameObject.AddComponent<XRSimpleInteractable>().colliders.Add(ball);
                root.gameObject.AddComponent<HoverHighlight>();
            }
            return node;
        }

        /// <summary>Things that only look good: cliffs of the mountain, twisted giants, rocks in the sea, bushes.</summary>
        static void Scenery(Transform root)
        {
            var random = new System.Random(909);
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            Transform holder = Point("Scenery", root, Vector3.zero);
            int cliffs = 0, giants = 0, reefs = 0, bushes = 0;
            for (int attempt = 0; attempt < 9000; attempt++)
            {
                Vector3 p = Relief.At(Next(-152f, 152f), Next(-152f, 152f)), normal = Relief.Normal(p.x, p.z);
                Biome biome = Relief.BiomeAt(p.x, p.z);
                if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < 32f || Relief.ToRoad(p.x, p.z) < 5.5f || Relief.Clearings.Any(c => Victims.Flat(c - p).magnitude < 17f)) continue;
                if (cliffs < 120 && biome == Biome.Peaks && normal.y < 0.82f && p.y > 2f)
                {
                    cliffs++;
                    float size = Next(1.3f, 2.6f);
                    GameObject made = Stone(p + Vector3.down * size * 1.15f - Victims.Flat(normal) * size, size, p.y > 14f ? Packs.Variant("Rocks", "Rocks Snow", null, new Color(1.25f, 1.3f, 1.4f)) : null);
                    made.transform.localScale = Vector3.Scale(made.transform.localScale, new Vector3(1f, Next(1f, 1.7f), 1f));
                }
                else if (reefs < 46 && p.y < Relief.Wade - 0.4f && p.y > -7.6f && attempt % 4 == 0)
                {
                    reefs++;
                    Stone(new Vector3(p.x, Next(-4.2f, -2.8f), p.z), Next(1.2f, 3.4f), null);
                }
                else if (giants < 26 && biome is Biome.Swamp or Biome.Forest && p.y > Relief.Sea && normal.y > 0.9f && attempt % 7 == 0)
                {
                    giants++;
                    GameObject tree = Packs.Put("Nature/TwistedTree_" + (1 + random.Next(5)), holder, p, Next(0f, 360f), Next(0.55f, 0.85f));
                    foreach (Renderer part in tree.GetComponentsInChildren<Renderer>())
                        part.sharedMaterials = part.sharedMaterials.Select(m => m.name == "Leaves_TwistedTree" ? Packs.Variant("Leaves_TwistedTree", "Leaves " + biome, "Nature/Leaves_TwistedTree", biome == Biome.Swamp ? new Color(0.5f, 0.52f, 0.28f) : new Color(0.28f, 0.46f, 0.26f)) : m).ToArray();
                    var trunk = tree.AddComponent<CapsuleCollider>();
                    trunk.center = Vector3.up * 2f;
                    trunk.radius = 0.9f;
                    trunk.height = 5f;
                    SetLayer(tree, TreeLayer);
                    tree.layer = 0;
                }
                else if (bushes < 170 && biome is Biome.Meadow or Biome.Grove or Biome.Forest && p.y > -1f && normal.y > 0.88f && attempt % 5 == 0)
                {
                    bushes++;
                    GameObject bush = Packs.Put("Nature/Bush_Common", holder, p + Vector3.up * 0.1f, Next(0f, 360f), Next(0.55f, 1.1f));
                    Color tint = biome == Biome.Grove ? new Color(1.9f, 0.85f, 0.7f) : biome == Biome.Forest ? new Color(0.45f, 0.62f, 0.36f) : new Color(0.75f, 0.85f, 0.5f);
                    foreach (Renderer part in bush.GetComponentsInChildren<Renderer>()) part.sharedMaterial = Packs.Variant("Leaves_NormalTree", "Leaves Bush " + biome, null, tint);
                    SetLayer(bush, SmallLayer);
                }
            }

            GameObject Stone(Vector3 place, float size, Material look)
            {
                GameObject made = Piece("Nature/Rock_Medium_" + (1 + random.Next(3)), holder, place, Next(0f, 360f), size, true, new Vector3(Next(-14f, 14f), 0f, Next(-14f, 14f)));
                made.GetComponent<BoxCollider>().size *= 0.8f;
                if (look != null) foreach (Renderer part in made.GetComponentsInChildren<Renderer>()) part.sharedMaterial = look;
                SetLayer(made, TreeLayer);
                made.layer = 0;
                return made;
            }
        }

        static void Plants(Transform root)
        {
            var meadow = root.gameObject.AddComponent<Meadow>();
            meadow.plants = new[]
            {
                Clump("Grass_Common_Short", 4, 0.48f, 0.5f), Clump("Grass_Common_Tall", 3, 0.46f, 0.45f), Clump("Grass_Wispy_Tall", 2, 0.42f, 0.4f), Clump("Fern_1", 1, 0.15f, 0f), Clump("Flower_3_Group", 1, 0.34f, 0f),
                Clump("Flower_4_Single", 2, 0.27f, 0.4f), Clump("Clover_1", 3, 0.28f, 0.3f), Clump("Plant_7", 2, 0.5f, 0.35f), Clump("Plant_1", 1, 0.5f, 0f),
            };
        }

        /// <summary>Several copies of a plant in one mesh. Normals look up: grass is lit like the ground under it.</summary>
        static Meadow.Plant Clump(string model, int copies, float scale, float spread)
        {
            GameObject made = Packs.Put("Nature/" + model, null);
            MeshFilter filter = made.GetComponentInChildren<MeshFilter>();
            Mesh source = filter.sharedMesh;
            Material[] materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
            Matrix4x4 stand = filter.transform.localToWorldMatrix;
            Object.DestroyImmediate(made);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var faces = new List<int>[source.subMeshCount];
            for (int s = 0; s < faces.Length; s++) faces[s] = new List<int>();
            for (int i = 0; i < copies; i++)
            {
                Matrix4x4 put = Matrix4x4.TRS(copies == 1 ? Vector3.zero : Quaternion.Euler(0f, i * 360f / copies, 0f) * Vector3.forward * spread, Quaternion.Euler(0f, i * 97f, 0f), Vector3.one * (scale * (1f - 0.12f * (i % 3)))) * stand;
                int start = vertices.Count;
                foreach (Vector3 v in source.vertices) vertices.Add(put.MultiplyPoint3x4(v));
                foreach (Vector3 n in source.normals) normals.Add(Vector3.Lerp(put.MultiplyVector(n).normalized, Vector3.up, 0.75f).normalized);
                uv.AddRange(source.uv);
                for (int s = 0; s < faces.Length; s++) faces[s].AddRange(source.GetTriangles(s).Select(t => t + start));
            }
            var mesh = new Mesh { name = "Meadow " + model, subMeshCount = faces.Length };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            for (int s = 0; s < faces.Length; s++) mesh.SetTriangles(faces[s], s);
            mesh.RecalculateBounds();
            Shape.Store(mesh);
            return new Meadow.Plant { mesh = mesh, materials = materials };
        }

        // ---------- camps ----------

        static readonly Color Rock = new Color(0.5f, 0.5f, 0.47f);

        static Camp BuildCamp(Transform land, int index)
        {
            (string title, EnemyKind[] guards, bool treasure, int danger) = CampPlan[index];
            Transform root = Point(title, land, Relief.Clearings[index]);
            root.localRotation = Quaternion.LookRotation(-Victims.Flat(Relief.Clearings[index])); // the entrance looks at the fort
            if (index != 4 && index != 5)
            {
                StructureModels.Look(Structure.Campfire, root).transform.localPosition = new Vector3(0f, 0f, 1.5f);
                SettlementBuilder.Lamp(root, new Vector3(0f, 1.4f, 1.5f), new Color(1f, 0.6f, 0.3f), 10f, 9f);
            }
            var random = new System.Random(index * 31 + 7);
            switch (index)
            {
                case 0: Farm(root); break;
                case 1: Goblins(root); break;
                case 2: Graves(root, random); break;
                case 3: Lair(root, random); break;
                case 4: Temple(root, random); break;
                case 5: Stones(root); break;
                case 6: Ship(root); break;
            }
            Looks(root, TreeLayer);

            Transform prize = Point(treasure ? "Treasure" : "Cage", root, new Vector3(0f, index == 4 ? 0.5f : index == 5 ? 0.45f : 0f, -3.4f));
            GameObject captive = null;
            Transform door;
            if (treasure)
            {
                new Shape().Box(new Vector3(0f, 0.3f, 0f), new Vector3(1.3f, 0.6f, 0.8f), ItemModels.Wood).Box(new Vector3(0f, 0.3f, 0f), new Vector3(0.14f, 0.64f, 0.84f), ItemModels.Gold)
                    .Ball(new Vector3(0f, 0.6f, 0f), new Vector3(1.1f, 0.3f, 0.65f), Shape.Shine(ItemModels.Gold), 0.2f, 4, 8).Make("Chest", prize);
                door = Point("Lid", prize, new Vector3(0f, 0.6f, -0.4f));
                new Shape().Block(new Vector3(0f, 0.14f, 0.4f), new Vector3(1.34f, 0.28f, 0.84f), new Vector3(1.2f, 0f, 0.5f), ItemModels.DarkWood).Box(new Vector3(0f, 0.15f, 0.4f), new Vector3(0.15f, 0.3f, 0.86f), ItemModels.Gold).Make("Lid Model", door);
            }
            else
            {
                var cage = new Shape().Box(new Vector3(0f, 0.06f, 0f), new Vector3(1.7f, 0.12f, 1.7f), ItemModels.DarkWood).Box(new Vector3(0f, 2.25f, 0f), new Vector3(1.7f, 0.12f, 1.7f), ItemModels.DarkWood);
                for (int i = 0; i < 6; i++)
                {
                    float at = -0.78f + i * 0.312f;
                    foreach (Vector3 bar in new[] { new Vector3(at, 0f, -0.78f), new Vector3(-0.78f, 0f, at), new Vector3(0.78f, 0f, at) }) cage.Tube(bar + Vector3.up * 0.1f, bar + Vector3.up * 2.2f, 0.035f, 0.035f, ItemModels.Iron, 6);
                }
                cage.Make("Cage Model", prize);
                door = Point("Door", prize, new Vector3(-0.78f, 0f, 0.8f));
                var bars = new Shape();
                for (int i = 0; i < 6; i++) bars.Tube(new Vector3(i * 0.312f, 0.12f, 0f), new Vector3(i * 0.312f, 2.18f, 0f), 0.035f, 0.035f, ItemModels.Iron, 6);
                bars.Box(new Vector3(0.78f, 1.1f, 0f), new Vector3(1.56f, 0.08f, 0.06f), ItemModels.Iron).Box(new Vector3(1.4f, 1.1f, 0.05f), new Vector3(0.16f, 0.22f, 0.1f), ItemModels.Gold).Make("Door Model", door);
                captive = RigModels.Villager(index % RigModels.VillagerLooks, prize).gameObject;
            }
            BoxCollider area = Collider(prize.gameObject, new Vector3(0f, treasure ? 0.45f : 1.1f, 0f), treasure ? new Vector3(1.3f, 0.9f, 0.9f) : new Vector3(1.7f, 2.2f, 1.7f));
            prize.gameObject.AddComponent<XRSimpleInteractable>().colliders.Add(area);

            var camp = prize.gameObject.AddComponent<Camp>();
            camp.index = index;
            camp.title = title;
            camp.guards = guards;
            camp.treasure = treasure;
            camp.danger = danger;
            camp.captive = captive;
            camp.door = door;
            camp.label = Text("Label", prize, new Vector3(0f, treasure ? 1.6f : 2.8f, 0f), 0.025f, true);
            camp.spots = new Transform[4];
            for (int i = 0; i < 4; i++) camp.spots[i] = Point($"Guard Spot {i + 1}", root, new[] { new Vector3(0f, 0f, 3.6f), new Vector3(2.4f, 0f, 1f), new Vector3(-2.4f, 0f, 1f), new Vector3(1.4f, 0f, 4.4f) }[i]);
            return camp;
        }

        static void Farm(Transform root)
        {
            House(root, "House", new Vector3(8.6f, 0f, -6f), -65f, 2, 3, 1, 5, 0f, "UnevenBrick");
            House(root, "Burnt House", new Vector3(-9f, 0f, -4.5f), 70f, 2, 2, 1, 9, 0.75f);
            House(root, "Burnt Barn", new Vector3(-1.5f, 0f, -11.5f), 8f, 3, 2, 1, 14, 0.6f, "UnevenBrick");
            Piece("Village/Prop_Wagon", root, new Vector3(5.5f, 0f, 4.5f), 140f);
            Piece("Props/Barrel_Apples", root, new Vector3(4.2f, 0f, -1.6f));
            Piece("Props/FarmCrate_Carrot", root, new Vector3(5f, 0f, -0.9f), 30f);
            Piece("Props/Crate_Wooden", root, new Vector3(-5f, 0f, 0.5f), 20f);
            Piece("Props/Bag", root, new Vector3(-5.8f, 0f, 1.5f), 70f);
            for (int i = 0; i < 7; i++)
            {
                float a = 35f + i * 11f;
                foreach (float side in new[] { -1f, 1f }) if (i != 3) Piece("Village/Prop_WoodenFence_Extension1", root, Quaternion.Euler(0f, side * a, 0f) * Vector3.forward * 11f, side * a);
            }
        }

        static void Goblins(Transform root)
        {
            Material bark = Packs.Material("Bark_NormalTree"), cut = Packs.Plain("Cut Wood", new Color(0.72f, 0.55f, 0.36f));
            var random = new System.Random(3);
            for (int i = -26; i <= 26; i++)
            {
                float a = 180f + i * 5.4f;
                Vector3 at = Quaternion.Euler(0f, a, 0f) * Vector3.forward * 10.5f;
                float tall = 2.4f + (float)random.NextDouble() * 0.9f;
                GameObject log = TreeModels.Log("Stake", root.TransformPoint(at + Vector3.down * 0.4f), root.TransformPoint(at + Vector3.up * tall + at.normalized * 0.3f), 0.24f, 0.05f, bark, cut);
                log.transform.SetParent(root, true);
            }
            for (int i = -4; i <= 4; i++)
            {
                Transform part = Point("Fence Part", root, Quaternion.Euler(0f, 180f + i * 31f, 0f) * Vector3.forward * 10.5f);
                part.localRotation = Quaternion.Euler(0f, 180f + i * 31f, 0f);
                Collider(part.gameObject, Vector3.up, new Vector3(5.8f, 3f, 0.6f));
            }
            foreach ((float x, float z, float yaw) in new[] { (-5.5f, -2.5f, 60f), (5.5f, -2.5f, -60f), (-4.5f, 4.5f, 120f), (3.6f, -6.6f, -20f) })
            {
                GameObject tent = StructureModels.Look(Structure.Tent, root);
                tent.transform.localPosition = new Vector3(x, 0f, z);
                tent.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                Collider(tent, new Vector3(0f, 0.8f, 0f), new Vector3(1.8f, 1.6f, 2.2f));
            }
            Piece("Props/Barrel", root, new Vector3(-3.6f, 0f, -5.6f));
            Piece("Props/Barrel_Holder", root, new Vector3(-6.4f, 0f, 0.8f), 80f);
            Piece("Props/Cauldron", root, new Vector3(2.6f, 0f, 3.2f), 0f, 1.1f);
            Piece("Props/Vase_Rubble_Medium", root, new Vector3(5f, 0f, 2f), 0f, 1f, false);
            foreach (float side in new[] { -1f, 1f }) Skull(root, new Vector3(side * 3f, 0f, 9.6f), 2.4f);
        }

        /// <summary>A pole with a skull.</summary>
        static void Skull(Transform root, Vector3 place, float tall)
        {
            var s = new Shape().Tube(Vector3.zero, Vector3.up * tall, 0.06f, 0.04f, ItemModels.DarkWood, 7).Ball(Vector3.up * (tall + 0.12f), new Vector3(0.28f, 0.3f, 0.32f), ItemModels.Bone, 0.02f, 7, 10).Box(new Vector3(0f, tall - 0.04f, 0.08f), new Vector3(0.16f, 0.1f, 0.14f), ItemModels.Bone);
            foreach (float x in new[] { -0.065f, 0.065f }) s.Ball(new Vector3(x, tall + 0.11f, 0.14f), new Vector3(0.08f, 0.09f, 0.06f), new Color(0.05f, 0.04f, 0.04f), 0f, 4, 6);
            s.Make("Skull", root, place);
        }

        static void Graves(Transform root, System.Random random)
        {
            var s = new Shape { Grain = 0.08f }.Seed(5);
            for (int i = 0; i < 26; i++)
            {
                float x = (i % 7 - 3) * 2.6f, z = -5.8f - i / 7 * 2.4f + (float)random.NextDouble() * 0.4f;
                if (Mathf.Abs(x) < 4f && z > -9f) x += x >= 0f ? 5f : -5f;
                float lean = (float)random.NextDouble() * 16f - 8f, tall = 0.8f + (float)random.NextDouble() * 0.5f;
                s.At(new Vector3(x, 0f, z), lean, (float)random.NextDouble() * 20f - 10f, lean * 0.6f);
                if (i % 3 == 0) s.Box(new Vector3(0f, tall * 0.6f, 0f), new Vector3(0.16f, tall * 1.4f, 0.14f), Rock).Box(new Vector3(0f, tall * 0.85f, 0f), new Vector3(0.65f, 0.16f, 0.14f), Rock);
                else s.Box(new Vector3(0f, tall * 0.4f, 0f), new Vector3(0.62f, tall, 0.16f), Rock * 0.95f).Tube(new Vector3(0f, tall * 0.88f, -0.08f), new Vector3(0f, tall * 0.88f, 0.08f), 0.31f, 0.31f, Rock * 0.95f, 14);
                s.Block(new Vector3(0f, 0.03f, 0.75f), new Vector3(0.75f, 0.22f, 1.4f), new Vector3(0.5f, 0f, 1.1f), new Color(0.24f, 0.2f, 0.17f));
            }
            s.At(Vector3.zero);
            s.Make("Graves", root);
            for (int i = -6; i <= 6; i++)
            {
                if (i is 3 or -5) continue;
                float a = 180f + i * 11f;
                Piece("Village/Prop_MetalFence_Simple", root, Quaternion.Euler(0f, a, 0f) * Vector3.forward * 13.4f + Vector3.down * 0.6f, a, 1.1f);
            }
            House(root, "Crypt", new Vector3(8.8f, 0f, 0.5f), -90f, 2, 2, 1, 3, 0f, "UnevenBrick", 0.85f);
            GameObject tree = Packs.Put("Nature/DeadTree_5", root, new Vector3(-8.5f, 0f, -1f), 0f, 0.6f);
            Collider(tree, Vector3.up * 2f, new Vector3(1f, 4f, 1f));
            foreach (Vector3 at in new[] { new Vector3(3.4f, 0f, -4.8f), new Vector3(-3.4f, 0f, -4.8f) }) Piece("Props/CandleStick_Stand", root, at, 0f, 1f, false);
        }

        static void Lair(Transform root, System.Random random)
        {
            for (int i = -6; i <= 6; i++)
            {
                float a = 180f + i * 17f, size = 1.5f + (float)random.NextDouble() * 0.9f;
                GameObject rock = Piece("Nature/Rock_Medium_" + (1 + Mathf.Abs(i) % 3), root, Quaternion.Euler(0f, a, 0f) * Vector3.forward * 11f + Vector3.down * 0.5f, i * 57f, size);
                rock.transform.localScale = Vector3.Scale(rock.transform.localScale, new Vector3(1f, 1.5f, 1f));
            }
            var bones = new Shape { Grain = 0.05f }.Seed(2);
            for (int i = 0; i < 18; i++)
            {
                Vector3 at = Quaternion.Euler(0f, i * 83f, 0f) * Vector3.forward * (2.8f + i % 5 * 0.9f), way = Quaternion.Euler(0f, i * 49f, 0f) * new Vector3(0.28f, 0.05f, 0f);
                bones.Tube(at - way + Vector3.up * 0.04f, at + way + Vector3.up * 0.04f, 0.03f, 0.03f, ItemModels.Bone, 6).Ball(at - way + Vector3.up * 0.05f, Vector3.one * 0.1f, ItemModels.Bone, 0f, 4, 6).Ball(at + way + Vector3.up * 0.05f, Vector3.one * 0.1f, ItemModels.Bone, 0f, 4, 6);
            }
            // Ribs of something huge.
            for (int i = 0; i < 5; i++)
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 foot = new Vector3(-6f + i * 0.9f, 0f, 3f + side * 1.1f), knee = foot + new Vector3(0f, 1.3f, side * 0.35f), top = foot + new Vector3(0.1f, 2.1f, -side * 0.6f);
                    bones.Tube(foot, knee, 0.1f, 0.09f, ItemModels.Bone, 7).Tube(knee, top, 0.09f, 0.02f, ItemModels.Bone, 7);
                }
            bones.Make("Bones", root);
            Skull(root, new Vector3(3.5f, 0f, 8f), 2.6f);
            Skull(root, new Vector3(-3.5f, 0f, 8f), 2.2f);
        }

        static void Temple(Transform root, System.Random random)
        {
            var s = new Shape { Grain = 0.06f }.Seed(8);
            s.Box(new Vector3(0f, 0.1f, -2.5f), new Vector3(11f, 0.5f, 10f), Rock).Box(new Vector3(0f, 0.32f, -3.4f), new Vector3(4f, 0.4f, 3f), Rock * 1.1f);
            for (int i = 0; i < 10; i++)
            {
                float x = i % 2 == 0 ? -4.6f : 4.6f, z = 1.8f - i / 2 * 2.1f, tall = random.Next(3) == 0 ? 4.4f : 1.2f + (float)random.NextDouble() * 2.2f;
                s.Box(new Vector3(x, 0.5f, z), new Vector3(1.1f, 0.4f, 1.1f), Rock).Tube(new Vector3(x, 0.6f, z), new Vector3(x, tall, z), 0.4f, 0.36f, Rock * 1.08f, 14);
                if (tall > 4f) s.Box(new Vector3(x, tall + 0.15f, z), new Vector3(1.1f, 0.35f, 1.1f), Rock);
            }
            s.Tube(new Vector3(2f, 0.55f, 2.4f), new Vector3(4.5f, 0.45f, 4.6f), 0.4f, 0.37f, Rock, 14);
            GameObject stone = s.Make("Temple", root);
            Collider(stone, new Vector3(0f, 0.1f, -2.5f), new Vector3(11f, 0.5f, 10f));
            foreach (float x in new[] { -4.6f, 4.6f }) for (int i = 0; i < 5; i++) Collider(stone, new Vector3(x, 1.5f, 1.8f - i * 2.1f), new Vector3(0.9f, 3f, 0.9f));
            for (int i = -1; i <= 1; i++)
            {
                GameObject wall = Piece(i == 0 ? "Village/Wall_UnevenBrick_Window_Wide_Round" : "Village/Wall_UnevenBrick_Straight", root, new Vector3(i * 2.4f, 0.3f, -7.2f), 0f, 1.2f);
                Packs.Put("Village/Prop_Vine" + (i == 0 ? 5 : 1), wall.transform, new Vector3(0f, 2.9f, 0.2f));
            }
            Color glow = Shape.Shine(new Color(0.3f, 1f, 0.7f));
            var lights = new Shape();
            foreach (float x in new[] { -2.6f, 2.6f }) for (int i = 0; i < 3; i++) lights.Tube(new Vector3(x + i * 0.14f - 0.14f, 0.35f, -5.6f), new Vector3(x + i * 0.2f - 0.2f, 0.75f + i % 2 * 0.2f, -5.6f), 0.07f, 0f, glow, 6);
            lights.Make("Lights", root);
            SettlementBuilder.Lamp(root, new Vector3(0f, 2f, -5f), new Color(0.35f, 1f, 0.7f), 11f, 7f);
        }

        static void Stones(Transform root)
        {
            var s = new Shape { Grain = 0.05f }.Seed(6);
            Color rune = Shape.Shine(new Color(0.45f, 0.85f, 1f));
            for (int i = 0; i < 9; i++)
            {
                if (i == 0) continue; // the entrance
                float a = i * 40f, tall = 3.4f + i * 7 % 4 * 0.45f;
                Vector3 at = Quaternion.Euler(0f, a, 0f) * Vector3.forward * 8f;
                GameObject stone = Packs.Put("Nature/Rock_Medium_" + (1 + i % 3), root, at + Vector3.down * 0.5f, a);
                stone.transform.localScale = new Vector3(0.5f, tall * 0.55f, 0.3f);
                float face = -0.28f; // the runes cut through the uneven side of the stone
                s.At(at, 0f, a, 0f).Box(new Vector3(0f, tall * 0.5f, face), new Vector3(0.07f, 0.8f, 0.5f), rune).Box(new Vector3(0.12f, tall * 0.55f, face), new Vector3(0.3f, 0.06f, 0.5f), rune, 0f, 0f, i * 40f).Box(new Vector3(-0.1f, tall * 0.43f, face), new Vector3(0.26f, 0.06f, 0.5f), rune, 0f, 0f, -i * 25f);
                Transform solid = Point("Monolith", root, at);
                solid.localRotation = Quaternion.Euler(0f, a, 0f);
                Collider(solid.gameObject, Vector3.up * 1.6f, new Vector3(1.4f, 3.2f, 0.8f));
            }
            s.At(Vector3.zero).Tube(new Vector3(0f, -0.2f, -3.4f), new Vector3(0f, 0.45f, -3.4f), 1.7f, 1.5f, Rock, 12);
            GameObject altar = s.Make("Stones", root);
            Collider(altar, new Vector3(0f, 0.1f, -3.4f), new Vector3(2.5f, 0.7f, 2.5f));
            SettlementBuilder.Lamp(root, new Vector3(0f, 2.5f, 0f), new Color(0.45f, 0.8f, 1f), 12f, 8f);
        }

        static void Ship(Transform root)
        {
            // A hull lying on its side: keel, ribs and what is left of the planks.
            Transform hull = Point("Hull", root, new Vector3(-7f, 0.2f, -3f));
            hull.localRotation = Quaternion.Euler(0f, 62f, 24f);
            var s = new Shape { Grain = 0.12f }.Seed(4);
            Color old = new Color(0.34f, 0.25f, 0.17f), dark = new Color(0.22f, 0.16f, 0.11f);
            Vector3 Rib(float t, float side, float up) // t along the ship -1..1, up 0..1
            {
                float wide = 2.6f * Mathf.Sqrt(Mathf.Max(0.02f, 1f - t * t * t * t)) * Mathf.Sin(Mathf.Clamp01(up + 0.12f) * 1.6f);
                return new Vector3(side * wide, up * 2.9f + t * t * 0.9f, t * 7f);
            }
            for (int i = -7; i < 7; i++) s.Box((Rib(i / 7f, 0f, 0f) + Rib((i + 1) / 7f, 0f, 0f)) / 2f, new Vector3(0.3f, 0.35f, 1.08f), dark, -Mathf.Atan2(Rib((i + 1) / 7f, 0f, 0f).y - Rib(i / 7f, 0f, 0f).y, 1f) * Mathf.Rad2Deg);
            for (int i = -6; i <= 6; i++)
                foreach (float side in new[] { -1f, 1f })
                    for (int k = 0; k < (side > 0f && i % 3 == 0 ? 2 : 4); k++) s.Tube(Rib(i / 7f, side, k / 4f), Rib(i / 7f, side, (k + 1) / 4f), 0.1f, 0.09f, dark, 6);
            for (int row = 0; row < 8; row++)
                for (int i = -7; i < 7; i++)
                    foreach (float side in new[] { -1f, 1f })
                    {
                        if ((i * 7 + row * 5 + (side > 0f ? 3 : 0) + 70) % (side > 0f ? 3 : 7) == 0) continue;
                        Vector3 a = Rib(i / 7f, side, row / 8f), b = Rib((i + 1) / 7f, side, row / 8f), c = Rib(i / 7f, side, (row + 1) / 8f);
                        s.Block((a + b + c - a) / 2f + (c - a) / 2f * 0f, new Vector3(0.06f, (c - a).magnitude * 0.94f, 1.04f), new Vector3(0.06f, 0f, 1.04f), old * (0.85f + (row + i + 20) % 4 * 0.08f), 0f, Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg, -Mathf.Atan2(c.x - a.x, c.y - a.y) * Mathf.Rad2Deg);
                    }
            s.Tube(new Vector3(0f, 0.2f, 1f), new Vector3(1.2f, 7f, 1.6f), 0.2f, 0.13f, dark, 9).Tube(new Vector3(-1f, 5.2f, 2.6f), new Vector3(3f, 5.4f, 0.2f), 0.1f, 0.07f, dark, 8);
            s.Make("Ship", hull);
            Collider(hull.gameObject, new Vector3(0f, 1.5f, 0f), new Vector3(4.4f, 3f, 13f));
            Piece("Props/Banner_1_Cloth", root, new Vector3(-4.2f, 5.4f, -2.2f), 30f, 1.5f, false, new Vector3(0f, 0f, 12f));
            Piece("Props/Barrel", root, new Vector3(3.4f, 0.1f, -4.6f), 0f, 1f, true, new Vector3(88f, 0f, 30f));
            Piece("Props/Barrel", root, new Vector3(4.4f, 0f, -3.4f));
            Piece("Props/Crate_Wooden", root, new Vector3(3f, 0f, 2.8f), 25f, 1f, true, new Vector3(0f, 0f, 12f));
            Piece("Village/Prop_Crate", root, new Vector3(5.2f, -0.1f, 1.6f), 60f);
            Piece("Props/Rope_2", root, new Vector3(2.4f, 0.02f, -1.2f), 0f, 1f, false);
            Skull(root, new Vector3(4.6f, 0f, 6f), 2f);
        }
    }
}
