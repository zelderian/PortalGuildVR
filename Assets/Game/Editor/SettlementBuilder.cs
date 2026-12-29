using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static Guild.Editor.Kit;

namespace Guild.Editor
{
    /// <summary>The settlement: 44 x 44 metres, portal in the north, palisade with a gate, places for buildings around the core.</summary>
    public static class SettlementBuilder
    {
        const float Half = 22f, WallZ = 8f, GateWidth = 6f;

        static readonly Color Rock = new Color(0.38f, 0.38f, 0.43f);

        static readonly Vector3[] FreePlots =
        {
            new(-9f, 0f, 2.5f), new(9f, 0f, 2.5f), new(-16f, 0f, 0.5f), new(16f, 0f, 0.5f),
            new(-16f, 0f, -8f), new(16f, 0f, -8f), new(-12f, 0f, -16f), new(13f, 0f, -16f),
        };

        static readonly Vector3 ForgePlace = new Vector3(7.5f, 0f, -7.5f);

        public static void Build(Places places)
        {
            Transform root = new GameObject("Settlement").transform;

            places.home = Point("Home", root, new Vector3(0f, 0f, -12f));
            places.core = Point("Core Point", root, Vector3.zero);
            places.dummy = Point("Dummy Point", root, new Vector3(4.5f, 0f, -16.5f));
            places.shelter = Point("Shelter", root, new Vector3(-4f, 0f, -18f));
            Campfire(root, places);
            Core(root);
            places.portal = WorldScene.Gate("Portal", root, new Vector3(0f, 0f, 17f), false);

            places.sites = new BuildSite[Buildings.PlotCount];
            places.sites[Buildings.ForgePlot] = Site(root, Buildings.ForgePlot, ForgePlace);
            places.sites[Buildings.WallsPlot] = Site(root, Buildings.WallsPlot, new Vector3(0f, 0f, WallZ));
            for (int i = 0; i < FreePlots.Length; i++) places.sites[2 + i] = Site(root, 2 + i, FreePlots[i]);

            PrefabFactory.AllItems(new GameObject("Things").transform);
            Boards(root);

            // Free building.
            var tools = new GameObject("Construction");
            tools.AddComponent<StructureSet>().prefabs = StructureModels.Prefabs();
            tools.AddComponent<Placement>();
        }

        // ---------- land ----------


        public static void Lamp(Transform root, Vector3 place, Color color, float range, float power)
        {
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = place;
            lamp.type = LightType.Point;
            lamp.range = range;
            lamp.intensity = power;
            lamp.color = color;
        }

        static void Campfire(Transform root, Places places)
        {
            Vector3 fire = new Vector3(-6.5f, 0f, -9f);
            var s = new Shape();
            for (int i = 0; i < 8; i++) s.Ball(Quaternion.Euler(0f, i * 45f, 0f) * new Vector3(0f, 0.08f, 0.6f), Vector3.one * 0.3f, Rock, 0.2f, 3, 5);
            for (int i = 0; i < 4; i++) s.Tube(Quaternion.Euler(0f, i * 90f + 20f, 0f) * new Vector3(0f, 0.05f, 0.45f), new Vector3(0f, 0.4f, 0f), 0.06f, 0.05f, ItemModels.DarkWood, 5);
            for (int i = 0; i < 5; i++) s.Tube(Quaternion.Euler(0f, i * 72f, 0f) * new Vector3(0f, 0.1f, 0.18f), Quaternion.Euler(0f, i * 72f, 0f) * new Vector3(0f, 0.6f + i % 2 * 0.35f, 0.06f), 0.16f, 0f, Shape.Shine(new Color(1f, 0.45f + i % 2 * 0.25f, 0.1f)), 5);
            foreach (float a in new[] { 40f, 140f, 260f })
            {
                Vector3 side = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.22f, 1.9f), along = Quaternion.Euler(0f, a, 0f) * Vector3.right * 0.8f;
                s.Tube(side - along, side + along, 0.2f, 0.2f, ItemModels.Wood, 7);
            }
            s.Make("Campfire", root, fire);
            Lamp(root, fire + Vector3.up * 1.3f, new Color(1f, 0.6f, 0.3f), 11f, 12f);

            places.villagerSpots = new Transform[13];
            for (int i = 0; i < places.villagerSpots.Length; i++)
            {
                Vector3 spot = Quaternion.Euler(0f, i * 360f / 6.5f, 0f) * Vector3.forward * (i % 2 == 0 ? 2.7f : 3.6f);
                places.villagerSpots[i] = Point($"Villager Spot {i + 1}", root, fire + spot);
            }
        }

