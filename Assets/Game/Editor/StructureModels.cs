using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static Guild.Editor.ItemModels;
using static Guild.Editor.Kit;

namespace Guild.Editor
{
    /// <summary>Looks and prefabs of everything that can be placed freely. The front looks along Z.</summary>
    public static class StructureModels
    {
        static readonly Color Stone = new Color(0.42f, 0.42f, 0.47f), Hide = new Color(0.55f, 0.42f, 0.28f), Flame = Shape.Shine(new Color(1f, 0.55f, 0.12f)), Cloth = new Color(0.6f, 0.13f, 0.14f);

        public static StructureView[] Prefabs()
        {
            var made = new StructureView[Constructions.Count];
            for (int i = 0; i < made.Length; i++) made[i] = Prefab((Structure)i);
            return made;
        }

        static StructureView Prefab(Structure type)
        {
            StructureInfo info = Constructions.Info(type);
            var root = new GameObject("Structure " + type);
            GameObject solid = Look(type, root.transform);
            GameObject blueprint = Look(type, root.transform);
            (solid.name, blueprint.name) = ("Solid", "Blueprint");
            Material sketch = Glow("Blueprint", new Color(0.4f, 0.7f, 1f, 0.35f));
            foreach (Renderer part in blueprint.GetComponentsInChildren<Renderer>())
            {
                part.sharedMaterials = System.Array.ConvertAll(part.sharedMaterials, _ => sketch);
                part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var interactable = root.AddComponent<XRSimpleInteractable>();
            NavMeshObstacle hole = null;
            if (type == Structure.Gate)
                foreach (float side in new[] { -1f, 1f }) interactable.colliders.Add(Collider(root, new Vector3(side * 0.88f, 1.3f, 0f), new Vector3(0.3f, 2.6f, 0.4f)));
            else
            {
                interactable.colliders.Add(Collider(root, Vector3.up * info.Size.y / 2f, info.Size));
                hole = root.AddComponent<NavMeshObstacle>();
                hole.center = Vector3.up * info.Size.y / 2f;
                hole.size = info.Size;
                hole.carving = true;
                hole.enabled = false;
            }
            Vector3? fire = type switch
            {
                Structure.Campfire => new Vector3(0f, 0.3f, 0f), Structure.Kettle => new Vector3(0f, 0.15f, 0f), Structure.Smelter => new Vector3(0f, 2.9f, -0.2f),
                Structure.Torch => new Vector3(0f, 1.65f, 0f), Structure.Beacon => new Vector3(0f, 2.9f, 0f), _ => null,
            };
            if (type is Structure.Campfire or Structure.Torch or Structure.Beacon)
                SettlementBuilder.Lamp(solid.transform, fire.Value + Vector3.up * 0.5f, new Color(1f, 0.62f, 0.3f), type == Structure.Beacon ? 14f : 8f, type == Structure.Torch ? 5f : 9f);
            var view = root.AddComponent<StructureView>();
            view.solid = solid;
            view.blueprint = blueprint;
            view.hole = hole;
            if (fire != null) view.flame = Point("Flame", root.transform, fire.Value);
            view.label = Text("Label", root.transform, new Vector3(0f, info.Size.y + 0.45f, 0f), 0.02f, true);
            return Save(root).GetComponent<StructureView>();
        }

        static Material Bark => Packs.Material("Bark_NormalTree");
        static Material Cut => Packs.Plain("Cut Wood", new Color(0.72f, 0.55f, 0.36f));
        static readonly Dictionary<string, Mesh> Saved = new Dictionary<string, Mesh>();

        public static void ClearCache() => Saved.Clear();

        /// <summary>The finished thing without colliders.</summary>
        public static GameObject Look(Structure type, Transform parent)
        {
            var root = new GameObject(type.ToString());
            root.transform.SetParent(parent, false);
            string key = "Structure " + type;
            if (!Saved.TryGetValue(key, out Mesh mesh) || mesh == null) Saved[key] = mesh = Build(type).Save(key);
            if (mesh.vertexCount > 0) Shape.Make(mesh, root.transform);
            int logs = 0;
            switch (type)
            {
                case Structure.Campfire:
                case Structure.Kettle:
                    for (int i = 0; i < 9; i++) Put("Nature/Rock_Medium_" + (1 + i % 3), Quaternion.Euler(0f, i * 40f, 0f) * new Vector3(0f, -0.03f, 0.52f), i * 77f, 0.11f);
                    for (int i = 0; i < 5; i++) Log(Quaternion.Euler(0f, i * 72f + 20f, 0f) * new Vector3(0f, 0.04f, 0.42f), new Vector3(0f, 0.36f, 0f), 0.055f, 0.045f);
                    if (type == Structure.Campfire) break;
                    for (int i = 0; i < 3; i++) Log(Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0f, 0f, 0.7f), new Vector3(0f, 1.5f, 0f), 0.04f, 0.03f);
                    Put("Props/Cauldron", new Vector3(0f, 0.42f, 0f), 0f, 0.68f);
                    break;
                case Structure.Tent:
                    foreach (float z in new[] { -1.15f, 1.15f }) foreach (float x in new[] { -1f, 1f }) Log(new Vector3(x * 0.98f, 0f, z), new Vector3(-x * 0.14f, 1.78f, z), 0.045f, 0.035f);
                    Log(new Vector3(0f, 1.6f, -1.35f), new Vector3(0f, 1.6f, 1.35f), 0.045f, 0.04f);
                    Put("Props/Bag", new Vector3(0.75f, 0f, 1.35f), 40f, 0.55f);
                    break;
                case Structure.Bench:
                    Put("Props/Workbench", Vector3.zero, 0f, 0.9f);
                    Put("Props/Workbench_Drawers", Vector3.zero, 0f, 0.9f);
                    Log(new Vector3(0.05f, 0.87f, 0.15f), new Vector3(0.75f, 0.87f, 0.2f), 0.07f, 0.065f);
                    break;
                case Structure.Anvil: Put("Props/Anvil_Log", Vector3.zero, 0f, 1f); Put("Props/Whetstone", new Vector3(1.05f, 0f, 0f), 90f, 0.75f); break;
                case Structure.RuneTable:
                    Put("Props/Table_Large", Vector3.zero, 0f, 0.62f);
                    Put("Props/Book_7", new Vector3(0f, 0.52f, 0.05f), 10f, 1f);
                    Put("Props/CandleStick_Triple", new Vector3(-0.6f, 0.5f, 0f), 0f, 0.8f);
                    Put("Props/Scroll_1", new Vector3(0.35f, 0.5f, 0.12f), 30f);
                    Put("Props/Potion_4", new Vector3(0.62f, 0.5f, -0.1f));
                    break;
                case Structure.Depot:
                    Put("Props/Crate_Wooden", new Vector3(-0.55f, 0.1f, -0.2f), 8f, 0.85f);
                    Put("Props/Barrel", new Vector3(0.35f, 0.1f, -0.25f), 0f, 0.95f);
                    Put("Props/Bag", new Vector3(0.8f, 0.1f, 0.25f), 200f, 0.7f);
                    for (int i = 0; i < 3; i++) Log(new Vector3(-0.75f, 0.21f + i / 2 * 0.18f, 0.35f + i % 2 * 0.22f - i / 2 * -0.11f), new Vector3(0.4f, 0.21f + i / 2 * 0.18f, 0.35f + i % 2 * 0.22f - i / 2 * -0.11f), 0.1f, 0.1f);
                    break;
                case Structure.Banner:
                    Log(Vector3.zero, new Vector3(0f, 2.85f, 0f), 0.05f, 0.035f);
                    GameObject cloth = Put("Props/Banner_1_Cloth", new Vector3(0f, 2.65f, 0.07f));
                    foreach (Renderer part in cloth.GetComponentsInChildren<Renderer>()) part.sharedMaterial = Packs.Variant("MI_Banner", "Banner Red", null, Cloth);
                    break;
                case Structure.WoodWall:
                    for (int i = 0; i < 6; i++) Log(new Vector3(-0.83f + i * 0.333f, -0.3f, 0f), new Vector3(-0.83f + i * 0.333f, 2f + i * 5 % 3 * 0.1f, 0f), 0.18f, 0.15f);
                    foreach (float y in new[] { 0.55f, 1.5f }) Log(new Vector3(-1f, y, -0.2f), new Vector3(1f, y, -0.2f), 0.06f, 0.06f);
                    break;
                case Structure.Gate:
                    foreach (float x in new[] { -0.88f, 0.88f }) Log(new Vector3(x, -0.3f, 0f), new Vector3(x, 2.6f, 0f), 0.16f, 0.14f);
                    Log(new Vector3(-1.15f, 2.5f, 0f), new Vector3(1.15f, 2.5f, 0f), 0.12f, 0.12f);
                    foreach (float x in new[] { -1f, 1f }) Log(new Vector3(x * 0.84f, 1.95f, 0f), new Vector3(x * 0.4f, 2.45f, 0f), 0.06f, 0.06f);
                    break;
                case Structure.StoneWall: Put("Village/Wall_UnevenBrick_Straight", new Vector3(0f, -0.85f, -0.12f)); Put("Village/Wall_UnevenBrick_Straight", new Vector3(0f, -0.85f, 0.12f), 180f); break;
                case Structure.Spikes:
                    Log(new Vector3(-0.95f, 0.3f, 0f), new Vector3(0.95f, 0.3f, 0f), 0.08f, 0.08f);
                    for (int i = 0; i < 6; i++) Log(new Vector3(-0.8f + i * 0.32f, 0f, i % 2 == 0 ? -0.35f : 0.35f), new Vector3(-0.8f + i * 0.32f, 1f, i % 2 == 0 ? 0.5f : -0.5f), 0.06f, 0.008f);
                    break;
                case Structure.Turret:
                    for (int i = 0; i < 3; i++) Log(Quaternion.Euler(0f, i * 120f + 60f, 0f) * new Vector3(0f, 0f, 0.5f), new Vector3(0f, 1.38f, 0f), 0.06f, 0.05f);
                    break;
                case Structure.Torch: Log(Vector3.zero, new Vector3(0f, 1.5f, 0f), 0.05f, 0.04f); break;
                case Structure.Target:
                    foreach (float x in new[] { -1f, 1f }) Log(new Vector3(x * 0.45f, 0f, 0.15f), new Vector3(x * 0.3f, 1.85f, -0.05f), 0.05f, 0.04f);
                    Log(new Vector3(0f, 0f, -0.65f), new Vector3(0f, 1.6f, -0.08f), 0.05f, 0.04f);
                    break;
                case Structure.Dummy:
                    Put("Props/Dummy", Vector3.zero, 180f, 1f);
                    break;
                case Structure.Library:
                    Put("Props/Bookcase_2", Vector3.zero, 0f, 1f);
                    Put("Props/BookStand", new Vector3(1.05f, 0f, 0.35f), -30f, 1f);
                    Put("Props/CandleStick_Stand", new Vector3(-1.05f, 0f, 0.3f), 0f, 1f);
                    break;
            }
            return root;

            GameObject Put(string model, Vector3 place, float yaw = 0f, float scale = 1f) => Packs.Put(model, root.transform, place, yaw, scale);

            void Log(Vector3 from, Vector3 to, float bottom, float top)
            {
                string name = $"{type} Log {logs++}";
                GameObject made;
                if (Saved.TryGetValue(name, out Mesh old) && old != null)
                {
                    made = Shape.Make(old, root.transform);
                    made.GetComponent<MeshRenderer>().sharedMaterials = new[] { Bark, Cut };
                }
                else
                {
                    made = TreeModels.Log(name, from, to, bottom, top, Bark, Cut);
                    Saved[name] = made.GetComponent<MeshFilter>().sharedMesh;
                }
                made.transform.SetParent(root.transform, false);
                made.transform.localPosition = from;
                made.transform.localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
            }
        }

