using System.Collections.Generic;
using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>A switch or server in a rack slot: status LED, front ports, removable.</summary>
    public class DeviceView : Interactable
    {
        public int uid;
        DeviceDef _def;
        Renderer _led, _act;
        bool _active;
        float _seed;
        readonly List<PortView> _ports = new List<PortView>();

        public static DeviceView Create(RackDevice d, DeviceDef def, Transform rack, float slotY)
        {
            var go = new GameObject(def.name);
            go.transform.SetParent(rack, false);
            go.transform.localPosition = new Vector3(0, slotY, 0);
            var v = go.AddComponent<DeviceView>();
            v.uid = d.uid;
            v._def = def;
            v.Build();
            v.RefreshStatus();
            return v;
        }

        void Build()
        {
            bool server = _def.kind == DeviceKind.Server;
            float h = FurnitureView.DeviceHeight * (server && _def.watts > 300 ? 1f : server ? 0.75f : 0.45f);
            var body = Mats.Get(server ? new Color(0.3f, 0.32f, 0.36f) : new Color(0.62f, 0.64f, 0.66f), 0.45f);
            float z = FurnitureView.FrontZ;
            Prim.Box(transform, "Chassis", new Vector3(0, h / 2, z - 0.3f), new Vector3(0.54f, h, 0.6f), body);
            Prim.Box(transform, "Bezel", new Vector3(0, h / 2, z - 0.005f), new Vector3(0.56f, h, 0.01f),
                Mats.Get(server ? new Color(0.2f, 0.22f, 0.25f) : new Color(0.75f, 0.77f, 0.78f), 0.5f), false);
            if (server)
            {
                for (int i = 0; i < 4; i++)
                    Prim.Box(transform, "Bay", new Vector3(-0.2f + i * 0.085f, h / 2, z + 0.001f), new Vector3(0.07f, h * 0.6f, 0.004f), Mats.Get(new Color(0.45f, 0.48f, 0.52f), 0.3f), false);
            }
            _led = Prim.Box(transform, "LED", new Vector3(-0.245f, h - 0.04f, z + 0.002f), new Vector3(0.018f, 0.018f, 0.006f), Mats.Get(Palette.TextDim), false).GetComponent<Renderer>();

            _act = Prim.Box(transform, "Activity", new Vector3(-0.22f, h - 0.04f, z + 0.002f), new Vector3(0.012f, 0.012f, 0.006f), Mats.Get(Palette.Shadow), false).GetComponent<Renderer>();
            _seed = uid * 1.37f;

            float y = server ? h / 2 : h / 2;
            for (int p = 0; p < _def.ports; p++)
            {
                float x = server ? 0.2f : 0.19f - p * 0.055f;   // seen from the front, local +x is left: port 1 sits leftmost
                _ports.Add(PortView.Create(transform, uid, p, new Vector3(x, y, z)));
            }
        }

        public override string Title => _def != null ? _def.name : "Gerät";

        public override string Subtitle
        {
            get
            {
                var sim = GameRoot.Instance?.Sim;
                var d = sim?.DeviceByUid(uid);
                if (d == null || _def == null) return null;
                string reason = sim.OfflineReason(d);
                string health = d.health < 99f || d.failed ? $" · Zustand <color={Palette.Rich(d.health < 60f ? Palette.Warning : Palette.TextDim)}>{d.health:0} %</color>" : "";
                if (_def.kind == DeviceKind.Switch)
                    return (reason == null ? $"Mit dem Router verbunden · {_def.ports} Ports · {_def.watts} W" : $"Nicht verbunden: {reason}") + health;
                return (reason == null
                    ? $"<color={Palette.Rich(Palette.Money)}>ONLINE</color> · Hosting {Money.Format(_def.incomeCentsPerHour)}/h · {_def.watts} W"
                    : $"<color={Palette.Rich(Palette.Warning)}>OFFLINE</color> – {reason}") + health;
            }
        }

        public override void GetOptions(List<InteractOption> o)
        {
            var root = GameRoot.Instance;
            if (root?.Sim == null) return;
            var d = root.Sim.DeviceByUid(uid);
            long cost = d != null ? root.Sim.ServiceCost(d) : 0;
            if (cost > 0)
            {
                string label = d.failed ? $"Reparieren ({Money.Format(cost)})" : $"Warten: {d.health:0} % → 100 % ({Money.Format(cost)})";
                o.Add(InteractOption.Make(InteractKey.Primary, label, () =>
                {
                    var r = root.Execute(Command.ServiceDevice(uid));
                    if (r.ok)
                    {
                        Sfx.PlayAt(SfxId.Screw, transform.position, 0.8f);
                        Fx.Sparks(transform.position + new Vector3(0, 0.1f, 0), new Color(1f, 0.8f, 0.4f), 14, 0.9f);
                    }
                }, hold: d.failed ? 2.0f : 1.0f));
            }
            o.Add(InteractOption.Make(InteractKey.Secondary, "Ausbauen (ins Inventar)", () =>
            {
                var r = root.Execute(Command.RemoveDevice(uid));
                if (r.ok) Sfx.PlayAt(SfxId.Clunk, transform.position, 0.7f);
            }, hold: 1.2f));
        }

        public void RefreshStatus()
        {
            var sim = GameRoot.Instance?.Sim;
            var d = sim?.DeviceByUid(uid);
            if (d == null || _led == null) return;
            Color c = sim.State.facility.breakerTripped ? Palette.Shadow : d.online ? Palette.Money : Palette.Warning;
            _led.sharedMaterial = Mats.Get(c, c * 2.5f, 0.5f);
            _active = d.online && !sim.State.facility.breakerTripped;
            _failed = d.failed;
            if (!_active && _act != null) _act.sharedMaterial = Mats.Get(Palette.Shadow);
        }

        bool _lit, _failed;
        float _nextSmoke;
        void Update()
        {
            if (_failed)
            {
                // Blinking fault LED and a wisp of smoke now and then.
                bool blink = Mathf.Repeat(Time.time * 2.5f, 1f) < 0.5f;
                var red = new Color(1f, 0.12f, 0.08f);
                if (_led != null) _led.sharedMaterial = blink ? Mats.Get(red, red * 3f, 0.5f) : Mats.Get(Palette.Shadow);
                if (Time.time > _nextSmoke)
                {
                    _nextSmoke = Time.time + Random.Range(2.5f, 5f);
                    Fx.Smoke(transform.TransformPoint(new Vector3(0, 0.15f, FurnitureView.FrontZ - 0.1f)));
                }
                return;
            }
            if (!_active || _act == null) return;
            // Network activity: irregular flicker, busier on servers.
            bool on = Mathf.PerlinNoise(Time.time * 9f, _seed) > 0.48f;
            if (on == _lit) return;
            _lit = on;
            var c = new Color(0.35f, 0.85f, 1f);
            _act.sharedMaterial = on ? Mats.Get(c, c * 3f, 0.5f) : Mats.Get(Palette.Shadow);
        }

        public void Detach()
        {
            foreach (var p in _ports) if (p != null) p.Unregister();
        }
    }
}
