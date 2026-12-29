using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static Guild.Editor.Kit;

namespace Guild.Editor
{
    /// <summary>Builds a dungeon from a text plan. One letter is a square of 3 x 3 metres, the top line is the far end.</summary>
    public static class DungeonBuilder
    {
        const float Cell = 3f, Height = 4.2f;
        const int Chunk = 4; // separate meshes keep the number of lights per mesh low for Quest

        // # rock   S start   E way home   B boss   C chest   m mob (always)   n mob (high ranks)   t spikes   L light   o obstacle
        static readonly string[][] Plans =
        {
            new[] // cave: winding halls
            {
                "#############",
                "####LC.L#####",
                "###..nB.n.###",
                "###.......###",
                "##L.m...m.L##",
                "####..o..####",
                "######t######",
                "###L.....L###",
                "##.n.o.m.n.##",
                "##...........",
                "##.m..n..o.##",
                "####.t.######",
                "###...L######",
                "###.m..n.####",
                "###.o....####",
                "####L.m.L####",
                "######.######",
                "#####LSL#####",
                "######E######",
                "#############",
            },
            new[] // crypt: straight halls with side chapels
            {
                "#############",
                "###L..B..L###",
                "###.......###",
                "###n.o.o.n###",
                "###..m.m..###",
                "#####.t.#####",
                "##L#..o..#L##",
                "##n........n#",
                "##.##.m.##.##",
                "##C##...##n##",
                "#####t.t#####",
                "###L.....L###",
                "###.o.m.o.###",
                "###n.....n###",
                "###.o.m.o.###",
                "#####.n.#####",
                "######.######",
                "#####LSL#####",
                "######E######",
                "#############",
            },
            new[] // ruins: open square with a ring around the middle
            {
                "#############",
                "####L.B.L####",
                "###.n...n.###",
                "###...o...###",
                "###.m...m.###",
                "####..t..####",
                "##L.......L##",
                "##.n.###.n.##",
                "##...#C#...##",
                "##.m.#.#.m.##",
                "##o.......o##",
                "##L..n.n..L##",
                "####t...t####",
                "###...o...###",
                "###.m...m.###",
                "####L.n.L####",
                "######.######",
                "#####LSL#####",
                "######E######",
                "#############",
            },
        };

        class Style
        {
            public string Name;
            public Color Wall, Wall2, Floor, Floor2, Light, Ambient, Fog;
            public float Rough;
        }

        static readonly Style[] Styles =
        {
            new() { Name = "Cave", Wall = new Color(0.36f, 0.31f, 0.3f), Wall2 = new Color(0.28f, 0.25f, 0.27f), Floor = new Color(0.33f, 0.3f, 0.27f), Floor2 = new Color(0.27f, 0.25f, 0.24f),
                Light = new Color(0.35f, 1f, 0.75f), Ambient = new Color(0.25f, 0.28f, 0.33f), Fog = new Color(0.04f, 0.09f, 0.09f), Rough = 0.14f },
            new() { Name = "Crypt", Wall = new Color(0.4f, 0.41f, 0.5f), Wall2 = new Color(0.3f, 0.31f, 0.4f), Floor = new Color(0.34f, 0.34f, 0.41f), Floor2 = new Color(0.27f, 0.27f, 0.34f),
                Light = new Color(0.45f, 0.7f, 1f), Ambient = new Color(0.26f, 0.27f, 0.38f), Fog = new Color(0.05f, 0.06f, 0.12f) },
            new() { Name = "Ruins", Wall = new Color(0.5f, 0.4f, 0.31f), Wall2 = new Color(0.39f, 0.3f, 0.25f), Floor = new Color(0.43f, 0.35f, 0.28f), Floor2 = new Color(0.34f, 0.28f, 0.24f),
                Light = new Color(1f, 0.55f, 0.2f), Ambient = new Color(0.36f, 0.28f, 0.26f), Fog = new Color(0.14f, 0.07f, 0.04f), Rough = 0.04f },
        };

