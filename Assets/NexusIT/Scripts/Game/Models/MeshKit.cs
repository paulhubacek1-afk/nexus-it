using System.Collections.Generic;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// Procedural meshes for the models: boxes with rounded edges (real bevels that catch the light, instead of
    /// razor-sharp cubes). Meshes are built for a unit cube so they work with the existing scale-based layout:
    /// the rounding is computed for the final size and stored in unit space, so after scaling the radius is even.
    /// UVs are in metres (box projection), so textures keep the same density on every object.
    /// </summary>
    public static class MeshKit
    {
        static readonly Dictionary<long, Mesh> RoundedCache = new Dictionary<long, Mesh>();

        /// <summary>Edge radius used for a box of this size: 1 cm for furniture, less for thin parts, none for tiny ones.</summary>
        public static float RadiusFor(Vector3 size)
        {
            float min = Mathf.Min(Mathf.Abs(size.x), Mathf.Min(Mathf.Abs(size.y), Mathf.Abs(size.z)));
            if (min < 0.006f) return 0f;
            return Mathf.Min(0.012f, min * 0.22f);
        }

        /// <summary>A rounded unit cube for an object that will be scaled to <paramref name="size"/>.</summary>
        public static Mesh RoundedBox(Vector3 size, float radius, int segments = 2)
        {
            size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            if (radius <= 0f || size.x <= 0f || size.y <= 0f || size.z <= 0f) return null;
            long key = Quant(size.x) * 73856093L ^ Quant(size.y) * 19349663L ^ Quant(size.z) * 83492791L ^ Quant(radius) * 2654435761L ^ segments;
            if (RoundedCache.TryGetValue(key, out var cached) && cached != null) return cached;

            var half = size * 0.5f;
            var inner = new Vector3(Mathf.Max(0f, half.x - radius), Mathf.Max(0f, half.y - radius), Mathf.Max(0f, half.z - radius));
            // Grid per face: a flat middle and 'segments' steps across each rounded edge.
            int n = segments * 2 + 1;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            void Face(Vector3 normal, Vector3 u, Vector3 v)
            {
                int start = verts.Count;
                float hu = Vector3.Dot(Abs(u), half), hv = Vector3.Dot(Abs(v), half), hn = Vector3.Dot(Abs(normal), half);
                float iu = Vector3.Dot(Abs(u), inner), iv = Vector3.Dot(Abs(v), inner);
                for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    float a = Coord(i, n, segments, iu, hu), b = Coord(j, n, segments, iv, hv);
                    var p = normal * hn + u * a + v * b;
                    // Pull every surface point onto the rounded box: clamp to the inner box, push out by the radius.
                    var c = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                    var d = p - c;
                    var nn = d.sqrMagnitude > 1e-12f ? d.normalized : normal;
                    var pos = c + nn * radius;
                    verts.Add(new Vector3(pos.x / size.x, pos.y / size.y, pos.z / size.z));
                    // Normals live in unit space: the inverse-transpose of the later scale is the size itself.
                    norms.Add(new Vector3(nn.x * size.x, nn.y * size.y, nn.z * size.z).normalized);
                    uvs.Add(new Vector2(Vector3.Dot(pos, u), Vector3.Dot(pos, v)));
                }
                for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = start + j * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            Face(Vector3.forward, Vector3.left, Vector3.up);
            Face(Vector3.back, Vector3.right, Vector3.up);
            Face(Vector3.right, Vector3.forward, Vector3.up);
            Face(Vector3.left, Vector3.back, Vector3.up);
            Face(Vector3.up, Vector3.right, Vector3.forward);
            Face(Vector3.down, Vector3.right, Vector3.back);

            var mesh = new Mesh { name = $"RoundedBox {size.x:0.###}x{size.y:0.###}x{size.z:0.###}" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            RoundedCache[key] = mesh;
            return mesh;
        }

        /// <summary>Grid coordinate i of n along one face axis: flat part from -inner to +inner, rounded steps beyond.</summary>
        static float Coord(int i, int n, int segments, float inner, float half)
        {
            if (i == 0) return -half;
            if (i == n) return half;
            if (i <= segments) return Mathf.Lerp(-half, -inner, Mathf.Sin(i / (float)segments * Mathf.PI * 0.5f));
            if (i >= n - segments) return Mathf.Lerp(inner, half, 1f - Mathf.Cos((i - (n - segments)) / (float)segments * Mathf.PI * 0.5f));
            return Mathf.Lerp(-inner, inner, (i - segments) / (float)(n - 2 * segments));
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        static long Quant(float f) => (long)Mathf.Round(f * 2000f);
    }
}