        static void Flames(Shape s, Vector3 at, float size)
        {
            for (int i = 0; i < 6; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, i * 60f, 0f);
                s.Tube(at + turn * new Vector3(0f, 0f, 0.14f) * size, at + turn * new Vector3(0f, 0.42f + i * 5 % 3 * 0.14f, 0.05f) * size, 0.1f * size, 0f, i % 2 == 0 ? Flame : Shape.Shine(new Color(1f, 0.8f, 0.25f)), 7);
            }
        }

        /// <summary>Parts that are not in the packs.</summary>
        static Shape Build(Structure type)
        {
            var s = new Shape { Grain = 0.06f }.Seed((int)type + 40);
            switch (type)
            {
                case Structure.Campfire:
                case Structure.Kettle: Flames(s, Vector3.up * 0.1f, 1f); break;
                case Structure.Tent:
                    s.At(Vector3.zero, 0f, -90f, 0f); // the entrance looks along Z
                    s.Roof(new Vector3(0f, 0.04f, 0f), 2.3f, 1.95f, 1.58f, Hide, Hide * 0.8f);
                    s.Block(new Vector3(1.16f, 0.6f, 0f), new Vector3(0.03f, 1.15f, 0.9f), new Vector3(0.03f, 0f, 0.1f), new Color(0.12f, 0.09f, 0.08f));
                    s.Roof(new Vector3(0f, 0.6f, 0f), 2.34f, 1.3f, 1.06f, Hide * 0.75f, Hide * 0.7f);
                    break;
                case Structure.Smelter:
                    for (int row = 0; row < 7; row++)
                        for (int i = 0; i < 12; i++)
                        {
                            float a = (i + row % 2 * 0.5f) * 30f, away = 0.82f - row * 0.045f;
                            if (row < 3 && Mathf.Abs(Mathf.DeltaAngle(a, 0f)) < 32f) continue; // the mouth
                            s.Ball(Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.14f + row * 0.25f, away), new Vector3(0.42f, 0.3f, 0.36f), Stone * (0.8f + (i * 5 + row * 3) % 5 * 0.08f), 0.1f, 5, 8);
                        }
                    s.Tube(new Vector3(0f, 0f, 0f), new Vector3(0f, 1.75f, 0f), 0.7f, 0.5f, Stone * 0.6f, 14);
                    for (int row = 0; row < 4; row++) for (int i = 0; i < 7; i++) s.Ball(Quaternion.Euler(0f, (i + row % 2 * 0.5f) * 51f, 0f) * new Vector3(0f, 1.9f + row * 0.24f, 0.36f - row * 0.02f), new Vector3(0.36f, 0.28f, 0.28f), Stone * (0.7f + (i + row) % 3 * 0.08f), 0.1f, 5, 7);
                    s.Box(new Vector3(0f, 0.36f, 0.6f), new Vector3(0.6f, 0.6f, 0.2f), new Color(0.06f, 0.05f, 0.05f)).Box(new Vector3(0f, 0.78f, 0.82f), new Vector3(1f, 0.18f, 0.3f), Stone * 1.1f);
                    Flames(s, new Vector3(0f, 0.05f, 0.72f), 0.8f);
                    break;
                case Structure.RuneTable:
                    for (int i = 0; i < 6; i++) s.Box(Quaternion.Euler(0f, i * 60f, 0f) * new Vector3(0f, 0.515f, 0.24f) + new Vector3(0f, 0f, 0.02f), new Vector3(0.2f, 0.01f, 0.03f), Shape.Shine(new Color(0.5f, 0.6f, 1f)), 0f, i * 60f);
                    for (int i = 0; i < 3; i++) s.Tube(new Vector3(0.6f + i * 0.07f, 0.5f, 0.15f), new Vector3(0.58f + i * 0.1f, 0.72f + i % 2 * 0.12f, 0.15f), 0.045f, 0f, Shape.Shine(new Color(0.6f, 0.5f, 1f)), 6);
                    break;
                case Structure.Depot:
                    for (int i = 0; i < 5; i++) s.Box(new Vector3(0f, 0.05f, -0.56f + i * 0.28f), new Vector3(2f, 0.09f, 0.26f), Wood * (0.9f + i % 2 * 0.15f));
                    break;
                case Structure.Beacon:
                    for (int row = 0; row < 8; row++)
                        for (int i = 0; i < 9; i++) s.Ball(Quaternion.Euler(0f, (i + row % 2 * 0.5f) * 40f, 0f) * new Vector3(0f, 0.12f + row * 0.28f, 0.52f - row * 0.025f), new Vector3(0.4f, 0.32f, 0.3f), Stone * (0.8f + (i * 5 + row * 3) % 5 * 0.08f), 0.1f, 5, 8);
                    s.Tube(Vector3.zero, new Vector3(0f, 2.3f, 0f), 0.5f, 0.35f, Stone * 0.6f, 12).Tube(new Vector3(0f, 2.3f, 0f), new Vector3(0f, 2.62f, 0f), 0.25f, 0.45f, Iron, 12);
                    Flames(s, new Vector3(0f, 2.55f, 0f), 1.4f);
                    s.Box(new Vector3(0f, 1.2f, 0.58f), new Vector3(0.3f, 0.5f, 0.1f), Magic);
                    break;
                case Structure.Banner: s.Ball(new Vector3(0f, 2.9f, 0f), Vector3.one * 0.14f, Gold, 0f, 6, 9).Box(new Vector3(0f, 2.66f, 0.05f), new Vector3(0.95f, 0.05f, 0.05f), DarkWood); break;
                case Structure.Turret:
                    s.Box(new Vector3(0f, 1.45f, 0f), new Vector3(0.2f, 0.2f, 1f), Wood).Box(new Vector3(0f, 1.58f, 0.1f), new Vector3(0.03f, 0.05f, 0.9f), Steel);
                    foreach (float x in new[] { -1f, 1f }) s.Tube(new Vector3(0f, 1.5f, 0.42f), new Vector3(x * 0.62f, 1.5f, 0.15f), 0.05f, 0.025f, DarkWood, 8).Tube(new Vector3(x * 0.62f, 1.5f, 0.15f), new Vector3(0f, 1.55f, -0.3f), 0.008f, 0.008f, Bone, 4);
                    break;
                case Structure.Torch:
                    s.Tube(new Vector3(0f, 1.42f, 0f), new Vector3(0f, 1.56f, 0f), 0.06f, 0.1f, Iron, 10);
                    Flames(s, new Vector3(0f, 1.5f, 0f), 0.5f);
                    break;
                case Structure.Target:
                    // Straw disc with painted rings, the face looks along Z.
                    float middle = Training.TargetHeight;
                    s.Tube(new Vector3(0f, middle, -0.06f), new Vector3(0f, middle, 0.06f), 0.58f, 0.58f, new Color(0.8f, 0.66f, 0.36f), 18);
                    (float radius, Color color)[] rings = { (0.5f, new Color(0.92f, 0.88f, 0.78f)), (0.36f, new Color(0.7f, 0.14f, 0.12f)), (0.24f, new Color(0.92f, 0.88f, 0.78f)), (0.13f, new Color(0.7f, 0.14f, 0.12f)), (0.05f, new Color(0.95f, 0.75f, 0.25f)) };
                    for (int i = 0; i < rings.Length; i++) s.Tube(new Vector3(0f, middle, 0.06f), new Vector3(0f, middle, 0.065f + i * 0.004f), rings[i].radius, rings[i].radius, rings[i].color, 18);
                    break;
            }
            return s;
        }
    }
}