        public static DungeonMap Build(Theme theme, Vector3 position)
        {
            string[] plan = Plans[(int)theme];
            Style style = Styles[(int)theme];
            int rows = plan.Length, columns = plan[0].Length;
            var root = new GameObject("Dungeon " + style.Name).transform;
            root.position = position;
            var map = root.gameObject.AddComponent<DungeonMap>();
            map.ambient = style.Ambient * 1.5f;
            map.fog = style.Fog;

            char At(int x, int z) => x < 0 || z < 0 || x >= columns || z >= rows ? '#' : plan[rows - 1 - z][x];
            Vector3 Place(int x, int z) => new Vector3((x - (columns - 1) / 2f) * Cell, 0f, z * Cell);

            var size = new Vector3(columns * Cell, 0.2f, rows * Cell);
            var middle = new Vector3(0f, -0.1f, (rows - 1) * Cell / 2f);
            GameObject ground = new GameObject("Ground");
            ground.transform.SetParent(root, false);
            Collider(ground, middle, size);
            WorldScene.Walkable(ground);

            var random = new System.Random((int)theme + 3);
            float Next(float range) => ((float)random.NextDouble() * 2f - 1f) * range;
            List<Transform> always = new List<Transform>(), strong = new List<Transform>();

            for (int cz = 0; cz < rows; cz += Chunk)
                for (int cx = 0; cx < columns; cx += Chunk)
                {
                    var s = new Shape { Grain = 0.1f }.Seed(cz * 31 + cx);
                    for (int z = cz; z < Mathf.Min(rows, cz + Chunk); z++)
                        for (int x = cx; x < Mathf.Min(columns, cx + Chunk); x++)
                        {
                            Vector3 place = Place(x, z);
                            if (At(x, z) == '#')
                            {
                                bool seen = false;
                                for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++) seen |= At(x + dx, z + dz) != '#';
                                if (seen) Wall(s, root, place);
                                continue;
                            }
                            Floor(s, place);
                            s.Box(place + Vector3.up * (Height + 0.1f), new Vector3(Cell, 0.2f, Cell), style.Wall2);
                            if (theme == Theme.Cave) for (int i = 0; i < 2; i++) Stalactite(s, place);
                            Letter(At(x, z), s, place, x, z);
                        }
                    if (!s.IsEmpty) s.Make($"{style.Name} {cx}-{cz}", root);
                }
            always.AddRange(strong);
            map.mobSpots = always.ToArray();
            return map;

            void Wall(Shape s, Transform parent, Vector3 place)
            {
                var solid = new GameObject("Wall");
                solid.transform.SetParent(parent, false);
                solid.transform.localPosition = place;
                Collider(solid, Vector3.up * Height / 2f, new Vector3(Cell, Height, Cell));
                if (style.Rough > 0.1f)
                {
                    // Layers of rock of different width, slightly turned.
                    for (int row = 0; row < 4; row++)
                    {
                        float h = Height / 4f, low = Cell + 0.25f + Next(0.22f), top = Cell + 0.15f + Next(0.22f);
                        s.Block(place + new Vector3(Next(0.06f), (row + 0.5f) * h, Next(0.06f)), new Vector3(low, h + 0.04f, low), new Vector3(top, 0f, top), random.Next(2) == 0 ? style.Wall : style.Wall2, 0f, Next(5f));
                    }
                    for (int i = 0; i < 4; i++)
                        s.Ball(place + Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(Next(1f), 0.15f, Cell * 0.5f), new Vector3(0.9f, 0.7f, 0.7f) * (1f + Next(0.4f)), style.Wall2, 0.2f, 4, 6);
                    return;
                }
                // Masonry: rows of blocks with shifted joints.
                for (int row = 0; row < 5; row++)
                {
                    float h = Height / 5f, inset = row == 0 || row == 4 ? 0.12f : 0f;
                    Color color = (row + (int)place.x) % 2 == 0 ? style.Wall : style.Wall2;
                    s.Box(place + Vector3.up * (row + 0.5f) * h, new Vector3(Cell + inset, h - 0.05f, Cell + inset), color);
                }
                s.Box(place + Vector3.up * Height / 2f, new Vector3(Cell - 0.08f, Height, Cell - 0.08f), style.Wall2 * 0.6f);
            }

            void Floor(Shape s, Vector3 place)
            {
                for (int i = 0; i < 4; i++)
                {
                    var corner = new Vector3((i % 2 - 0.5f) * Cell / 2f, -0.06f, (i / 2 - 0.5f) * Cell / 2f);
                    float gap = style.Rough > 0.1f ? 0f : 0.05f;
                    s.Box(place + corner + Vector3.up * (gap > 0f ? Next(0.008f) : 0f), new Vector3(Cell / 2f - gap, 0.12f, Cell / 2f - gap), random.Next(3) == 0 ? style.Floor2 : style.Floor);
                }
                s.Box(place + Vector3.down * 0.1f, new Vector3(Cell, 0.1f, Cell), style.Floor2 * 0.5f);
                if (random.Next(3) == 0) s.Ball(place + new Vector3(Next(1.2f), 0.03f, Next(1.2f)), Vector3.one * 0.18f, style.Wall, 0.2f, 3, 5);
                if (theme == Theme.Ruins && random.Next(6) == 0)
                    s.Box(place + new Vector3(Next(0.5f), 0.005f, Next(0.5f)), new Vector3(0.05f, 0.012f, 1.6f), Shape.Shine(new Color(1f, 0.4f, 0.1f)), 0f, Next(90f));
            }

