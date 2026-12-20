using System.Collections.Generic;
using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>An empty rack slot: installs a server (E) or a switch (F) from the inventory.</summary>
    public class RackSlotView : Interactable
    {
        public int rackUid;
        public int slot;

        public override string Title => $"Rack-Einschub {slot + 1}";
        public override string Subtitle => "frei";

        public override void GetOptions(List<InteractOption> o)
        {
            var root = GameRoot.Instance;
            if (root?.Sim == null) return;
            Add(o, root, DeviceKind.Server, InteractKey.Primary, "Server");
            Add(o, root, DeviceKind.Switch, InteractKey.Secondary, "Switch");
        }

        void Add(List<InteractOption> o, GameRoot root, DeviceKind kind, InteractKey key, string what)
        {
            InventoryItem best = null;
            DeviceDef bestDef = null;
            foreach (var i in root.Sim.State.inventory)
            {
                if (i.kind != ItemKind.Device) continue;
                var def = root.Sim.Content.Device(i.defId);
                if (def == null || def.kind != kind) continue;
                if (bestDef == null || def.incomeCentsPerHour > bestDef.incomeCentsPerHour) { best = i; bestDef = def; }
            }
            if (best == null)
            {
                o.Add(InteractOption.Make(key, $"Kein {what} im Inventar (Terminal → Ausbau)", null, enabled: false));
                return;
            }
            int item = best.uid;
            o.Add(InteractOption.Make(key, $"{bestDef.name} einbauen", () =>
            {
                var r = root.Execute(Command.InstallDevice(rackUid, slot, item));
                if (r.ok) { Sfx.PlayAt(SfxId.Clunk, transform.position, 0.8f); Fx.Sparks(transform.position, new Color(0.4f, 0.85f, 1f), 10, 0.7f); }
            }, hold: 1f));
        }
    }
}
