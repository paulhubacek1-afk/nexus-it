using System.Collections.Generic;
using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// Mirrors the annex part of the simulation into the scene: placed furniture, rack devices, their ports and
    /// the patch cables. Views are rebuilt from the state; they never change it themselves.
    /// </summary>
    public class FacilityController : MonoBehaviour
    {
        public static FacilityController Instance { get; private set; }

        readonly Dictionary<int, FurnitureView> _furniture = new Dictionary<int, FurnitureView>();
        readonly Dictionary<(int, int), PortView> _ports = new Dictionary<(int, int), PortView>();
        readonly List<LineRenderer> _cables = new List<LineRenderer>();
        Transform _root;
        Material _cableMat;

        void Awake()
        {
            Instance = this;
            _root = new GameObject("Annex Furniture").transform;
            foreach (var p in FindObjectsByType<PortView>(FindObjectsInactive.Include, FindObjectsSortMode.None)) RegisterPort(p);
        }

        void OnEnable()
        {
            if (GameRoot.Instance != null) GameRoot.Instance.SimEvent += OnSimEvent;
        }

        void OnDisable()
        {
            if (GameRoot.Instance != null) GameRoot.Instance.SimEvent -= OnSimEvent;
        }

        public void RegisterPort(PortView p) => _ports[(p.deviceId, p.port)] = p;

        public void UnregisterPort(PortView p)
        {
            if (_ports.TryGetValue((p.deviceId, p.port), out var cur) && cur == p) _ports.Remove((p.deviceId, p.port));
        }

        public PortView Port(int device, int port) => _ports.TryGetValue((device, port), out var p) && p != null ? p : null;

        /// <summary>Called by WorldController before computers are placed, so PCs on placed workbenches find their anchor.</summary>
        public void Rebuild()
        {
            foreach (var v in _furniture.Values) if (v != null) { v.Detach(); DestroyImmediate(v.gameObject); }
            _furniture.Clear();
            var sim = GameRoot.Instance != null ? GameRoot.Instance.Sim : null;
            if (sim != null)
                foreach (var f in sim.State.facility.furniture) Spawn(f);
            RefreshCables();
        }

        void Spawn(PlacedFurniture f)
        {
            var sim = GameRoot.Instance.Sim;
            var def = sim.Content.Furniture(f.defId);
            if (def == null) return;
            var view = FurnitureView.Create(f, def, _root);
            _furniture[f.uid] = view;
            view.RefreshDevices();
        }

        void OnSimEvent(SimEvent e)
        {
            var sim = GameRoot.Instance.Sim;
            switch (e.type)
            {
                case SimEventType.FurnitureChanged:
                    if (e.amount > 0)
                    {
                        var f = sim.FurnitureByUid(e.id);
                        if (f != null) { Spawn(f); _furniture[f.uid].Pop(); }
                    }
                    else if (_furniture.TryGetValue(e.id, out var v))
                    {
                        _furniture.Remove(e.id);
                        if (v != null) { v.Detach(); Destroy(v.gameObject); }
                    }
                    RefreshCables();
                    break;
                case SimEventType.DevicesChanged:
                    foreach (var fv in _furniture.Values) if (fv != null) fv.RefreshDevices();
                    RefreshCables();
                    break;
                case SimEventType.CablesChanged:
                    RefreshCables();
                    break;
                case SimEventType.ServerStatus:
                case SimEventType.PowerChanged:
                case SimEventType.DataCenter:
                    foreach (var fv in _furniture.Values) if (fv != null) fv.RefreshStatus();
                    break;
            }
        }

        public Transform FirstServerSlotTarget(Simulation sim)
        {
            foreach (var furniture in sim.State.facility.furniture)
            {
                if (sim.Content.Furniture(furniture.defId)?.kind != FurnitureKind.ServerRack) continue;
                if (!_furniture.TryGetValue(furniture.uid, out var view) || view == null) continue;
                var target = view.FirstFreeSlotTarget(sim);
                if (target != null) return target;
            }
            return null;
        }

        public Transform ServerCableTarget(Simulation sim)
        {
            RackDevice server = null;
            foreach (var device in sim.State.facility.devices)
                if (sim.Content.Device(device.defId)?.kind == DeviceKind.Server) { server = device; break; }
            if (server == null || sim.State.facility.breakerTripped ||
                sim.State.company.moneyCents < Balance.CableCostCents) return null;
            if (server.failed || sim.State.facility.overheated)
                return _furniture.TryGetValue(server.rackUid, out var view) && view != null
                    ? view.DeviceTarget(server.uid) : null;

            var cables = CableController.Instance;
            if (cables != null && cables.HasPending)
            {
                if (cables.PendingDevice != server.uid) return FreePortTarget(sim, server.uid);
                var router = FreePortTarget(sim, Simulation.RouterDeviceId);
                if (router != null) return router;
                foreach (var d in sim.State.facility.devices)
                    if (d.online && sim.Content.Device(d.defId)?.kind == DeviceKind.Switch)
                    {
                        var port = FreePortTarget(sim, d.uid);
                        if (port != null) return port;
                    }
                return null;
            }

            // Once wired, the tutorial suggests checking the existing route; don't highlight an occupied port.
            for (int p = 0; p < sim.PortCount(server.uid); p++)
                if (sim.CableAt(server.uid, p) != null) return null;
            return FreePortTarget(sim, server.uid);
        }

        Transform FreePortTarget(Simulation sim, int device)
        {
            for (int p = 0; p < sim.PortCount(device); p++)
            {
                if (sim.CableAt(device, p) != null) continue;
                var port = Port(device, p);
                if (port != null && port.isActiveAndEnabled) return port.transform;
            }
            return null;
        }

        public void RefreshCables()
        {
            foreach (var c in _cables) if (c != null) Destroy(c.gameObject);
            _cables.Clear();
            var sim = GameRoot.Instance != null ? GameRoot.Instance.Sim : null;
            if (sim == null) return;
            if (_cableMat == null) _cableMat = Mats.Get(CableColor, CableColor * 0.25f, 0.4f);
            foreach (var c in sim.State.facility.cables)
            {
                var a = Port(c.deviceA, c.portA);
                var b = Port(c.deviceB, c.portB);
                if (a == null || b == null) continue;
                _cables.Add(CableLine("Cable", a.CablePoint, b.CablePoint, _cableMat, _root));
            }
        }

        public static readonly Color CableColor = new Color(0.16f, 0.55f, 0.95f);

        /// <summary>A sagging patch cable: leaves each port straight out, then hangs between them.</summary>
        public static LineRenderer CableLine(string name, Vector3 a, Vector3 b, Material mat, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.widthMultiplier = 0.014f;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SetCurve(lr, a, b);
            return lr;
        }

        public static void SetCurve(LineRenderer lr, Vector3 a, Vector3 b)
        {
            const int n = 16;
            float dist = Vector3.Distance(a, b);
            float sag = Mathf.Clamp(dist * 0.25f, 0.05f, 0.6f);
            lr.positionCount = n + 1;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                var p = Vector3.Lerp(a, b, t);
                p.y -= sag * 4f * t * (1f - t);
                lr.SetPosition(i, p);
            }
        }
    }
}
