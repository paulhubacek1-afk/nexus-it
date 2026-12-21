using System.Collections.Generic;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>Palette-tinted material cache. All runtime materials are clones of one URP Lit base asset.</summary>
    public static class Mats
    {
        static Material _base;
        static readonly Dictionary<(Color, Color, float), Material> Cache = new Dictionary<(Color, Color, float), Material>();
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int Smoothness = Shader.PropertyToID("_Smoothness");

        public static void Init(Material baseLit)
        {
            if (baseLit != null) _base = baseLit;
        }

        public static Material Get(Color color, float smoothness = 0.25f) => Get(color, Color.black, smoothness);

        public static Material Get(Color color, Color emission, float smoothness = 0.25f)
        {
            var key = (color, emission, smoothness);
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            if (_base == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                _base = new Material(shader);
            }
            m = new Material(_base) { name = "nx_" + ColorUtility.ToHtmlStringRGB(color) };
            m.SetColor(BaseColor, color);
            m.SetFloat(Smoothness, smoothness);
            if (emission.maxColorComponent > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetColor(EmissionColor, emission);
            }
            Cache[key] = m;
            return m;
        }
    }

    /// <summary>Primitive builder used by runtime views (computers) and the editor scene builder.</summary>
    public static class Prim
    {
        public static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            // Rounded edges instead of razor-sharp cube corners (the collider stays the plain box).
            if (Rounded)
            {
                var mesh = MeshKit.RoundedBox(size, MeshKit.RadiusFor(size));
                if (mesh != null) go.GetComponent<MeshFilter>().sharedMesh = mesh;
            }
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>A box with a chosen edge radius (soft shapes like a torso or a cushion).</summary>
        public static GameObject RoundBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, float radius, bool collider = false)
        {
            var go = Box(parent, name, localPos, size, mat, collider);
            var mesh = MeshKit.RoundedBox(size, Mathf.Min(radius, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.5f), 4);
            if (mesh != null) go.GetComponent<MeshFilter>().sharedMesh = mesh;
            return go;
        }

        /// <summary>Boxes get bevelled edges. Off only for the editor scene builder's huge static shell parts.</summary>
        public static bool Rounded = true;

        public static GameObject Cylinder(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                // A squashed cylinder's capsule collider lies about its shape: swap for a box.
                Object.DestroyImmediate(col);
                if (collider) go.AddComponent<BoxCollider>();
            }
            return go;
        }

        public static GameObject Sphere(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
    }
}
