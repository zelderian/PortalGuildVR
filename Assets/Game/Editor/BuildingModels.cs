using System.Collections.Generic;
using UnityEngine;
using static Guild.Editor.ItemModels;

namespace Guild.Editor
{
    /// <summary>All settlement buildings. The front looks along Z, the footprint is about 3.6 x 3.6 metres.</summary>
    public static class BuildingModels
    {
        static readonly Color Plaster = new Color(0.62f, 0.55f, 0.46f), Stone = new Color(0.4f, 0.41f, 0.46f), DarkStone = new Color(0.29f, 0.3f, 0.35f),
            Thatch = new Color(0.62f, 0.5f, 0.25f), Tile = new Color(0.48f, 0.2f, 0.17f), Slate = new Color(0.22f, 0.25f, 0.38f), Soil = new Color(0.27f, 0.18f, 0.12f),
            Window = Shape.Shine(new Color(1f, 0.75f, 0.35f)), Fire = Shape.Shine(new Color(1f, 0.5f, 0.12f));

        static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        public static void ClearCache() => Cache.Clear();

        /// <returns>Building with colliders, or null for a wall or an empty type.</returns>
        public static GameObject Make(Building type, int level, Transform parent)
        {
            string name = $"{type} {level}";
            if (!Cache.TryGetValue(name, out Mesh mesh)) Cache[name] = mesh = Build(type, level).Save(name);
            GameObject made = Shape.Make(mesh, parent);
            switch (type)
            {
                case Building.House: Kit.Collider(made, new Vector3(0f, 1.2f, 0f), new Vector3(3f + level * 0.2f, 2.4f, 2.8f)); break;
                case Building.Sawmill:
                case Building.Infirmary: Kit.Collider(made, new Vector3(0f, 1.1f, -0.3f), new Vector3(3.2f, 2.2f, 2.6f)); break;
                case Building.Mine: Kit.Collider(made, new Vector3(0f, 1f, -0.3f), new Vector3(3.4f, 2f, 2.8f)); break;
                case Building.MageTower: Kit.Collider(made, new Vector3(0f, 2f, 0f), new Vector3(2.5f, 4f, 2.5f)); break;
                case Building.WatchTower: Kit.Collider(made, new Vector3(0f, 2f, 0f), new Vector3(2f, 4f, 2f)); break;
                case Building.Yard: Kit.Collider(made, new Vector3(0f, 0.6f, -1.6f), new Vector3(3.4f, 1.2f, 0.4f)); break;
                case Building.Forge: Kit.Collider(made, new Vector3(0f, 1f, -1.7f), new Vector3(2.8f, 2f, 1.5f)); break;
            }
            return made;
        }

        static Shape Build(Building type, int level)
        {
            var s = new Shape().Seed((int)type * 10 + level);
            switch (type)
            {
                case Building.House: House(s, level); break;
                case Building.Farm: Farm(s, level); break;
                case Building.Sawmill: Sawmill(s, level); break;
                case Building.Mine: Mine(s, level); break;
                case Building.Infirmary: Infirmary(s, level); break;
                case Building.Yard: Yard(s, level); break;
                case Building.MageTower: MageTower(s, level); break;
                case Building.WatchTower: WatchTower(s, level); break;
                case Building.Forge: Forge(s, level); break;
            }
            return s;
        }

        static void Door(Shape s, float z)
        {
            s.Box(new Vector3(0f, 0.8f, z), new Vector3(0.95f, 1.6f, 0.08f), DarkWood).Box(new Vector3(0f, 0.78f, z + 0.03f), new Vector3(0.78f, 1.5f, 0.06f), Wood);
            s.Ball(new Vector3(0.28f, 0.8f, z + 0.08f), Vector3.one * 0.07f, Gold, 0f, 3, 5);
        }

        static void Pane(Shape s, Vector3 place, bool side = false)
        {
            Vector3 size = side ? new Vector3(0.06f, 0.5f, 0.5f) : new Vector3(0.5f, 0.5f, 0.06f), frame = side ? new Vector3(0.05f, 0.62f, 0.62f) : new Vector3(0.62f, 0.62f, 0.05f);
            s.Box(place, frame, DarkWood).Box(place, size, Window);
        }