        static void Core(Transform root)
        {
            GameObject altar = new Shape().Block(new Vector3(0f, 0.15f, 0f), new Vector3(2.2f, 0.3f, 2.2f), new Vector3(1.9f, 0f, 1.9f), Rock).Tube(new Vector3(0f, 0.3f, 0f), new Vector3(0f, 0.8f, 0f), 0.7f, 0.55f, Rock * 0.85f, 8)
                .Tube(new Vector3(0f, 0.8f, 0f), new Vector3(0f, 0.95f, 0f), 0.75f, 0.75f, ItemModels.Gold * 0.8f, 8).Make("Core", root);
            altar.AddComponent<XRSimpleInteractable>().colliders.Add(Collider(altar, new Vector3(0f, 0.5f, 0f), new Vector3(1.5f, 1f, 1.5f)));
            GameObject crystal = new Shape { Grain = 0.2f }.Ball(Vector3.zero, new Vector3(0.6f, 1.2f, 0.6f), ItemModels.Magic, 0f, 4, 6).Make("Crystal", altar.transform, new Vector3(0f, 1.75f, 0f));
            Lamp(root, new Vector3(0f, 2.6f, 0f), new Color(0.4f, 0.8f, 1f), 9f, 8f);
            Set(altar.AddComponent<CoreCrystal>(), ("label", Text("Core Label", altar.transform, new Vector3(0f, 3f, 0f), 0.045f, true)), ("crystal", crystal.transform));
        }

        // ---------- building places ----------

        static BuildSite Site(Transform root, int index, Vector3 place)
        {
            bool forge = index == Buildings.ForgePlot, walls = index == Buildings.WallsPlot;
            Transform site = Point(forge ? "Forge" : walls ? "Walls" : $"Plot {index - 1}", root, place);
            if (!walls) site.localRotation = Quaternion.LookRotation(Victims.Flat(new Vector3(0f, 0f, -5f) - place));

            // The post (or the anvil) is the only part that hands can touch.
            Vector3 foot = forge ? new Vector3(0f, 0f, 0.2f) : walls ? new Vector3(4.6f, 0f, -1.8f) : new Vector3(0f, 0f, 2.75f);
            GameObject post = (forge ? BuildingModels.Anvil() : BuildingModels.Post()).Make(forge ? "Anvil" : $"Post {index}", site, foot);
            if (walls) post.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            BoxCollider touch = forge ? Collider(post, new Vector3(0.05f, 0.43f, 0f), new Vector3(0.75f, 0.86f, 0.4f)) : Collider(post, new Vector3(0f, 0.5f, 0f), new Vector3(0.5f, 1f, 0.45f));
            site.gameObject.AddComponent<XRSimpleInteractable>().colliders.Add(touch);

            var levels = new GameObject[Buildings.Choice.Length * Buildings.MaxLevel + 2 * Buildings.MaxLevel];
            foreach (Building type in forge ? new[] { Building.Forge } : walls ? new[] { Building.Walls } : Buildings.Choice)
                for (int level = 1; level <= Buildings.MaxLevel; level++)
                {
                    GameObject made = walls ? Walls(level, site) : BuildingModels.Make(type, level, site);
                    foreach (BoxCollider box in made.GetComponentsInChildren<BoxCollider>())
                    {
                        var hole = box.gameObject.AddComponent<NavMeshObstacle>();
                        hole.center = box.center;
                        hole.size = box.size;
                        hole.carving = true;
                    }
                    made.SetActive(false);
                    levels[((int)type - 1) * Buildings.MaxLevel + level - 1] = made;
                }

            GameObject scaffold = null;
            if (!walls)
            {
                scaffold = BuildingModels.Scaffold().Make($"Scaffold {index}", site, forge ? new Vector3(0f, 0f, -1.6f) : Vector3.zero);
                scaffold.SetActive(false);
            }
            Vector3[] around = walls ? new[] { new Vector3(3.4f, 0f, -2f), new Vector3(-3.4f, 0f, -2f), new Vector3(5.8f, 0f, -2f), new Vector3(-5.8f, 0f, -2f) }
                : forge ? new[] { new Vector3(0.9f, 0f, 1f), new Vector3(-0.9f, 0f, 1f), new Vector3(1.2f, 0f, -0.3f), new Vector3(-1.2f, 0f, -0.3f) }
                : new[] { new Vector3(1.2f, 0f, 2.4f), new Vector3(-1.2f, 0f, 2.4f), new Vector3(2.5f, 0f, 0.8f), new Vector3(-2.5f, 0f, 0.8f) };
            var spots = new Transform[around.Length];
            for (int i = 0; i < spots.Length; i++) spots[i] = Point($"Work Spot {i + 1}", site, around[i]);
            Vector3 text = foot + new Vector3(0f, forge ? 1.75f : 1.6f, 0f);

            var made2 = site.gameObject.AddComponent<BuildSite>();
            Set(made2, ("index", index), ("label", Text("Label", site, text, 0.02f, true)), ("levels", levels), ("workSpots", spots),
                ("center", Point("Center", site, forge ? new Vector3(0f, 0f, -1.2f) : Vector3.zero)), ("towerTop", Point("Tower Top", site, new Vector3(0f, 4.8f, 0f))));
            if (scaffold != null) Set(made2, ("scaffold", scaffold));
            if (walls) site.gameObject.AddComponent<GateSpikes>();
            return made2;
        }

