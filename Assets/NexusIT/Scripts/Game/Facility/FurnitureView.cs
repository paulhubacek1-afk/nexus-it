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
            else if (def.kind == FurnitureKind.Cooling) { if (def.coolingWatts >= 1000) v.BuildAirCon(); else v.BuildFan(); }
            else if (def.kind == FurnitureKind.RobotDock) v.BuildDock();
            else if (def.kind == FurnitureKind.DevDesk) v.BuildDevDesk();
            else if (def.kind == FurnitureKind.GpuCluster) v.BuildGpu();
            else v.BuildRack();
            return v;
        }

        public override string Title => _def != null ? _def.name : "Möbel";

        public override string Subtitle => _def == null ? null
            : _def.kind == FurnitureKind.Workbench ? $"Reparaturplatz {(_anchor != null ? _anchor.index + 1 : 0)}"
            : _def.kind == FurnitureKind.Cooling ? CoolingStatus()
            : _def.kind == FurnitureKind.RobotDock ? RobotController.StatusText()
            : _def.kind == FurnitureKind.DevDesk ? DeskStatus()
            : _def.kind == FurnitureKind.GpuCluster ? GpuStatus()
            : "Server-Rack · Geräte an freien Einschüben einbauen";

        string DeskStatus()
        {
            var sim = GameRoot.Instance?.Sim;
            if (sim == null) return null;
            foreach (var e in sim.State.employees)
                if (e.role == EmployeeRole.Developer && sim.DeveloperDesk(e)?.uid == uid) return $"{e.name} · {Simulation.StatusText(e)}";
            return "Frei · Entwickler im Terminal (Personal) einstellen";
        }

        string GpuStatus()
        {
            var sim = GameRoot.Instance?.Sim;
            if (sim == null) return null;
            var sw = sim.State.software;
            var r = sim.NextResearch;
            if (sim.ResearchPerHour == 0) return "Kein Strom oder Notabschaltung – rechnet nicht";
            return sw.researching && r != null ? $"Forscht: {r.name} ({sw.researchPoints:0}/{r.points})" : $"Bereit · {Balance.GpuPointsPerHour} Punkte/h · KI-Labor im Terminal (Software)";
        }

        string CoolingStatus()
        {
            var sim = GameRoot.Instance?.Sim;
            if (sim == null) return null;
            return sim.State.facility.breakerTripped ? "Kein Strom – kühlt nicht"
                : $"Kühlt {_def.coolingWatts} W · braucht {_def.watts} W · Raum {sim.State.facility.roomTempC:0.0} °C";
        }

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

        void BuildFan()
        {
            var plastic = Mats.Get(new Color(0.86f, 0.87f, 0.88f), 0.4f);
            var grey = Mats.Get(Palette.Shadow * 1.8f, 0.4f);
            Prim.Cylinder(transform, "Foot", new Vector3(0, 0.02f, 0), new Vector3(0.42f, 0.02f, 0.42f), grey);
            Prim.Cylinder(transform, "Pole", new Vector3(0, 0.6f, 0), new Vector3(0.05f, 0.58f, 0.05f), plastic, false);
            var head = new GameObject("Head").transform;
            head.SetParent(transform, false);
            head.localPosition = new Vector3(0, 1.22f, 0.02f);
            Prim.Box(head, "Motor", new Vector3(0, 0, -0.1f), new Vector3(0.14f, 0.14f, 0.16f), plastic, false);
            var cage = Mats.Get(new Color(0.75f, 0.77f, 0.8f), 0.6f);
            for (int i = 0; i < 6; i++)
            {
                var ring = Prim.Box(head, "Grille", new Vector3(0, 0, 0.03f), new Vector3(0.56f, 0.012f, 0.012f), cage, false);
                ring.transform.localRotation = Quaternion.Euler(0, 0, i * 30f);
            }
            Prim.Cylinder(head, "Rim", new Vector3(0, 0, 0f), new Vector3(0.58f, 0.01f, 0.58f), cage, false).transform.localRotation = Quaternion.Euler(90, 0, 0);
            var rotor = new GameObject("Rotor").transform;
            rotor.SetParent(head, false);
            rotor.localPosition = new Vector3(0, 0, -0.01f);
            var blade = Mats.Get(new Color(0.35f, 0.7f, 0.95f), 0.5f);
            for (int i = 0; i < 3; i++)
            {
                var b = Prim.Box(rotor, "Blade", new Vector3(0, 0.12f, 0), new Vector3(0.12f, 0.22f, 0.01f), blade, false);
                var pivot = new GameObject("BladePivot").transform;
                pivot.SetParent(rotor, false);
                pivot.localRotation = Quaternion.Euler(0, 0, i * 120f);
                b.transform.SetParent(pivot, false);
            }
            Prim.Sphere(rotor, "Hub", Vector3.zero, new Vector3(0.07f, 0.07f, 0.05f), plastic);
            var spin = rotor.gameObject.AddComponent<Spinner>();
            spin.degreesPerSecond = 900f;
            spin.axis = Vector3.forward;
            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.8f, 0);
            col.size = new Vector3(0.6f, 1.6f, 0.4f);
        }

        void BuildAirCon()
        {
            var body = Mats.Get(new Color(0.93f, 0.94f, 0.95f), 0.45f);
            var dark = Mats.Get(Palette.Shadow * 1.5f, 0.3f);
            Prim.Box(transform, "Body", new Vector3(0, 0.88f, -0.05f), new Vector3(0.6f, 1.76f, 0.4f), body);
            for (int i = 0; i < 9; i++)
                Prim.Box(transform, "Vent", new Vector3(0, 1.25f + i * 0.045f, 0.152f), new Vector3(0.5f, 0.012f, 0.01f), dark, false);
            for (int i = 0; i < 6; i++)
                Prim.Box(transform, "Intake", new Vector3(0, 0.18f + i * 0.05f, 0.152f), new Vector3(0.5f, 0.015f, 0.01f), dark, false);
            Prim.Box(transform, "Panel", new Vector3(0, 0.92f, 0.151f), new Vector3(0.3f, 0.16f, 0.01f), Mats.Get(new Color(0.04f, 0.06f, 0.08f), 0.8f), false);
            var textGo = new GameObject("Display");
            textGo.transform.SetParent(transform, false);
            textGo.transform.localPosition = new Vector3(0, 0.92f, 0.158f);
            textGo.transform.localRotation = Quaternion.Euler(0, 180, 0);
            var text = textGo.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(0.28f, 0.14f);
            text.fontSize = 0.7f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(0.4f, 0.9f, 1f);
            text.text = "--";
            var disp = gameObject.AddComponent<TempDisplay>();
            disp.text = text;
            Prim.Box(transform, "Brand", new Vector3(0, 1.66f, 0.152f), new Vector3(0.18f, 0.03f, 0.01f), Mats.Get(Palette.Accent, Palette.Accent, 0.5f), false);
            Fx.CreateCold(transform, new Vector3(0, 1.45f, 0.2f));
        }

        void BuildDock()
        {
            var steel = Mats.Get(Palette.Metal * 0.9f, 0.45f);
            Prim.Box(transform, "Plate", new Vector3(0, 0.02f, 0.05f), new Vector3(0.8f, 0.04f, 0.8f), Mats.Get(new Color(0.18f, 0.2f, 0.22f), 0.3f));
            Prim.Box(transform, "Stripe", new Vector3(0, 0.042f, 0.42f), new Vector3(0.8f, 0.004f, 0.06f), Mats.Get(Palette.Warning * 0.9f, 0.3f), false);
            Prim.Box(transform, "Pillar", new Vector3(0, 0.45f, -0.36f), new Vector3(0.36f, 0.9f, 0.08f), steel);
            Prim.Box(transform, "Contacts", new Vector3(0, 0.25f, -0.31f), new Vector3(0.2f, 0.05f, 0.03f), Mats.Get(new Color(0.85f, 0.65f, 0.2f), 0.7f), false);
            Prim.Box(transform, "Led", new Vector3(0, 0.8f, -0.315f), new Vector3(0.18f, 0.03f, 0.01f), Mats.Get(Palette.Money, Palette.Money * 2.5f, 0.5f), false);
        }

        void BuildDevDesk()
        {
            var wood = Mats.Get(new Color(0.78f, 0.72f, 0.62f), 0.3f);
            var steel = Mats.Get(Palette.Metal * 0.8f, 0.45f);
            var plastic = Mats.Get(Palette.Shadow * 1.5f, 0.4f);
            Prim.Box(transform, "Top", new Vector3(0, 0.74f, -0.1f), new Vector3(0.95f, 0.04f, 0.62f), wood);
            foreach (var x in new[] { -0.44f, 0.44f })
                Prim.Box(transform, "Leg", new Vector3(x, 0.36f, -0.1f), new Vector3(0.04f, 0.72f, 0.56f), steel, false);
            var screens = new List<TextMeshPro>();
            foreach (var x in new[] { -0.22f, 0.22f })
            {
                var mon = new GameObject("Monitor").transform;
                mon.SetParent(transform, false);
                mon.localPosition = new Vector3(x, 0.76f, -0.3f);
                mon.localRotation = Quaternion.Euler(0, x < 0 ? 12f : -12f, 0);
                Prim.Box(mon, "Foot", new Vector3(0, 0.01f, 0), new Vector3(0.16f, 0.02f, 0.12f), plastic, false);
                Prim.Box(mon, "Stand", new Vector3(0, 0.12f, -0.02f), new Vector3(0.04f, 0.22f, 0.03f), plastic, false);
                Prim.Box(mon, "Bezel", new Vector3(0, 0.33f, 0), new Vector3(0.42f, 0.26f, 0.025f), plastic, false);
                Prim.Box(mon, "Screen", new Vector3(0, 0.33f, 0.0135f), new Vector3(0.39f, 0.23f, 0.002f), Mats.Get(new Color(0.02f, 0.04f, 0.05f), Palette.Accent * 0.04f, 0.8f), false);
                var tg = new GameObject("Code");
                tg.transform.SetParent(mon, false);
                tg.transform.localPosition = new Vector3(0, 0.33f, 0.016f);
                tg.transform.localRotation = Quaternion.Euler(0, 180, 0);
                var t = tg.AddComponent<TextMeshPro>();
                t.rectTransform.sizeDelta = new Vector2(0.37f, 0.21f);
                t.fontSize = 0.16f;
                t.alignment = TextAlignmentOptions.TopLeft;
                t.color = new Color(0.45f, 0.95f, 0.6f);
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.overflowMode = TextOverflowModes.Truncate;
                screens.Add(t);
            }
            Prim.Box(transform, "Keyboard", new Vector3(0, 0.765f, 0.05f), new Vector3(0.4f, 0.015f, 0.13f), plastic, false);
            Prim.Box(transform, "Mouse", new Vector3(0.3f, 0.765f, 0.06f), new Vector3(0.05f, 0.02f, 0.08f), plastic, false);
            Prim.Cylinder(transform, "Mug", new Vector3(-0.36f, 0.8f, 0.02f), new Vector3(0.07f, 0.05f, 0.07f), Mats.Get(Palette.Accent * 0.8f, 0.5f), false);
            Prim.Box(transform, "Mat", new Vector3(0, 0.003f, 0.45f), new Vector3(0.7f, 0.006f, 0.5f), Mats.Get(new Color(0.2f, 0.24f, 0.28f), 0.2f), false);
            var code = gameObject.AddComponent<DevDeskScreens>();
            code.deskUid = uid;
            code.screens = screens.ToArray();
        }

        void BuildGpu()
        {
            var body = Mats.Get(new Color(0.08f, 0.08f, 0.1f), 0.55f);
            Prim.Box(transform, "Cabinet", new Vector3(0, 0.95f, -0.02f), new Vector3(0.7f, 1.9f, 0.76f), body);
            Prim.Box(transform, "Glass", new Vector3(0, 1.0f, 0.362f), new Vector3(0.6f, 1.6f, 0.01f), Mats.Get(new Color(0.12f, 0.14f, 0.18f), 0.95f), false);
            var glow = new Color(0.55f, 0.35f, 1f);
            for (int i = 0; i < 6; i++)
            {
                float y = 0.35f + i * 0.25f;
                Prim.Box(transform, "Gpu", new Vector3(0, y, 0.1f), new Vector3(0.56f, 0.12f, 0.5f), Mats.Get(new Color(0.18f, 0.19f, 0.22f), 0.5f), false);
                Prim.Box(transform, "GpuGlow", new Vector3(0, y + 0.062f, 0.35f), new Vector3(0.54f, 0.01f, 0.004f), Mats.Get(glow, glow * 2.2f, 0.5f), false);
                for (int f = 0; f < 3; f++)
                {
                    var fan = Prim.Cylinder(transform, "Fan", new Vector3(-0.18f + f * 0.18f, y, 0.355f), new Vector3(0.1f, 0.004f, 0.1f), Mats.Get(new Color(0.3f, 0.3f, 0.34f), 0.4f), false);
                    fan.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    var blade = Prim.Box(fan.transform, "Blade", Vector3.zero, new Vector3(0.9f, 1.2f, 0.18f), Mats.Get(new Color(0.5f, 0.5f, 0.55f), 0.4f), false);
                    var sp = fan.AddComponent<Spinner>();
                    sp.axis = Vector3.up;
                    sp.degreesPerSecond = 1400f + f * 120f + i * 40f;
                }
            }
            Prim.Box(transform, "Label", new Vector3(0, 1.84f, 0.362f), new Vector3(0.4f, 0.05f, 0.004f), Mats.Get(Palette.Accent, Palette.Accent * 1.5f, 0.5f), false);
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

        public Transform FirstFreeSlotTarget(Simulation sim)
        {
            foreach (var zone in _slotObjects)
            {
                if (zone == null || !zone.activeInHierarchy) continue;
                var slot = zone.GetComponent<RackSlotView>();
                if (slot != null && sim.DeviceInRack(uid, slot.slot) == null) return zone.transform;
            }
            return null;
        }

        public Transform DeviceTarget(int deviceId)
        {
            foreach (var device in _devices)
                if (device != null && device.uid == deviceId && device.isActiveAndEnabled) return device.transform;
            return null;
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