        static void House(Shape s, int level)
        {
            float width = 2.8f + level * 0.2f, height = level == 3 ? 3f : 1.9f;
            s.Box(new Vector3(0f, 0.12f, 0f), new Vector3(width + 0.2f, 0.24f, 2.8f), DarkStone);
            s.Box(new Vector3(0f, height / 2f + 0.15f, 0f), new Vector3(width, height, 2.6f), level == 1 ? Wood * 1.15f : Plaster);
            foreach (float x in new[] { -width / 2f, width / 2f }) foreach (float z in new[] { -1.3f, 1.3f }) s.Box(new Vector3(x, height / 2f + 0.15f, z), new Vector3(0.16f, height, 0.16f), DarkWood);
            if (level > 1) s.Box(new Vector3(0f, 1.95f, 1.3f), new Vector3(width, 0.14f, 0.12f), DarkWood);
            Door(s, 1.32f);
            foreach (float x in new[] { -1f, 1f }) Pane(s, new Vector3(x, 1.2f, 1.31f));
            if (level == 3) foreach (float x in new[] { -0.8f, 0.8f }) Pane(s, new Vector3(x, 2.55f, 1.31f));
            s.Roof(new Vector3(0f, height + 0.1f, 0f), width + 0.5f, 3.3f, 1.3f, level == 1 ? Thatch : Tile, level == 1 ? Wood : Plaster);
            if (level > 1) s.Box(new Vector3(width * 0.3f, height + 1f, -0.6f), new Vector3(0.4f, 1.5f, 0.4f), Stone);
        }

        static void Farm(Shape s, int level)
        {
            s.Box(new Vector3(0f, 0.03f, 0f), new Vector3(3.5f, 0.06f, 3.5f), Soil);
            Color leaf = new Color(0.35f, 0.6f, 0.2f), wheat = new Color(0.85f, 0.68f, 0.25f);
            for (int row = 0; row < 5; row++)
            {
                float x = -1.3f + row * 0.65f;
                s.Box(new Vector3(x, 0.09f, 0f), new Vector3(0.35f, 0.12f, 3.2f), Soil * 0.8f);
                for (int i = 0; i < 7; i++)
                {
                    var place = new Vector3(x, 0.12f, -1.35f + i * 0.45f);
                    float tall = 0.25f + 0.13f * level;
                    if (row % 2 == 0) s.Tube(place, place + new Vector3(0.03f, tall * 1.4f, 0f), 0.05f, 0.07f, wheat, 4);
                    else s.Ball(place + Vector3.up * 0.1f, Vector3.one * (0.2f + 0.06f * level), leaf, 0.2f, 3, 5);
                }
            }
            if (level < 2) return;
            foreach (float x in new[] { -1.8f, 1.8f })
            {
                for (int i = 0; i < 4; i++) s.Box(new Vector3(x, 0.4f, -1.8f + i * 1.2f), new Vector3(0.1f, 0.8f, 0.1f), Wood);
                s.Box(new Vector3(x, 0.6f, 0f), new Vector3(0.05f, 0.1f, 3.6f), Wood);
            }
            if (level < 3) return;
            s.Box(new Vector3(0f, 0.9f, -1.5f), new Vector3(0.08f, 1.8f, 0.08f), DarkWood).Box(new Vector3(0f, 1.35f, -1.5f), new Vector3(1.3f, 0.07f, 0.07f), DarkWood);
            s.Block(new Vector3(0f, 1.15f, -1.5f), new Vector3(0.5f, 0.6f, 0.2f), new Vector3(0.35f, 0f, 0.15f), new Color(0.5f, 0.2f, 0.15f)).Ball(new Vector3(0f, 1.68f, -1.5f), Vector3.one * 0.35f, Thatch, 0.1f);
        }

        static void Sawmill(Shape s, int level)
        {
            foreach (float x in new[] { -1.5f, 1.5f }) foreach (float z in new[] { -1.5f, 0.9f }) s.Box(new Vector3(x, 1.1f, z), new Vector3(0.16f, 2.2f, 0.16f), DarkWood);
            s.Roof(new Vector3(0f, 2.2f, -0.3f), 3.6f, 3f, 0.8f, level == 1 ? Thatch : Wood * 0.8f, DarkWood);
            s.Box(new Vector3(0f, 0.75f, -0.2f), new Vector3(2.4f, 0.1f, 0.8f), Wood);
            foreach (float x in new[] { -1f, 1f }) s.Box(new Vector3(x, 0.37f, -0.2f), new Vector3(0.12f, 0.75f, 0.7f), DarkWood);
            s.Tube(new Vector3(0.2f, 0.85f, -0.23f), new Vector3(0.2f, 0.85f, -0.17f), 0.4f, 0.4f, Steel, 12);
            s.Tube(new Vector3(-1.1f, 0.95f, -0.2f), new Vector3(0.1f, 0.95f, -0.2f), 0.14f, 0.14f, Wood * 1.2f, 7);
            for (int layer = 0; layer < level + 1; layer++)
                for (int i = 0; i < 5 - layer; i++)
                    s.Tube(new Vector3(-1.2f, 0.16f + layer * 0.26f, 1.15f + (i + layer * 0.5f) * 0.14f - 0.2f), new Vector3(1.2f, 0.16f + layer * 0.26f, 1.15f + (i + layer * 0.5f) * 0.14f - 0.2f), 0.13f, 0.12f, Wood * (1f + 0.1f * (i % 2)), 6);
        }

