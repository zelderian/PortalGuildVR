using UnityEngine;

namespace Guild.Editor
{
    /// <summary>Smooth pieces of wood with bark.</summary>
    public static class TreeModels
    {
        /// <summary>A log between two points of the world.</summary>
        public static GameObject Log(string name, Vector3 from, Vector3 to, float bottom, float top, Material bark, Material cut = null, int sides = 10)
        {
            float length = (to - from).magnitude;
            var vertices = new Vector3[(sides + 1) * 2 + (sides + 1) * 2];
            var normals = new Vector3[vertices.Length];
            var tangents = new Vector4[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var side = new int[sides * 6];
            var ends = new int[(sides - 2) * 6];
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int k = 0; k < 2; k++)
                {
                    int v = i * 2 + k;
                    vertices[v] = way * (k == 0 ? bottom : top) + Vector3.up * (k * length);
                    normals[v] = way;
                    tangents[v] = new Vector4(-way.z, 0f, way.x, 1f);
                    uv[v] = new Vector2(i / (float)sides * 2f, k * Mathf.Max(0.5f, length / (bottom * 6f)));
                    int e = (sides + 1) * (2 + k) + i;
                    vertices[e] = vertices[v];
                    normals[e] = k == 0 ? Vector3.down : Vector3.up;
                    tangents[e] = new Vector4(1f, 0f, 0f, 1f);
                    uv[e] = new Vector2(way.x, way.z) * 0.5f + Vector2.one * 0.5f;
                }
                if (i == sides) break;
                int t = i * 6, n = i * 2;
                (side[t], side[t + 1], side[t + 2], side[t + 3], side[t + 4], side[t + 5]) = (n, n + 1, n + 2, n + 2, n + 1, n + 3);
            }
            for (int i = 0; i < sides - 2; i++)
            {
                int low = (sides + 1) * 2, high = (sides + 1) * 3, t = i * 6;
                (ends[t], ends[t + 1], ends[t + 2]) = (low, low + i + 1, low + i + 2);
                (ends[t + 3], ends[t + 4], ends[t + 5]) = (high, high + i + 2, high + i + 1);
            }
            var mesh = new Mesh { name = name, vertices = vertices, normals = normals, tangents = tangents, uv = uv, subMeshCount = 2 };
            mesh.SetTriangles(side, 0);
            mesh.SetTriangles(ends, 1);
            mesh.RecalculateBounds();
            Shape.Store(mesh);
            var made = new GameObject(name);
            made.transform.SetPositionAndRotation(from, Quaternion.FromToRotation(Vector3.up, to - from));
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            made.AddComponent<MeshRenderer>().sharedMaterials = new[] { bark, cut != null ? cut : bark };
            return made;
        }
    }
}
