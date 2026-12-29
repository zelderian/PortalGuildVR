using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Guild.Editor
{
    /// <summary>
    /// Builds low-poly meshes from simple solids with flat faces and vertex colours.
    /// All meshes are stored in one asset file that is created again with the scene.
    /// </summary>
    public class Shape
    {
        const string MeshesPath = Kit.Art + "/Meshes.asset";

        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> triangles = new List<int>();
        System.Random random = new System.Random(1);
        Matrix4x4 frame = Matrix4x4.identity;
        Vector3 inside;

        /// <summary>Random difference in brightness between faces, for a handmade look.</summary>
        public float Grain = 0.06f;

        public bool IsEmpty => vertices.Count == 0;

        public static void ClearAssets()
        {
            AssetDatabase.DeleteAsset(MeshesPath);
            AssetDatabase.CreateAsset(new Mesh { name = "Meshes" }, MeshesPath);
        }

        /// <summary>Following solids are placed relative to this frame.</summary>
        public Shape At(Vector3 position, float x = 0f, float y = 0f, float z = 0f, float scale = 1f)
        {
            frame = Matrix4x4.TRS(position, Quaternion.Euler(x, y, z), Vector3.one * scale);
            return this;
        }

        public Shape Seed(int seed)
        {
            random = new System.Random(seed);
            return this;
        }

        float Next(float range) => ((float)random.NextDouble() * 2f - 1f) * range;

        /// <summary>The colour of something that shines in the dark.</summary>
        public static Color Shine(Color color) => new Color(color.r, color.g, color.b, 0f);

        void Face(Color color, params Vector3[] points)
        {
            // Every solid is convex: the face looks away from its middle.
            Vector3 middle = Vector3.zero;
            foreach (Vector3 p in points) middle += p / points.Length;
            if (Vector3.Dot(Vector3.Cross(points[1] - points[0], points[2] - points[0]), middle - inside) < 0f) System.Array.Reverse(points);
            float shade = 1f + Next(Grain);
            var tone = new Color(color.r * shade, color.g * shade, color.b * shade, color.a > 0f ? 1f : 0f);
            for (int i = 1; i < points.Length - 1; i++)
                foreach (Vector3 p in new[] { points[0], points[i], points[i + 1] })
                {
                    triangles.Add(vertices.Count);
                    vertices.Add(frame.MultiplyPoint3x4(p));
                    colors.Add(tone);
                }
        }

        public Shape Box(Vector3 center, Vector3 size, Color color, float x = 0f, float y = 0f, float z = 0f) =>
            Block(center, size, size, color, x, y, z);

        /// <summary>Box whose top differs from the bottom, both centred.</summary>
        public Shape Block(Vector3 center, Vector3 bottom, Vector3 top, Color color, float x = 0f, float y = 0f, float z = 0f)
        {
            inside = center;
            Quaternion turn = Quaternion.Euler(x, y, z);
            float h = bottom.y / 2f;
            Vector3 P(float sx, float sy, float sz)
            {
                Vector3 size = sy < 0f ? bottom : top;
                return center + turn * new Vector3(sx * size.x / 2f, sy * h, sz * size.z / 2f);
            }
            Vector3 a = P(-1, -1, -1), b = P(1, -1, -1), c = P(1, -1, 1), d = P(-1, -1, 1);
            Vector3 e = P(-1, 1, -1), f = P(1, 1, -1), g = P(1, 1, 1), i = P(-1, 1, 1);
            Face(color, a, e, f, b);
            Face(color, b, f, g, c);
            Face(color, c, g, i, d);
            Face(color, d, i, e, a);
            Face(color, e, i, g, f);
            Face(color, a, b, c, d);
            return this;
        }

        /// <summary>One piece of ground looking up, corners go around.</summary>
        public Shape Flat(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            inside = (a + c) / 2f + Vector3.down * 5f;
            Face(color, a, b, c, d);
            return this;
        }

        /// <summary>Round solid from the middle of the bottom along a direction. Zero top radius makes a cone.</summary>
        public Shape Tube(Vector3 from, Vector3 to, float bottom, float top, Color color, int sides = 7)
        {
            inside = (from + to) / 2f;
            Quaternion turn = Quaternion.FromToRotation(Vector3.up, to - from);
            Vector3 P(int i, Vector3 at, float radius)
            {
                float a = i * Mathf.PI * 2f / sides;
                return at + turn * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            }
            for (int i = 0; i < sides; i++)
            {
                if (top > 0.001f) Face(color, P(i, from, bottom), P(i, to, top), P(i + 1, to, top), P(i + 1, from, bottom));
                else Face(color, P(i, from, bottom), to, P(i + 1, from, bottom));
                if (top > 0.001f) Face(color, to, P(i + 1, to, top), P(i, to, top));
                Face(color, from, P(i, from, bottom), P(i + 1, from, bottom));
            }
            return this;
        }

        /// <summary>Faceted ball, or a rock when roughness is not zero.</summary>
        public Shape Ball(Vector3 center, Vector3 size, Color color, float rough = 0f, int rings = 4, int sides = 7)
        {
            inside = center;
            var points = new Vector3[rings + 1, sides];
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    float v = Mathf.PI * r / rings, u = Mathf.PI * 2f * (s + (r % 2) * 0.5f) / sides;
                    var p = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
                    if (r > 0 && r < rings) p *= 1f + Next(rough);
                    points[r, s] = center + Vector3.Scale(p, size / 2f);
                }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int n = (s + 1) % sides;
                    Vector3 a = points[r, s], b = points[r, n], c = points[r + 1, s], d = points[r + 1, n];
                    if (r % 2 == 0)
                    {
                        if (r > 0) Face(color, a, b, c);
                        if (r < rings - 1) Face(color, b, d, c);
                        if (r == 0) Face(color, a, d, c);
                    }
                    else
                    {
                        Face(color, a, b, d);
                        if (r < rings - 1) Face(color, a, d, c);
                    }
                }
            return this;
        }

        /// <summary>Gable roof, the ridge goes along X.</summary>
        public Shape Roof(Vector3 bottom, float length, float width, float height, Color color, Color end)
        {
            inside = bottom + Vector3.up * height * 0.3f;
            float x = length / 2f, z = width / 2f;
            Vector3 a = bottom + new Vector3(-x, 0f, -z), b = bottom + new Vector3(x, 0f, -z), c = bottom + new Vector3(x, 0f, z), d = bottom + new Vector3(-x, 0f, z);
            Vector3 l = bottom + new Vector3(-x, height, 0f), r = bottom + new Vector3(x, height, 0f);
            Face(color, a, l, r, b);
            Face(color, c, r, l, d);
            Face(end, b, r, c);
            Face(end, d, l, a);
            Face(color, a, b, c, d);
            return this;
        }

        public static void Store(Mesh mesh) => AssetDatabase.AddObjectToAsset(mesh, MeshesPath);

        public Mesh Save(string name)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            AssetDatabase.AddObjectToAsset(mesh, MeshesPath);
            return mesh;
        }

        /// <summary>Saves the mesh and puts it into the scene.</summary>
        public GameObject Make(string name, Transform parent, Vector3 position = default) => Make(Save(name), parent, position);

        public static GameObject Make(Mesh mesh, Transform parent, Vector3 position = default, Material material = null)
        {
            var made = new GameObject(mesh.name);
            made.transform.SetParent(parent, false);
            made.transform.localPosition = position;
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            made.AddComponent<MeshRenderer>().sharedMaterial = material != null ? material : Kit.LowPoly;
            return made;
        }
    }
}
