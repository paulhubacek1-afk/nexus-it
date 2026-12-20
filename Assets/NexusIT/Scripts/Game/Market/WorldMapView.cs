using System.Collections.Generic;
using NexusIT.Core;
using TMPro;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// Dot-matrix map of Europe on the garage wall (phase 8): headquarters, own branches with network lines,
    /// rival offices in their colours. Local +z points into the room; the map is built at runtime.
    /// </summary>
    public class WorldMapView : Interactable
    {
        public float width = 1.5f, height = 1.12f;
        public TextMeshPro header, footer;

        const float LonMin = -10f, LonMax = 28f, LatMin = 38.5f, LatMax = 57.5f;
        const float Dot = 0.018f;

        Transform _pins;
        Transform _hq;
        bool _subscribed, _dirty = true;
        float _next;

        public override string Title => "Weltkarte";
        public override string Subtitle
        {
            get
            {
                var sim = GameRoot.Instance?.Sim;
                if (sim == null) return null;
                if (!sim.MarketOpen) return $"Weltmarkt ab Firmenlevel {Balance.MarketUnlockLevel}";
                return $"Marktanteil {sim.PlayerShare:0} % · {sim.State.market.branches.Count} Standorte";
            }
        }

        public override void GetOptions(List<InteractOption> o)
        {
            o.Add(InteractOption.Make(InteractKey.Primary, "Markt im Terminal öffnen", () =>
            {
                Sfx.Play(SfxId.Click);
                if (TerminalUI.Instance != null) TerminalUI.Instance.OpenMarket();
            }));
        }

        void Start()
        {
            BuildLand();
            _pins = new GameObject("Pins").transform;
            _pins.SetParent(transform, false);
        }

        void OnDisable()
        {
            if (_subscribed && GameRoot.Instance != null)
            {
                GameRoot.Instance.SimEvent -= OnSimEvent;
                GameRoot.Instance.SimReplaced -= OnReplaced;
            }
            _subscribed = false;
        }

        void OnSimEvent(SimEvent e)
        {
            if (e.type == SimEventType.WorldMarket || e.type == SimEventType.LevelUp) _dirty = true;
        }

        void OnReplaced() => _dirty = true;

        void Update()
        {
            var root = GameRoot.Instance;
            if (root == null) return;
            if (!_subscribed)
            {
                root.SimEvent += OnSimEvent;
                root.SimReplaced += OnReplaced;
                _subscribed = true;
            }
            if (_hq != null)
            {
                float k = 1f + Mathf.Sin(Time.time * 3f) * 0.25f;
                _hq.localScale = new Vector3(0.05f * k, 0.05f * k, 0.01f);
            }
            if (Time.time >= _next) { _next = Time.time + 5f; _dirty = true; }
            if (_dirty && root.Sim != null) { _dirty = false; Refresh(root.Sim); }
        }

        // ------------------------------------------------------------------ geometry

        // Local +z faces the room, so the viewer's right is local -x: east goes to -x.
        Vector3 Map(float lon, float lat, float z = 0.012f) =>
            new Vector3(width / 2f - (lon - LonMin) / (LonMax - LonMin) * width, (lat - LatMin) / (LatMax - LatMin) * height - height / 2f, z);

        bool Inside(float lon, float lat) => lon >= LonMin && lon <= LonMax && lat >= LatMin && lat <= LatMax;

        void BuildLand()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float stepX = Dot * 1.75f;
            for (float x = -width / 2f + stepX / 2f; x < width / 2f; x += stepX)
            for (float y = -height / 2f + stepX / 2f; y < height / 2f; y += stepX)
            {
                float lon = LonMin + (width / 2f - x) / width * (LonMax - LonMin);
                float lat = LatMin + (y + height / 2f) / height * (LatMax - LatMin);
                if (!EuropeOutline.IsLand(lon, lat)) continue;
                AddQuad(verts, tris, new Vector3(x, y, 0.008f), Dot / 2f, Dot / 2f);
            }
            var mesh = new Mesh { name = "Europe Dots" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            var normals = new Vector3[verts.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.forward;   // towards the room
            mesh.normals = normals;
            mesh.RecalculateBounds();
            var go = new GameObject("Land");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mats.Get(Color.black, Palette.Accent * 0.45f, 0f);   // emission only: wall lights leave no hot spot
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>A flat quad facing +z (the room). Clockwise as seen from the front.</summary>
        static void AddQuad(List<Vector3> v, List<int> t, Vector3 c, float hx, float hy)
        {
            int i = v.Count;
            v.Add(c + new Vector3(-hx, -hy)); v.Add(c + new Vector3(-hx, hy)); v.Add(c + new Vector3(hx, hy)); v.Add(c + new Vector3(hx, -hy));
            t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }

        // ------------------------------------------------------------------ pins

        void Refresh(Simulation sim)
        {
            if (_pins == null) return;
            for (int i = _pins.childCount - 1; i >= 0; i--) Destroy(_pins.GetChild(i).gameObject);
            _hq = null;
            var mk = sim.State.market;

            if (!mk.open)
            {
                if (header != null) header.text = $"<size=60%><color={Palette.Rich(Palette.TextDim)}>WELTMARKT</color></size>\nab Firmenlevel {Balance.MarketUnlockLevel}";
                if (footer != null) footer.text = "";
                Pin(MarketCatalog.HomeLon, MarketCatalog.HomeLat, Palette.Accent, 0.05f, "ZENTRALE", true);
                return;
            }

            var home = Map(MarketCatalog.HomeLon, MarketCatalog.HomeLat);
            // Rival offices first, so own pins sit on top.
            foreach (var r in mk.rivals)
            {
                var def = MarketCatalog.Rival(r.id);
                ColorUtility.TryParseHtmlString(def.color, out var col);
                if (r.acquired) col = Palette.Accent * 0.8f;
                foreach (var id in r.cities)
                {
                    var c = MarketCatalog.CityById(id);
                    if (c == null || !Inside(c.lon, c.lat)) continue;
                    var p = Prim.Box(_pins, "Rival " + def.id, Map(c.lon, c.lat, 0.014f) + new Vector3(0.025f, -0.02f, 0), new Vector3(0.028f, 0.028f, 0.008f),
                        Mats.Get(col * 0.6f, col * 1.4f, 0.4f), false);
                    p.transform.localRotation = Quaternion.Euler(0, 0, 45);
                }
            }
            foreach (var b in mk.branches)
            {
                var c = MarketCatalog.CityById(b.cityId);
                if (c == null) continue;
                var p = Map(c.lon, c.lat);
                Line(home, p, Palette.Accent);
                Pin(c.lon, c.lat, Palette.Accent, 0.032f + 0.01f * b.level, c.name.ToUpperInvariant(), false);
            }
            Pin(MarketCatalog.HomeLon, MarketCatalog.HomeLat, Color.white, 0.05f, "ZENTRALE", true);

            if (header != null)
                header.text = $"<size=60%><color={Palette.Rich(Palette.TextDim)}>NEXUS NETWORK</color></size>\nMarktanteil <color={Palette.Rich(Palette.Accent)}>{sim.PlayerShare:0} %</color>";
            if (footer != null)
            {
                var sb = new System.Text.StringBuilder($"<color={Palette.Rich(Palette.Accent)}>■</color> Du {sim.PlayerShare:0} %   ");
                foreach (var r in mk.rivals)
                {
                    var def = MarketCatalog.Rival(r.id);
                    if (r.acquired) continue;
                    sb.Append($"<color={def.color}>■</color> {def.name.Split(' ')[0]} {sim.RivalShare(r):0} %   ");
                }
                footer.text = sb.ToString();
            }
        }

        void Pin(float lon, float lat, Color color, float size, string label, bool hq)
        {
            var pos = Map(lon, lat, 0.016f);
            var pin = Prim.Cylinder(_pins, "Pin " + label, pos, new Vector3(size, size, 0.01f), Mats.Get(color * 0.6f, color * 2.2f, 0.5f), false);
            pin.transform.localRotation = Quaternion.Euler(90, 0, 0);
            if (hq)
            {
                pin.transform.localScale = new Vector3(size, 0.01f, size);
                var ring = new GameObject("Pulse");
                ring.transform.SetParent(_pins, false);
                ring.transform.localPosition = pos;
                ring.transform.localScale = new Vector3(0.05f, 0.05f, 0.01f);   // Update pulses it; never a frame at full size
                var disc = Prim.Cylinder(ring.transform, "Disc", Vector3.zero, Vector3.one, Mats.Get(Palette.Accent * 0.3f, Palette.Accent * 0.9f, 0.3f), false);
                disc.transform.localRotation = Quaternion.Euler(90, 0, 0);
                disc.transform.localScale = new Vector3(1f, 0.2f, 1f);
                _hq = ring.transform;
            }
            else pin.transform.localScale = new Vector3(size, 0.01f, size);

            var go = new GameObject("Label " + label);
            go.transform.SetParent(_pins, false);
            // Labels point away from the headquarters, so the cluster around it stays readable.
            var home = Map(MarketCatalog.HomeLon, MarketCatalog.HomeLat, pos.z);
            var away = hq ? Vector3.up : (pos - home).normalized;
            if (away.sqrMagnitude < 0.01f) away = Vector3.down;
            go.transform.localPosition = pos + away * (size * 0.5f + 0.045f) + new Vector3(away.x * 0.12f, 0f, 0.004f);
            go.transform.localRotation = Quaternion.Euler(0, 180, 0);
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = new Vector2(0.4f, 0.06f);
            t.text = label;
            t.fontSize = hq ? 0.36f : 0.3f;
            t.fontStyle = FontStyles.Bold;
            t.alignment = TextAlignmentOptions.Center;
            t.color = hq ? Color.white : Palette.Accent;
            t.textWrappingMode = TextWrappingModes.NoWrap;
        }

        void Line(Vector3 a, Vector3 b, Color color)
        {
            var d = b - a;
            float len = new Vector2(d.x, d.y).magnitude;
            if (len < 0.001f) return;
            var l = Prim.Box(_pins, "Link", (a + b) / 2f + new Vector3(0, 0, 0.002f), new Vector3(len, 0.01f, 0.004f), Mats.Get(color * 0.4f, color * 1.6f, 0.3f), false);
            l.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
    }
}