        static GameObject Walls(int level, Transform site)
        {
            Transform all = Point($"Walls {level}", site, Vector3.zero);
            float length = Half - GateWidth / 2f - 0.3f;
            Mesh half = BuildingModels.Palisade(level, length).Save($"Palisade {level}");
            foreach (float side in new[] { -1f, 1f })
            {
                GameObject part = Shape.Make(half, all, new Vector3(side > 0f ? GateWidth / 2f + 0.3f : -Half, 0f, 0f));
                Collider(part, new Vector3(length / 2f, 1.5f, 0f), new Vector3(length, 3f, 0.6f));
            }
            BuildingModels.Gate(level, GateWidth).Make($"Gate {level}", all);
            return all.gameObject;
        }

        // ---------- boards ----------

        static Transform Board(string name, Transform root, Vector3 place, float yaw, Vector2 size, float bottom)
        {
            Transform board = Point(name, root, place);
            board.localRotation = Quaternion.Euler(0f, yaw, 0f);
            float top = bottom + size.y;
            GameObject wood = new Shape().Box(new Vector3(-size.x / 2f - 0.05f, top / 2f, 0.06f), new Vector3(0.12f, top + 0.15f, 0.12f), ItemModels.DarkWood).Box(new Vector3(size.x / 2f + 0.05f, top / 2f, 0.06f), new Vector3(0.12f, top + 0.15f, 0.12f), ItemModels.DarkWood)
                .Box(new Vector3(0f, bottom + size.y / 2f, 0.06f), new Vector3(size.x, size.y, 0.06f), new Color(0.2f, 0.15f, 0.12f)).Box(new Vector3(0f, top + 0.05f, 0.04f), new Vector3(size.x + 0.4f, 0.08f, 0.25f), ItemModels.Wood).Make(name + " Wood", board);
            Collider(wood, new Vector3(0f, top / 2f, 0.06f), new Vector3(size.x + 0.2f, top, 0.12f));
            return board;
        }

        static void Boards(Transform root)
        {
            Transform main = Board("Board", root, new Vector3(-2f, 0f, -8.8f), -25f, new Vector2(1.4f, 0.95f), 0.85f);
            Button(main, "Портал и отряд", new Vector3(0f, 1.62f, 0f), new Vector2(1.2f, 0.22f), 0.015f, TouchButton.Action.Portal);
            Button(main, "Игра с друзьями", new Vector3(0f, 1.34f, 0f), new Vector2(1.2f, 0.22f), 0.015f, TouchButton.Action.Friends);
            Button(main, "Слова силы", new Vector3(0f, 1.06f, 0f), new Vector2(1.2f, 0.22f), 0.015f, TouchButton.Action.Words);

            Transform runes = Board("Rune Board", root, new Vector3(2.6f, 0f, -7.6f), 18f, new Vector2(2.5f, 1.75f), 0.75f);
            var lines = new LineRenderer[RuneRecognizer.Runes.Length];
            var labels = new TextMesh[lines.Length];
            for (int i = 0; i < lines.Length; i++)
            {
                var cell = new Vector3((i % 3 - 1) * 0.8f, 2.2f - i / 3 * 0.57f, 0f);
                lines[i] = RuneLine(runes, RuneRecognizer.Runes[i], cell + Vector3.up * 0.05f, 0.13f, 0.02f);
                labels[i] = Text("Rune Text", runes, cell + Vector3.down * 0.19f, 0.0065f, false);
            }
            Set(runes.gameObject.AddComponent<RuneBoard>(), ("lines", lines), ("labels", labels));

            Transform training = Board("Training Board", root, new Vector3(7f, 0f, -18.5f), 140f, new Vector2(2.4f, 1.25f), 0.95f);
            TextMesh text = Text("Techniques", training, new Vector3(0f, 1.58f, -0.01f), 0.0105f, false);
            Set(training.gameObject.AddComponent<TechniqueBoard>(), ("text", text));
        }

        public static LineRenderer RuneLine(Transform parent, Rune rune, Vector3 place, float size, float width)
        {
            var line = new GameObject("Rune " + rune).AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.transform.localPosition = place;
            line.transform.localScale = Vector3.one * size;
            line.useWorldSpace = false;
            line.alignment = LineAlignment.View;
            line.widthMultiplier = width;
            line.sharedMaterial = PrefabFactory.Glowing;
            line.sortingOrder = 3;
            return line;
        }

        public static TouchButton Button(Transform parent, string title, Vector3 place, Vector2 size, float letters, TouchButton.Action action)
        {
            GameObject button = new Shape().Box(Vector3.zero, new Vector3(size.x, size.y, 0.05f), new Color(0.34f, 0.36f, 0.45f)).Make("Button " + action, parent, place);
            button.layer = ItemLayer;
            BoxCollider box = Collider(button, Vector3.zero, new Vector3(size.x, size.y, 0.06f));
            button.AddComponent<XRSimpleInteractable>().colliders.Add(box);
            button.AddComponent<HoverHighlight>();
            var made = button.AddComponent<TouchButton>();
            Set(made, ("action", action));
            Text(title, parent, place + Vector3.back * 0.032f, letters, false).text = title;
            return made;
        }
    }
}
