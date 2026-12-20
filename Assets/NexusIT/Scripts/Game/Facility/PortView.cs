using System.Collections.Generic;
using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>An RJ45 port on a router, switch or server. Plug a patch cable in (E), pull it out (F).</summary>
    public class PortView : Interactable
    {
        public int deviceId;
        public int port;

        /// <summary>Where a cable leaves the port (slightly in front of it).</summary>
        public Vector3 CablePoint => transform.position + transform.forward * 0.015f;

        public static PortView Create(Transform parent, int deviceId, int port, Vector3 localPos)
        {
            var go = new GameObject($"Port {port + 1}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            Prim.Box(go.transform, "Socket", new Vector3(0, 0, 0.002f), new Vector3(0.032f, 0.026f, 0.008f), Mats.Get(new Color(0.08f, 0.09f, 0.1f), 0.3f), false);
            Prim.Box(go.transform, "Notch", new Vector3(0, -0.006f, 0.0065f), new Vector3(0.012f, 0.006f, 0.002f), Mats.Get(Palette.Shadow * 0.5f), false);
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.05f, 0.05f, 0.06f);
            col.center = new Vector3(0, 0, 0.03f);
            var p = go.AddComponent<PortView>();
            p.deviceId = deviceId;
            p.port = port;
            p.Register();
            return p;
        }

        void OnDestroy() => Unregister();

        public void Register()
        {
            if (FacilityController.Instance != null) FacilityController.Instance.RegisterPort(this);
        }

        public void Unregister()
        {
            if (FacilityController.Instance != null) FacilityController.Instance.UnregisterPort(this);
        }

        public override string Title
        {
            get
            {
                var sim = GameRoot.Instance?.Sim;
                return sim != null ? $"{sim.DeviceName(deviceId)} · Port {port + 1}" : "Netzwerk-Port";
            }
        }

        public override string Subtitle
        {
            get
            {
                var sim = GameRoot.Instance?.Sim;
                var c = sim?.CableAt(deviceId, port);
                if (c == null) return "frei";
                bool a = c.deviceA == deviceId && c.portA == port;
                int od = a ? c.deviceB : c.deviceA, op = a ? c.portB : c.portA;
                return $"verbunden mit {sim.DeviceName(od)} · Port {op + 1}";
            }
        }

        public override void GetOptions(List<InteractOption> o)
        {
            var root = GameRoot.Instance;
            var cables = CableController.Instance;
            if (root?.Sim == null || cables == null) return;
            bool occupied = root.Sim.CableAt(deviceId, port) != null;

            if (cables.HasPending)
            {
                if (cables.PendingDevice == deviceId && cables.PendingPort == port)
                {
                    o.Add(InteractOption.Make(InteractKey.Primary, "Kabel wieder abwickeln", cables.Cancel));
                    return;
                }
                if (cables.PendingDevice == deviceId)
                {
                    o.Add(InteractOption.Make(InteractKey.Primary, "Zweites Ende an ein anderes Gerät", null, enabled: false));
                    return;
                }
                o.Add(InteractOption.Make(InteractKey.Primary, occupied ? "Port belegt" : $"Kabel hier einstecken ({Money.Format(Balance.CableCostCents)})",
                    () => cables.Finish(deviceId, port, CablePoint), enabled: !occupied));
                return;
            }

            if (occupied)
                o.Add(InteractOption.Make(InteractKey.Secondary, "Kabel abziehen", () =>
                {
                    var r = root.Execute(Command.DisconnectCable(deviceId, port), quietSuccess: true);
                    if (r.ok) Sfx.PlayAt(SfxId.Click, transform.position, 0.8f);
                }));
            else
                o.Add(InteractOption.Make(InteractKey.Primary, "Patchkabel anstecken", () => cables.Begin(deviceId, port, this)));
        }
    }
}