            void Stalactite(Shape s, Vector3 place)
            {
                Vector3 top = place + new Vector3(Next(1.3f), Height + 0.05f, Next(1.3f));
                s.Tube(top, top + Vector3.down * (0.4f + Mathf.Abs(Next(0.8f))), 0.2f, 0f, style.Wall2, 5);
            }

            void Letter(char letter, Shape s, Vector3 place, int x, int z)
            {
                switch (letter)
                {
                    case 'S': map.start = Point("Start", root, place); break;
                    case 'E': map.exit = WorldScene.Gate("Exit", root, place + Vector3.back * 0.6f, true); break;
                    case 'B': map.bossSpot = Point("Boss Spot", root, place); WorldScene.VictoryGate(root, place + new Vector3(2.5f, 0f, -0.5f)); break;
                    case 'm': always.Add(Point("Mob Spot", root, place)); break;
                    case 'n': strong.Add(Point("Mob Spot", root, place)); break;
                    case 'C': Chest(root, place); break;
                    case 't': Trap(root, place, (x + z) * 1.3f); break;
                    case 'L': Lamp(s, place, x, z); break;
                    case 'o': Obstacle(s, place); break;
                }
            }

            void Lamp(Shape s, Vector3 place, int x, int z)
            {
                // Move the light towards the nearest wall, so it does not stand in the way.
                Vector3 side = At(x - 1, z) == '#' ? Vector3.left : At(x + 1, z) == '#' ? Vector3.right : At(x, z + 1) == '#' ? Vector3.forward : Vector3.back;
                Vector3 foot = place + side * 1f;
                Color shine = Shape.Shine(style.Light);
                if (theme == Theme.Cave)
                    for (int i = 0; i < 5; i++)
                    {
                        Vector3 stem = foot + new Vector3(Next(0.4f), 0f, Next(0.4f));
                        float h = 0.35f + Mathf.Abs(Next(0.8f));
                        s.Tube(stem, stem + Vector3.up * h, 0.05f, 0.04f, ItemModels.Bone, 5).Tube(stem + Vector3.up * h, stem + Vector3.up * (h + 0.16f), 0.2f, 0.02f, shine, 7);
                    }
                else if (theme == Theme.Crypt)
                {
                    s.Block(foot + Vector3.up * 0.4f, new Vector3(0.5f, 0.8f, 0.5f), new Vector3(0.35f, 0f, 0.35f), style.Wall2);
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 candle = foot + new Vector3(i % 2 * 0.2f - 0.1f, 0.8f, i / 2 * 0.2f - 0.1f);
                        s.Tube(candle, candle + Vector3.up * (0.12f + i * 0.04f), 0.035f, 0.03f, ItemModels.Bone, 5).Tube(candle + Vector3.up * (0.12f + i * 0.04f), candle + Vector3.up * (0.22f + i * 0.04f), 0.03f, 0f, shine, 4);
                    }
                }
                else
                {
                    s.Tube(foot, foot + Vector3.up * 0.8f, 0.1f, 0.1f, ItemModels.Iron, 6).Tube(foot + Vector3.up * 0.75f, foot + Vector3.up * 1f, 0.2f, 0.36f, ItemModels.Iron, 8);
                    for (int i = 0; i < 4; i++) s.Tube(foot + new Vector3(Next(0.15f), 0.95f, Next(0.15f)), foot + new Vector3(Next(0.15f), 1.5f, Next(0.15f)), 0.14f, 0f, shine, 5);
                }
                var lamp = new GameObject("Lamp").AddComponent<Light>();
                lamp.transform.SetParent(root, false);
                lamp.transform.localPosition = foot - side * 0.9f + Vector3.up * 2.1f;
                lamp.type = LightType.Point;
                lamp.range = 13f;
                lamp.intensity = 10f;
                lamp.color = Color.Lerp(style.Light, Color.white, 0.25f);
            }

