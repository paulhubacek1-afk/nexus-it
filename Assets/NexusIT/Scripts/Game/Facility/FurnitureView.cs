using System.Collections.Generic;
using NexusIT.Core;
using TMPro;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>A placed piece of furniture in the annex (workbench or server rack), built from primitives at runtime.</summary>
    public class FurnitureView : Interactable
    {
        public const int Slots = Balance.RackSlots;
        public const float SlotBaseY = 0.22f, SlotPitch = 0.4f, DeviceHeight = 0.3f, FrontZ = 0.33f;

        public int uid;
        FurnitureDef _def;
        SpotAnchor _anchor;
        WorkbenchStation _station;
        readonly List<GameObject> _slotObjects = new List<GameObject>();
        readonly List<DeviceView> _devices = new List<DeviceView>();

        public static FurnitureView Create(PlacedFurniture f, FurnitureDef def, Transform parent)
        {
            var go = new GameObject(def.name + " #" + f.uid);
            go.transform.SetParent(parent, false);
            Simulation.Footprint(def, f.rot, out int sx, out int sz);
            go.transform.SetPositionAndRotation(AnnexGrid.FootprintCenter(f.x, f.z, sx, sz), AnnexGrid.Rotation(f.rot));
            var v = go.AddComponent<FurnitureView>();
            v.uid = f.uid;
            v._def = def;
            if (def.kind == FurnitureKind.Workbench) v.BuildWorkbench(f.spot);
            else v.BuildRack();
            return v;
        }

        public override string Title => _def != null ? _def.name : "Möbel";

        public override string Subtitle => _def == null ? null
            : _def.kind == FurnitureKind.Workbench ? $"Reparaturplatz {(_anchor != null ? _anchor.index + 1 : 0)}"
            : "Server-Rack · Geräte an freien Einschüben einbauen";

        public override void GetOptions(List<InteractOption> o)
        {
            var root = GameRoot.Instance;
            if (root?.Sim == null || _def == null) return;
            long refund = _def.priceCents * Balance.FurnitureRefundPercent / 100;
            o.Add(InteractOption.Make(InteractKey.Secondary, $"Abbauen und verkaufen (+{Money.Format(refund)})", () =>
            {
                var r = root.Execute(Command.RemoveFurniture(uid));
                if (r.ok) Sfx.PlayAt(SfxId.Clunk, transform.position, 0.8f);
            }, hold: 1.5f));
        }

        // ------------------------------------------------------------------ models

        void BuildWorkbench(int spot)
        {
            // Same bench as in the garage, turned so the worker stands in front (local +z).
            var model = new GameObject("Model").transform;
            model.SetParent(transform, false);
            model.localRotation = Quaternion.Euler(0, 90, 0);
            const float length = 1.8f;
            var wood = Mats.Get(Palette.Wood * 1.05f, 0.25f);
            var steel = Mats.Get(Palette.Metal, 0.45f);
            Prim.Box(model, "Top", new Vector3(0, 0.86f, 0), new Vector3(0.9f, 0.06f, length), wood);
            foreach (var dz in new[] { -length / 2 + 0.08f, length / 2 - 0.08f })
            foreach (var dx in new[] { -0.36f, 0.36f })
                Prim.Box(model, "Leg", new Vector3(dx, 0.42f, dz), new Vector3(0.06f, 0.84f, 0.06f), steel);
            Prim.Box(model, "Shelf", new Vector3(0, 0.25f, 0), new Vector3(0.8f, 0.03f, length - 0.2f), wood, false);
            Prim.Box(model, "Mat", new Vector3(-0.1f, 0.892f, -0.35f), new Vector3(0.62f, 0.006f, 0.75f), Mats.Get(new Color(0.18f, 0.3f, 0.36f), 0.2f), false);
            Prim.Box(model, "Lamp", new Vector3(0.38f, 1.5f, 0), new Vector3(0.12f, 0.03f, length - 0.3f), Mats.Get(Palette.Led, Palette.Led * 2f, 0.5f), false);
            Prim.Box(model, "LampPost", new Vector3(0.42f, 1.18f, length / 2 - 0.15f), new Vector3(0.03f, 0.64f, 0.03f), steel, false);

            var anchorGo = new GameObject($"Spot Workbench {spot}");
            anchorGo.transform.SetParent(model, false);
            anchorGo.transform.localPosition = new Vector3(-0.1f, 0.895f, -0.35f);
            anchorGo.transform.localRotation = Quaternion.Euler(0, 180, 0);
            var col = anchorGo.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.6f, 0.5f, 0.7f);
            col.center = new Vector3(0, 0.25f, 0);
            _anchor = anchorGo.AddComponent<SpotAnchor>();
            _anchor.area = SpotArea.Workbench;
            _anchor.index = spot;

            var station = new GameObject("Station");
            station.transform.SetParent(model, false);
            station.transform.localPosition = new Vector3(0, 0.89f, 0.45f);
            var st = station.transform;
            var plastic = Mats.Get(Palette.Shadow * 1.6f, 0.4f);
            Prim.Box(st, "Stand", new Vector3(0.22f, 0.12f, 0), new Vector3(0.08f, 0.24f, 0.08f), plastic);
            Prim.Box(st, "Monitor", new Vector3(0.2f, 0.42f, 0), new Vector3(0.05f, 0.36f, 0.56f), plastic);
            var screen = Prim.Box(st, "Screen", new Vector3(0.172f, 0.42f, 0), new Vector3(0.006f, 0.32f, 0.52f), Mats.Get(new Color(0.03f, 0.05f, 0.06f), Palette.Accent * 0.05f, 0.8f), false);
            var textGo = new GameObject("ScreenText");
            textGo.transform.SetParent(st, false);
            textGo.transform.localPosition = new Vector3(0.166f, 0.42f, 0);
            textGo.transform.localRotation = Quaternion.Euler(0, 90, 0);
            var text = textGo.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(0.5f, 0.3f);
            text.fontSize = 0.32f;
            text.color = Palette.Text;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            Prim.Box(st, "Keyboard", new Vector3(-0.15f, 0.015f, 0), new Vector3(0.16f, 0.025f, 0.44f), plastic);
            _station = station.AddComponent<WorkbenchStation>();
            _station.workbenchIndex = spot;
            _station.screen = text;
            _station.screenGlow = screen.GetComponent<Renderer>();

            var world = WorldController.Instance;
            if (world != null) { world.RegisterAnchor(_anchor); world.RegisterStation(_station); }
        }

        void BuildRack()
        {
            var steel = Mats.Get(Palette.Metal * 0.85f, 0.45f);
            var rail = Mats.Get(Palette.Metal * 1.35f, 0.5f);
            const float h = 1.86f, w = 0.62f, d = 0.72f;
            Prim.Box(transform, "SideL", new Vector3(-w / 2, h / 2, 0), new Vector3(0.03f, h, d), steel);
            Prim.Box(transform, "SideR", new Vector3(w / 2, h / 2, 0), new Vector3(0.03f, h, d), steel);
            Prim.Box(transform, "Top", new Vector3(0, h, 0), new Vector3(w + 0.03f, 0.04f, d), steel);
            Prim.Box(transform, "Base", new Vector3(0, 0.05f, 0), new Vector3(w + 0.03f, 0.1f, d), steel);
            Prim.Box(transform, "Back", new Vector3(0, h / 2, -d / 2 + 0.015f), new Vector3(w, h, 0.03f), Mats.Get(Palette.MetalDark, 0.4f));
            Prim.Box(transform, "RailL", new Vector3(-w / 2 + 0.035f, h / 2, FrontZ - 0.02f), new Vector3(0.025f, h - 0.1f, 0.02f), rail, false);
            Prim.Box(transform, "RailR", new Vector3(w / 2 - 0.035f, h / 2, FrontZ - 0.02f), new Vector3(0.025f, h - 0.1f, 0.02f), rail, false);
            Prim.Box(transform, "Brand", new Vector3(0, h - 0.07f, FrontZ), new Vector3(0.3f, 0.04f, 0.01f), Mats.Get(Palette.Accent, Palette.Accent * 1.2f, 0.5f), false);
        }

        public static float SlotY(int slot) => SlotBaseY + slot * SlotPitch;

        /// <summary>Rebuilds the rack's empty-slot zones and device views from the state.</summary>
        public void RefreshDevices()
        {
            if (_def == null || _def.kind != FurnitureKind.ServerRack) return;
            foreach (var g in _slotObjects) if (g != null) Destroy(g);
            _slotObjects.Clear();
            foreach (var dv in _devices) if (dv != null) { dv.Detach(); Destroy(dv.gameObject); }
            _devices.Clear();

            var sim = GameRoot.Instance?.Sim;
            if (sim == null) return;
            for (int s = 0; s < Slots; s++)
            {
                var dev = sim.DeviceInRack(uid, s);
                if (dev != null)
                {
                    var def = sim.Content.Device(dev.defId);
                    if (def != null) _devices.Add(DeviceView.Create(dev, def, transform, SlotY(s)));
                    continue;
                }
                var zone = new GameObject($"Slot {s + 1}");
                zone.transform.SetParent(transform, false);
                zone.transform.localPosition = new Vector3(0, SlotY(s) + DeviceHeight / 2, FrontZ - 0.08f);
                var c = zone.AddComponent<BoxCollider>();
                c.isTrigger = true;
                c.size = new Vector3(0.54f, DeviceHeight, 0.2f);
                var slot = zone.AddComponent<RackSlotView>();
                slot.rackUid = uid;
                slot.slot = s;
                _slotObjects.Add(zone);
            }
        }

        public void RefreshStatus()
        {
            foreach (var dv in _devices) if (dv != null) dv.RefreshStatus();
        }

        public void Pop() => StartCoroutine(Ease.Tween(0.35f, k => transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1f, k), Ease.OutBack));

        /// <summary>Unregisters anchors, stations and ports before the view is destroyed.</summary>
        public void Detach()
        {
            var world = WorldController.Instance;
            if (world != null)
            {
                if (_anchor != null) world.UnregisterAnchor(_anchor);
                if (_station != null) world.UnregisterStation(_station);
            }
            foreach (var dv in _devices) if (dv != null) dv.Detach();
        }
    }
}
