using System;
using System.Linq;
using UnityEngine;
using static Guild.Editor.Kit;

namespace Guild.Editor
{
    /// <summary>Houses and ruins made of the village pack: walls are 2 metres wide and 3 high.</summary>
    public static class VillageModels
    {
        /// <summary>A pack model, solid when needed. The box is fitted to the model.</summary>
        public static GameObject Piece(string model, Transform parent, Vector3 place, float yaw = 0f, float scale = 1f, bool solid = true, Vector3 tilt = default)
        {
            GameObject made = Packs.Put(model, parent, place, yaw, scale);
            if (tilt != default) made.transform.localRotation *= Quaternion.Euler(tilt);
            if (!solid) return made;
            Bounds b = Bounds(made.transform);
            Collider(made, b.center, b.size);
            return made;
        }

        /// <summary>Size of all parts in the space of the holder.</summary>
        public static Bounds Bounds(Transform holder)
        {
            bool first = true;
            Bounds all = default;
            foreach (MeshFilter part in holder.GetComponentsInChildren<MeshFilter>())
            {
                Matrix4x4 to = holder.worldToLocalMatrix * part.transform.localToWorldMatrix;
                Bounds b = part.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = to.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    if (first) all = new Bounds(corner, Vector3.zero);
                    first = false;
                    all.Encapsulate(corner);
                }
            }
            return all;
        }

        /// <param name="wide">Pairs of metres along X, 2 or 3.</param>
        /// <param name="deep">The same along Z, the door looks along Z.</param>
        /// <param name="ruin">0 is a whole house, 1 has almost nothing left.</param>
        public static Transform House(Transform parent, string name, Vector3 place, float yaw, int wide, int deep, int floors, int seed, float ruin = 0f, string wall = "Plaster", float scale = 1f)
        {
            Transform root = Point(name, parent, place);
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            root.localScale = Vector3.one * scale;
            var random = new System.Random(seed);
            for (int floor = 0; floor < floors; floor++)
            {
                float y = floor * 3f;
                string style = floor == 0 ? wall : "Plaster";
                for (int side = 0; side < 4; side++)
                {
                    bool front = side % 2 == 0;
                    int count = front ? wide : deep;
                    float away = front ? deep : wide;
                    for (int i = 0; i < count; i++)
                    {
                        if (random.NextDouble() < ruin * (0.45f + 0.45f * floor)) continue;
                        bool door = side == 0 && floor == 0 && i == count / 2;
                        string kind = door ? "Door_Round" : random.Next(3) == 0 ? "Window_Wide_Round" : random.Next(2) == 0 ? "Window_Thin_Round" : "Straight";
                        Quaternion turn = Quaternion.Euler(0f, side * 90f, 0f);
                        GameObject made = Packs.Put($"Village/Wall_{style}_{kind}", root, turn * new Vector3(i * 2f - count + 1f, 0f, away) + Vector3.up * y, side * 90f + 180f);
                        if (kind.StartsWith("Window") && ruin < 0.1f) Packs.Put("Village/Window_" + (kind.Contains("Thin") ? "Thin_Round1" : "Wide_Round1"), made.transform);
                        if (door)
                        {
                            foreach (float x in new[] { -0.78f, 0.78f }) Collider(made, new Vector3(x, 1.5f, -0.1f), new Vector3(0.44f, 3f, 0.3f));
                            if (ruin < 0.1f) Packs.Put("Village/Door_1_Round", made.transform, new Vector3(0.51f, 0f, 0f));
                            if (ruin < 0.1f) Collider(made, new Vector3(0f, 1.2f, 0f), new Vector3(1.2f, 2.4f, 0.2f));
                        }
                        else Collider(made, new Vector3(0f, 1.5f, -0.1f), new Vector3(2f, 3f, 0.35f));
                    }
                }
                foreach (float x in new[] { -1f, 1f })
                    foreach (float z in new[] { -1f, 1f })
                        if (random.NextDouble() >= ruin * 0.6f) Packs.Put("Village/Corner_Exterior_Wood", root, new Vector3(x * wide, y, z * deep), x > 0f ? z > 0f ? 0f : 90f : z > 0f ? 270f : 180f);
            }
            for (int x = 0; x < wide; x++) for (int z = 0; z < deep; z++) Packs.Put("Village/Floor_WoodDark", root, new Vector3(x * 2f - wide + 1f, 0.03f, z * 2f - deep + 1f));
            if (ruin > 0f) return root;
            string roof = $"Village/Roof_RoundTiles_{wide * 2}x{deep * 2}";
            Packs.Put(roof, root, Vector3.up * floors * 3f);
            foreach (float z in new[] { -1f, 1f }) Packs.Put("Village/Roof_Front_Brick" + wide * 2, root, new Vector3(0f, floors * 3f, z * (deep - 0.1f)), z > 0f ? 0f : 180f);
            return root;
        }

        public static void Looks(Transform root, int layer)
        {
            foreach (Renderer part in root.GetComponentsInChildren<Renderer>()) if (part.gameObject.layer == 0) part.gameObject.layer = layer;
        }
    }
}