        static void Mine(Shape s, int level)
        {
            s.Ball(new Vector3(0f, 0.7f, -0.8f), new Vector3(3.8f, 3f + level * 0.3f, 2.8f), Stone, 0.14f, 6, 9);
            s.Ball(new Vector3(-1.2f, 0.4f, 0.2f), new Vector3(1.6f, 1.5f, 1.5f), DarkStone, 0.16f).Ball(new Vector3(1.3f, 0.4f, 0.1f), new Vector3(1.5f, 1.3f, 1.5f), Stone, 0.16f);
            s.Box(new Vector3(0f, 0.85f, 0.55f), new Vector3(1.2f, 1.7f, 0.5f), new Color(0.05f, 0.05f, 0.07f));
            foreach (float x in new[] { -0.65f, 0.65f }) s.Box(new Vector3(x, 0.9f, 0.85f), new Vector3(0.18f, 1.8f, 0.2f), DarkWood);
            s.Box(new Vector3(0f, 1.85f, 0.85f), new Vector3(1.7f, 0.2f, 0.24f), DarkWood);
            foreach (float x in new[] { -0.3f, 0.3f }) s.Box(new Vector3(x, 0.04f, 1.2f), new Vector3(0.05f, 0.06f, 1.4f), Iron);
            s.Block(new Vector3(0f, 0.4f, 1.4f), new Vector3(0.5f, 0.45f, 0.7f), new Vector3(0.75f, 0f, 0.95f), Iron);
            Color ore = new Color(0.8f, 0.5f, 0.25f), gem = Shape.Shine(new Color(0.4f, 0.8f, 1f));
            for (int i = 0; i < 4; i++) s.Ball(new Vector3(-0.2f + (i % 2) * 0.35f, 0.66f, 1.2f + i / 2 * 0.35f), Vector3.one * 0.28f, i < level ? ore : Stone, 0.2f, 3, 5);
            for (int i = 0; i < level; i++) s.Tube(new Vector3(-1.3f + i * 1.2f, 1.3f, -0.1f), new Vector3(-1.45f + i * 1.3f, 1.9f, 0.1f), 0.12f, 0f, gem, 5);
        }

        static void Infirmary(Shape s, int level)
        {
            var cloth = new Color(0.86f, 0.84f, 0.76f);
            var red = new Color(0.75f, 0.12f, 0.12f);
            if (level == 1) s.Roof(new Vector3(0f, 0.02f, -0.3f), 3.2f, 2.8f, 2.3f, cloth, cloth * 0.9f);
            else
            {
                s.Box(new Vector3(0f, 1.1f, -0.3f), new Vector3(3.2f, 2.2f, 2.5f), cloth);
                s.Roof(new Vector3(0f, 2.1f, -0.3f), 3.7f, 3.1f, 1.2f, Slate, cloth);
                Pane(s, new Vector3(1.1f, 1.3f, 0.96f));
            }
            s.Box(new Vector3(0f, 0.8f, level == 1 ? 0.95f : 0.97f), new Vector3(0.9f, 1.6f, 0.06f), level == 1 ? DarkWood : Wood, level == 1 ? -30f : 0f);
            Vector3 sign = level == 1 ? new Vector3(0f, 2.6f, -0.3f) : new Vector3(0f, 2.65f, 0.95f);
            s.Box(sign, new Vector3(0.75f, 0.22f, 0.1f), red).Box(sign, new Vector3(0.22f, 0.75f, 0.1f), red);
            // Cauldron for potions.
            s.Ball(new Vector3(-1.2f, 0.4f, 1.3f), new Vector3(0.7f, 0.6f, 0.7f), Iron, 0f, 5, 8);
            s.Tube(new Vector3(-1.2f, 0.6f, 1.3f), new Vector3(-1.2f, 0.63f, 1.3f), 0.25f, 0.25f, Shape.Shine(new Color(0.9f, 0.2f, 0.3f)), 8);
            if (level == 3) s.Box(new Vector3(0f, 3.4f, -0.3f), new Vector3(0.9f, 0.9f, 0.9f), cloth).Tube(new Vector3(0f, 3.8f, -0.3f), new Vector3(0f, 4.6f, -0.3f), 0.75f, 0f, Slate, 4);
        }