            void Obstacle(Shape s, Vector3 place)
            {
                var solid = new GameObject("Obstacle");
                solid.transform.SetParent(root, false);
                solid.transform.localPosition = place;
                if (theme == Theme.Cave)
                {
                    Collider(solid, Vector3.up * 1.2f, new Vector3(1.1f, 2.4f, 1.1f));
                    s.Ball(place + Vector3.up * 0.4f, new Vector3(1.7f, 1.5f, 1.6f), style.Wall, 0.18f, 5, 7).Tube(place, place + new Vector3(0.2f, 2.6f, 0f), 0.6f, 0f, style.Wall2, 6);
                }
                else if (theme == Theme.Crypt)
                {
                    Collider(solid, Vector3.up * 0.5f, new Vector3(1.1f, 1f, 2.2f));
                    s.Box(place + Vector3.up * 0.35f, new Vector3(1.1f, 0.7f, 2.2f), style.Wall).Box(place + new Vector3(0.12f, 0.78f, 0f), new Vector3(1.2f, 0.16f, 2.3f), style.Wall2, 0f, 6f);
                    s.Box(place + new Vector3(0.12f, 0.88f, 0.2f), new Vector3(0.12f, 0.05f, 1.1f), ItemModels.Gold, 0f, 6f).Box(place + new Vector3(0.14f, 0.88f, 0.4f), new Vector3(0.5f, 0.05f, 0.12f), ItemModels.Gold, 0f, 6f);
                }
                else
                {
                    Collider(solid, Vector3.up * 1.5f, new Vector3(0.9f, 3f, 0.9f));
                    float top = 1.6f + Mathf.Abs(Next(2f));
                    s.Box(place + Vector3.up * 0.15f, new Vector3(1.2f, 0.3f, 1.2f), style.Wall2).Tube(place + Vector3.up * 0.3f, place + Vector3.up * top, 0.42f, 0.38f, style.Wall, 9);
                    s.Tube(place + new Vector3(0.9f, 0.3f, 0.6f), place + new Vector3(1.5f, 0.3f, -0.6f), 0.36f, 0.36f, style.Wall, 9);
                }
            }
        }

        static void Chest(Transform root, Vector3 place)
        {
            Transform chest = Point("Chest", root, place);
            chest.localRotation = Quaternion.Euler(0f, 180f, 0f); // the lid opens towards the entrance
            GameObject box = new Shape().Box(new Vector3(0f, 0.27f, 0f), new Vector3(0.95f, 0.54f, 0.6f), ItemModels.Wood).Box(new Vector3(-0.36f, 0.27f, 0f), new Vector3(0.1f, 0.57f, 0.64f), ItemModels.Gold)
                .Box(new Vector3(0.36f, 0.27f, 0f), new Vector3(0.1f, 0.57f, 0.64f), ItemModels.Gold).Box(new Vector3(0f, 0.53f, 0f), new Vector3(0.8f, 0.03f, 0.48f), Shape.Shine(new Color(1f, 0.8f, 0.3f))).Make("Chest Box", chest);
            Transform lid = Point("Lid", chest, new Vector3(0f, 0.55f, -0.3f));
            new Shape().Block(new Vector3(0f, 0.12f, 0.3f), new Vector3(0.99f, 0.24f, 0.64f), new Vector3(0.99f, 0f, 0.35f), ItemModels.Wood * 1.15f).Box(new Vector3(0f, 0.06f, 0.63f), new Vector3(0.16f, 0.2f, 0.06f), ItemModels.Gold).Make("Chest Lid", lid);
            BoxCollider collider = Collider(chest.gameObject, new Vector3(0f, 0.4f, 0f), new Vector3(1f, 0.8f, 0.7f));
            chest.gameObject.layer = ItemLayer;
            chest.gameObject.AddComponent<XRSimpleInteractable>().colliders.Add(collider);
            chest.gameObject.AddComponent<HoverHighlight>();
            Set(chest.gameObject.AddComponent<LootChest>(), ("lid", lid));
            Object.DestroyImmediate(box.GetComponent<Collider>());
        }

        static void Trap(Transform root, Vector3 place, float shift)
        {
            Transform trap = Point("Spike Trap", root, place);
            new Shape().Box(new Vector3(0f, 0.012f, 0f), new Vector3(2.2f, 0.024f, 2.2f), new Color(0.13f, 0.12f, 0.14f)).Make("Trap Plate", trap);
            var s = new Shape();
            for (int x = -2; x <= 2; x++) for (int z = -2; z <= 2; z++) s.Tube(new Vector3(x * 0.42f, 0f, z * 0.42f), new Vector3(x * 0.42f, 0.55f, z * 0.42f), 0.05f, 0f, ItemModels.Steel, 4);
            GameObject spikes = s.Make("Spikes", trap, new Vector3(0f, -0.55f, 0f));
            Set(trap.gameObject.AddComponent<SpikeTrap>(), ("spikes", spikes.transform), ("halfSize", 1.1f), ("shift", shift));
        }
    }
}
