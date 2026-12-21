using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace NexusIT.EditorTools
{
    /// <summary>
    /// Generates the game's surface textures (seamless, 512 px): a light albedo that the material colour tints, and a
    /// matching normal map for relief. Concrete, plaster, wood grain, brushed metal, fabric, cardboard, pegboard and a
    /// fine plastic grain. Written as PNG assets once; materials get them by name in <see cref="Apply"/>.
    /// </summary>
    public static class TextureForge
    {
        public const string Dir = "Assets/NexusIT/Textures/Surfaces";
        const int Size = 512;

        enum Kind { Concrete, Plaster, Wood, Metal, Fabric, Cardboard, Pegboard, Plastic, Rubber }

        // Material name → surface and how many metres one texture tile covers.
        static readonly Dictionary<string, (Kind kind, float metres, float bump)> Map = new Dictionary<string, (Kind, float, float)>
        {
            { "Concrete", (Kind.Concrete, 2.0f, 1.0f) }, { "Asphalt", (Kind.Concrete, 1.2f, 1.4f) }, { "Kerb", (Kind.Concrete, 1.0f, 0.9f) },
            { "Walkway", (Kind.Concrete, 1.5f, 0.8f) }, { "PadGrey", (Kind.Concrete, 1.5f, 0.7f) }, { "FloorSeam", (Kind.Concrete, 1.0f, 0.5f) },
            { "OfficeFloor", (Kind.Plastic, 0.6f, 0.6f) },
            { "WallPaint", (Kind.Plaster, 1.5f, 0.9f) }, { "WallGrime", (Kind.Plaster, 1.5f, 1.0f) }, { "Ceiling", (Kind.Plaster, 2.0f, 0.6f) },
            { "BenchWood", (Kind.Wood, 1.0f, 0.8f) }, { "DeskWood", (Kind.Wood, 1.0f, 0.6f) }, { "FrameWood", (Kind.Wood, 0.6f, 0.7f) },
            { "ShelfBoard", (Kind.Wood, 0.8f, 0.7f) }, { "JunkBoard", (Kind.Wood, 0.8f, 1.1f) },
            { "Pegboard", (Kind.Pegboard, 0.2f, 1.0f) },
            { "Metal", (Kind.Metal, 0.5f, 0.4f) }, { "MetalDark", (Kind.Metal, 0.5f, 0.4f) }, { "ShelfSteel", (Kind.Metal, 0.5f, 0.4f) },
            { "Blade", (Kind.Metal, 0.3f, 0.3f) }, { "DoorFrame", (Kind.Metal, 0.8f, 0.4f) }, { "FuseGrey", (Kind.Plastic, 0.3f, 0.5f) },
            { "RouterBody", (Kind.Plastic, 0.3f, 0.5f) }, { "WindowFrame", (Kind.Metal, 0.8f, 0.3f) }, { "DroneBody", (Kind.Plastic, 0.3f, 0.5f) },
            { "Chair", (Kind.Fabric, 0.25f, 0.8f) }, { "Rug", (Kind.Fabric, 0.4f, 1.0f) }, { "EsdMat", (Kind.Rubber, 0.5f, 0.6f) }, { "Rubber", (Kind.Rubber, 0.3f, 0.6f) },
            { "Cardboard", (Kind.Cardboard, 0.6f, 0.6f) }, { "Box", (Kind.Cardboard, 0.6f, 0.6f) },
            { "MonitorPlastic", (Kind.Plastic, 0.3f, 0.5f) }, { "MonitorFrame", (Kind.Plastic, 0.3f, 0.5f) }, { "Beige", (Kind.Plastic, 0.3f, 0.5f) },
            { "Pot", (Kind.Plastic, 0.3f, 0.6f) }, { "LampShade", (Kind.Metal, 0.3f, 0.3f) }, { "ToolRed", (Kind.Plastic, 0.2f, 0.4f) },
            { "PadLight", (Kind.Concrete, 1.5f, 0.6f) }, { "PadWhite", (Kind.Plaster, 1.0f, 0.4f) }, { "Paper", (Kind.Cardboard, 0.3f, 0.2f) },
        };

        static readonly string[] NoTexture = { "Screen", "Glow", "Glass", "Led", "Tube", "Bulb", "Sky", "Map", "Crt", "Seal", "Beacon", "Oil", "Grid", "Tape", "Fiber" };

        static readonly Dictionary<Kind, (Texture2D albedo, Texture2D normal)> Loaded = new Dictionary<Kind, (Texture2D, Texture2D)>();

        /// <summary>Gives a material the surface its name asks for (or a fine plastic grain, or nothing for screens and lights).</summary>
        public static void Apply(Material m, string name)
        {
            Kind kind; float metres, bump;
            if (Map.TryGetValue(name, out var e)) (kind, metres, bump) = e;
            else
            {
                foreach (var n in NoTexture)
                    if (name.Contains(n)) { Clear(m); return; }
                (kind, metres, bump) = (Kind.Plastic, 0.3f, 0.35f);
            }
            var (albedo, normal) = Get(kind);
            m.SetTexture("_BaseMap", albedo);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", bump);
            m.EnableKeyword("_NORMALMAP");
            var scale = new Vector2(1f / metres, 1f / metres);
            m.SetTextureScale("_BaseMap", scale);
            m.mainTextureScale = scale;
        }

        static void Clear(Material m)
        {
            m.SetTexture("_BaseMap", null);
            m.SetTexture("_BumpMap", null);
            m.DisableKeyword("_NORMALMAP");
        }

        static (Texture2D, Texture2D) Get(Kind kind)
        {
            if (Loaded.TryGetValue(kind, out var t) && t.Item1 != null && t.Item2 != null) return t;
            Directory.CreateDirectory(Dir);
            string a = $"{Dir}/{kind}_albedo.png", n = $"{Dir}/{kind}_normal.png";
            if (!File.Exists(a) || !File.Exists(n))
            {
                var h = Height(kind);
                File.WriteAllBytes(a, Albedo(kind, h).EncodeToPNG());
                File.WriteAllBytes(n, Normal(h, kind == Kind.Pegboard ? 6f : kind == Kind.Metal || kind == Kind.Plastic ? 2f : 4f).EncodeToPNG());
                AssetDatabase.ImportAsset(a);
                AssetDatabase.ImportAsset(n);
                Configure(a, false);
                Configure(n, true);
            }
            var r = (AssetDatabase.LoadAssetAtPath<Texture2D>(a), AssetDatabase.LoadAssetAtPath<Texture2D>(n));
            Loaded[kind] = r;
            return r;
        }

        static void Configure(string path, bool normal)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 4;
            imp.sRGBTexture = !normal;
            imp.maxTextureSize = Size;
            imp.SaveAndReimport();
        }

        // ------------------------------------------------------------------ generation

        static float[,] Height(Kind kind)
        {
            var h = new float[Size, Size];
            var rng = new System.Random(1000 + (int)kind);
            int seed = rng.Next(1, 100000);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = x / (float)Size, v = y / (float)Size;
                float val;
                switch (kind)
                {
                    case Kind.Concrete:
                        val = Fbm(u, v, 8, 6, seed) * 0.8f + Fbm(u, v, 64, 2, seed + 7) * 0.2f;
                        if (Hash(x, y, seed) > 0.985f) val -= 0.35f;            // small pores
                        break;
                    case Kind.Plaster:
                        val = Fbm(u, v, 16, 5, seed) * 0.6f + Fbm(u, v, 4, 3, seed + 3) * 0.4f;
                        break;
                    case Kind.Wood:
                    {
                        float warp = Fbm(u, v, 4, 4, seed) * 1.2f;
                        float rings = Mathf.Sin((v * 48f + warp * 3f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                        float fibres = Fbm2(u, v, 8, 256, 3, seed + 5);
                        val = rings * 0.4f + fibres * 0.6f;
                        break;
                    }
                    case Kind.Metal:
                        val = Fbm2(u, v, 4, 256, 3, seed) * 0.7f + Fbm(u, v, 16, 2, seed + 2) * 0.3f;
                        break;
                    case Kind.Fabric:
                    {
                        float wx = Mathf.Sin(u * Mathf.PI * 2f * 96f), wy = Mathf.Sin(v * Mathf.PI * 2f * 96f);
                        val = 0.5f + 0.25f * (wx > 0 ? wy : -wy) + (Fbm(u, v, 32, 3, seed) - 0.5f) * 0.4f;
                        break;
                    }
                    case Kind.Cardboard:
                        val = Fbm2(u, v, 32, 8, 4, seed) * 0.7f + (Mathf.Sin(v * Mathf.PI * 2f * 40f) * 0.5f + 0.5f) * 0.3f;
                        break;
                    case Kind.Pegboard:
                    {
                        // 8 × 8 holes per tile (one tile = 20 cm → 25 mm grid)
                        float cx = (u * 8f) % 1f - 0.5f, cy = (v * 8f) % 1f - 0.5f;
                        float d = Mathf.Sqrt(cx * cx + cy * cy);
                        val = 0.6f + (Fbm(u, v, 16, 3, seed) - 0.5f) * 0.2f;
                        if (d < 0.14f) val = 0f;
                        else if (d < 0.18f) val *= (d - 0.14f) / 0.04f;
                        break;
                    }
                    case Kind.Rubber:
                        val = Fbm(u, v, 48, 3, seed) * 0.5f + 0.25f;
                        break;
                    default: // plastic: fine orange peel
                        val = Fbm(u, v, 48, 3, seed);
                        break;
                }
                h[x, y] = Mathf.Clamp01(val);
            }
            return h;
        }

        static Texture2D Albedo(Kind kind, float[,] h)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            var px = new Color32[Size * Size];
            // How much the surface shows its structure in colour (the material colour does the rest).
            float contrast = kind == Kind.Concrete ? 0.32f : kind == Kind.Wood ? 0.24f : kind == Kind.Plaster ? 0.12f
                           : kind == Kind.Metal ? 0.14f : kind == Kind.Cardboard ? 0.2f : kind == Kind.Fabric ? 0.22f
                           : kind == Kind.Pegboard ? 0.15f : 0.05f;
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float v = h[x, y];
                float g = 1f - contrast + contrast * v;
                if (kind == Kind.Pegboard && v <= 0.02f) g = 0.12f;
                byte b = (byte)(Mathf.Clamp01(g) * 255f);
                px[y * Size + x] = new Color32(b, b, b, 255);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static Texture2D Normal(float[,] h, float strength)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float dx = (h[(x + 1) % Size, y] - h[(x - 1 + Size) % Size, y]) * strength;
                float dy = (h[x, (y + 1) % Size] - h[x, (y - 1 + Size) % Size]) * strength;
                var n = new Vector3(-dx, -dy, 1f).normalized;
                px[y * Size + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255), (byte)((n.y * 0.5f + 0.5f) * 255), (byte)((n.z * 0.5f + 0.5f) * 255), 255);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Seamless fractal value noise: lattice coordinates wrap at the period, so the tile edges match.</summary>
        static float Fbm(float u, float v, int period, int octaves, int seed) => Fbm2(u, v, period, period, octaves, seed);

        /// <summary>Like <see cref="Fbm"/> with different cell counts across and along (stretched grain, brushed metal).</summary>
        static float Fbm2(float u, float v, int px, int py, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * ValueNoise(u * px, v * py, px, py, seed + o * 131);
                norm += amp;
                amp *= 0.5f;
                px *= 2; py *= 2;
            }
            return sum / norm;
        }

        static float ValueNoise(float x, float y, int px, int py, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float L(int ix, int iy) => Hash(((ix % px) + px) % px, ((iy % py) + py) % py, seed);
            return Mathf.Lerp(Mathf.Lerp(L(x0, y0), L(x0 + 1, y0), fx), Mathf.Lerp(L(x0, y0 + 1), L(x0 + 1, y0 + 1), fx), fy);
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }
    }
}