        static void Yard(Shape s, int level)
        {
            s.Box(new Vector3(0f, 0.02f, 0f), new Vector3(3.6f, 0.04f, 3.6f), new Color(0.5f, 0.42f, 0.3f));
            for (int i = 0; i < 5; i++) s.Box(new Vector3(-1.7f + i * 0.85f, 0.55f, -1.7f), new Vector3(0.12f, 1.1f, 0.12f), Wood);
            s.Box(new Vector3(0f, 0.85f, -1.7f), new Vector3(3.5f, 0.1f, 0.08f), Wood).Box(new Vector3(0f, 0.45f, -1.7f), new Vector3(3.5f, 0.1f, 0.08f), Wood);
            for (int i = 0; i < level; i++)
            {
                float x = -1.1f + i * 1.1f;
                s.Tube(new Vector3(x, 0f, -0.9f), new Vector3(x, 1.3f, -0.9f), 0.06f, 0.06f, DarkWood);
                s.Tube(new Vector3(x, 1.25f, -0.95f), new Vector3(x, 1.25f, -0.78f), 0.42f, 0.42f, Thatch, 10);
                s.Tube(new Vector3(x, 1.25f, -0.79f), new Vector3(x, 1.25f, -0.76f), 0.26f, 0.26f, new Color(0.75f, 0.15f, 0.12f), 10).Tube(new Vector3(x, 1.25f, -0.77f), new Vector3(x, 1.25f, -0.745f), 0.1f, 0.1f, Color.white, 8);
            }
            s.Box(new Vector3(1.6f, 0.5f, 0.4f), new Vector3(0.15f, 1f, 1.2f), DarkWood);
            for (int i = 0; i < 3; i++) s.Box(new Vector3(1.48f, 0.75f, 0.05f + i * 0.35f), new Vector3(0.04f, 1f, 0.07f), Steel, 0f, 0f, 8f);
        }

        static void MageTower(Shape s, int level)
        {
            float height = 3f + level * 0.9f;
            s.Tube(Vector3.zero, new Vector3(0f, 0.5f, 0f), 1.45f, 1.3f, DarkStone, 10);
            s.Tube(new Vector3(0f, 0.5f, 0f), new Vector3(0f, height, 0f), 1.15f, 0.95f, Stone, 10);
            s.Tube(new Vector3(0f, height, 0f), new Vector3(0f, height + 0.3f, 0f), 1.05f, 1.3f, DarkStone, 10);
            s.Tube(new Vector3(0f, height + 0.3f, 0f), new Vector3(0f, height + 2.2f, 0f), 1.35f, 0f, Slate, 10);
            Door(s, 1.15f);
            Color glow = Shape.Shine(new Color(0.55f, 0.45f, 1f));
            for (int i = 0; i < 2 + level; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 40f + i * 75f, 0f);
                float y = 2f + i * 0.55f;
                s.Box(turn * new Vector3(0f, 0f, 1.03f) + Vector3.up * y, new Vector3(0.28f, 0.55f, 0.12f), glow, 0f, 40f + i * 75f);
            }
            s.Ball(new Vector3(0f, height + 2.5f, 0f), new Vector3(0.35f, 0.6f, 0.35f), glow, 0f, 4, 5);
            for (int i = 0; i < level; i++)
            {
                Vector3 side = Quaternion.Euler(0f, 60f + i * 120f, 0f) * new Vector3(0f, height + 0.9f, 1.7f);
                s.Ball(side, new Vector3(0.2f, 0.4f, 0.2f), glow, 0f, 4, 5);
            }
        }

        static void WatchTower(Shape s, int level)
        {
            Color post = level == 1 ? Wood : level == 2 ? DarkWood : Stone;
            foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f })
                    s.Block(new Vector3(x * 0.85f, 1.9f, z * 0.85f), new Vector3(0.26f + 0.05f * level, 3.8f, 0.26f + 0.05f * level), new Vector3(0.2f, 0f, 0.2f), post);
            foreach (float y in new[] { 1.2f, 2.6f })
            {
                s.Box(new Vector3(0f, y, 0.9f), new Vector3(1.9f, 0.12f, 0.1f), DarkWood, 0f, 0f, 20f).Box(new Vector3(0f, y, -0.9f), new Vector3(1.9f, 0.12f, 0.1f), DarkWood, 0f, 0f, -20f);
                s.Box(new Vector3(0.9f, y, 0f), new Vector3(0.1f, 0.12f, 1.9f), DarkWood, 20f).Box(new Vector3(-0.9f, y, 0f), new Vector3(0.1f, 0.12f, 1.9f), DarkWood, -20f);
            }
            s.Box(new Vector3(0f, 3.85f, 0f), new Vector3(2.5f, 0.15f, 2.5f), Wood);
            foreach (float a in new[] { 0f, 90f, 180f, 270f }) s.Box(Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 4.2f, 1.2f), new Vector3(2.5f, 0.55f, 0.08f), DarkWood, 0f, a);
            foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) s.Box(new Vector3(x * 1.1f, 4.7f, z * 1.1f), new Vector3(0.12f, 1.6f, 0.12f), DarkWood);
            s.Tube(new Vector3(0f, 5.5f, 0f), new Vector3(0f, 6.6f, 0f), 2f, 0f, level == 1 ? Thatch : level == 2 ? Tile : Slate, 4);
            s.Ball(new Vector3(0f, 4.5f, 0.9f), Vector3.one * 0.25f, Fire, 0.15f, 4, 5);
        }

        /// <summary>Furnace and roof behind the anvil.</summary>
        static void Forge(Shape s, int level)
        {
            s.Box(new Vector3(-0.5f, 0.7f, -1.8f), new Vector3(1.7f, 1.4f, 1.2f), DarkStone);
            s.Block(new Vector3(-0.5f, 2.2f, -1.9f), new Vector3(1.2f, 1.7f, 0.9f), new Vector3(0.6f, 0f, 0.6f), Stone);
            s.Box(new Vector3(-0.5f, 0.75f, -1.2f), new Vector3(0.85f, 0.6f, 0.1f), Fire);
            s.Tube(new Vector3(0.9f, 0f, -1.7f), new Vector3(0.9f, 0.8f, -1.7f), 0.4f, 0.45f, Wood, 9).Tube(new Vector3(0.9f, 0.74f, -1.7f), new Vector3(0.9f, 0.81f, -1.7f), 0.4f, 0.4f, new Color(0.2f, 0.35f, 0.45f), 9);
            foreach (float x in new[] { -1.7f, 1.7f }) foreach (float z in new[] { -2.5f, 0.6f }) s.Box(new Vector3(x, 1.4f, z), new Vector3(0.18f, 2.8f, 0.18f), DarkWood);
            s.Box(new Vector3(0f, 2.85f, -0.95f), new Vector3(3.9f, 0.14f, 3.7f), level == 1 ? Thatch : level == 2 ? Tile : Slate, 8f);
            if (level < 2) return;
            for (int i = 0; i < 4; i++) s.Box(new Vector3(1.62f, 1.5f, -2.1f + i * 0.5f), new Vector3(0.05f, 0.9f - (i % 2) * 0.2f, 0.08f), Steel);
            s.Box(new Vector3(1.66f, 1.95f, -1.35f), new Vector3(0.06f, 0.1f, 2.1f), DarkWood);
            if (level < 3) return;
            s.Ball(new Vector3(-0.5f, 3.4f, -1.9f), Vector3.one * 0.5f, Fire, 0.2f, 4, 6);
            foreach (float x in new[] { -1.7f, 1.7f }) s.Ball(new Vector3(x, 2.3f, 0.75f), Vector3.one * 0.28f, Fire, 0.1f, 4, 6);
        }

        /// <summary>Half of the palisade, from zero along X.</summary>
        public static Shape Palisade(int level, float length)
        {
            var s = new Shape().Seed(level);
            float height = 1.6f + level * 0.6f;
            Color color = level == 3 ? Stone : Wood;
            for (float x = 0.2f; x < length; x += 0.42f)
            {
                var foot = new Vector3(x, -0.1f, 0f);
                if (level < 3)
                {
                    s.Tube(foot, foot + Vector3.up * height, 0.2f, 0.18f, color, 6).Tube(foot + Vector3.up * (height - 0.02f), foot + Vector3.up * (height + 0.45f), 0.18f, 0f, color * 1.15f, 6);
                    if (level == 2) s.Tube(foot + new Vector3(0f, 1.1f, 0.1f), foot + new Vector3(0f, 1.5f, 0.75f), 0.05f, 0f, Iron, 4);
                }
                else s.Box(foot + Vector3.up * (height + 0.25f), new Vector3(0.24f, 0.5f, 0.5f), color);
            }
            if (level == 3) s.Box(new Vector3(length / 2f, height / 2f, 0f), new Vector3(length, height, 0.55f), color).Box(new Vector3(length / 2f, 0.35f, 0f), new Vector3(length, 0.7f, 0.75f), DarkStone);
            else foreach (float y in new[] { 0.7f, height - 0.4f }) s.Box(new Vector3(length / 2f, y, -0.2f), new Vector3(length, 0.14f, 0.1f), DarkWood);
            return s;
        }

        /// <summary>Gate with spikes in the ground.</summary>
        public static Shape Gate(int level, float width)
        {
            var s = new Shape().Seed(level + 5);
            Color color = level == 3 ? Stone : DarkWood;
            foreach (float x in new[] { -1f, 1f })
            {
                s.Box(new Vector3(x * width / 2f, 1.7f, 0f), new Vector3(0.6f, 3.4f, 0.7f), color).Tube(new Vector3(x * width / 2f, 3.4f, 0f), new Vector3(x * width / 2f, 4.1f, 0f), 0.5f, 0f, level == 3 ? Slate : Tile, 4);
                s.Ball(new Vector3(x * width / 2f, 2.4f, 0.45f), Vector3.one * 0.25f, Fire, 0.15f, 4, 5);
            }
            s.Box(new Vector3(0f, 3.1f, 0f), new Vector3(width, 0.3f, 0.35f), color);
            for (float x = -width / 2f + 0.6f; x < width / 2f - 0.3f; x += 0.45f)
                for (int row = 0; row < level; row++)
                    s.Tube(new Vector3(x + row * 0.15f, 0f, 0.1f + row * 0.35f), new Vector3(x + row * 0.15f, 0.28f, 0.2f + row * 0.35f), 0.04f, 0f, Iron, 4);
            return s;
        }

        public static Shape Scaffold()
        {
            var s = new Shape();
            foreach (float x in new[] { -1.8f, 1.8f }) foreach (float z in new[] { -1.8f, 1.8f }) s.Box(new Vector3(x, 1.3f, z), new Vector3(0.1f, 2.6f, 0.1f), Wood * 1.3f);
            foreach (float y in new[] { 1.1f, 2.2f })
                foreach (float a in new[] { 0f, 90f, 180f, 270f }) s.Box(Quaternion.Euler(0f, a, 0f) * new Vector3(0f, y, 1.8f), new Vector3(3.8f, 0.06f, 0.3f), Wood * 1.4f, 0f, a);
            s.Box(new Vector3(0f, 0.04f, 0f), new Vector3(3.4f, 0.08f, 3.4f), DarkStone);
            for (int i = 0; i < 4; i++) s.Box(new Vector3(-0.8f, 0.14f + i * 0.1f, 0.4f), new Vector3(1.4f, 0.09f, 0.5f), Wood * (1.2f + 0.1f * (i % 2)), 0f, i * 4f);
            return s;
        }

        /// <summary>Post of a building place: the flat top is for the hammer.</summary>
        public static Shape Post()
        {
            var s = new Shape();
            s.Tube(Vector3.zero, new Vector3(0f, 0.95f, 0f), 0.14f, 0.12f, Wood, 8).Tube(new Vector3(0f, 0.92f, 0f), new Vector3(0f, 1f, 0f), 0.2f, 0.2f, Iron, 8);
            s.Box(new Vector3(0f, 0.7f, 0.16f), new Vector3(0.5f, 0.3f, 0.05f), DarkWood);
            return s;
        }

        public static Shape Anvil()
        {
            var s = new Shape();
            s.Tube(Vector3.zero, new Vector3(0f, 0.5f, 0f), 0.3f, 0.27f, DarkWood, 9);
            s.Block(new Vector3(0f, 0.59f, 0f), new Vector3(0.36f, 0.18f, 0.28f), new Vector3(0.2f, 0f, 0.18f), Iron);
            s.Block(new Vector3(0f, 0.76f, 0f), new Vector3(0.26f, 0.2f, 0.2f), new Vector3(0.6f, 0f, 0.27f), Iron);
            s.Tube(new Vector3(0.28f, 0.8f, 0f), new Vector3(0.6f, 0.84f, 0f), 0.09f, 0f, Iron, 6);
            return s;
        }
    }
}
