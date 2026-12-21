using System.Collections.Generic;
using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>A place where a computer can stand (intake shelf, workbench, pickup shelf). Its trigger accepts a carried PC.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public class SpotAnchor : Interactable
    {
        public SpotArea area;
        public int index;

        void Reset()
        {
            var c = GetComponent<BoxCollider>();
            c.isTrigger = true;
            c.size = new Vector3(0.5f, 0.5f, 0.6f);
            c.center = new Vector3(0, 0.25f, 0);
        }

        public override string Title
        {
            get
            {
                switch (area)
                {
                    case SpotArea.Intake: return "Eingangsregal";
                    case SpotArea.Workbench: return index == 0 ? "Werkbank" : $"Werkbank {index + 1}";
                    case SpotArea.Pickup: return "Abholregal";
                    default: return "Ablage";
                }
            }
        }

        public override string Subtitle => area == SpotArea.Pickup ? "Reparierte Geräte hier abstellen – der Kunde holt sie ab und zahlt" : null;

        public override void GetOptions(List<InteractOption> o)
        {
            var root = GameRoot.Instance;
            if (root?.Sim == null) return;
            ComputerState carried = null;
            foreach (var c in root.Sim.State.computers)
                if (c.area == SpotArea.Carried && c.carriedBy == root.LocalPlayerId) { carried = c; break; }
            if (carried == null) return;

            var sim = root.Sim;
            string blocked = sim.State.ComputerAt(area, index) != null ? "Platz belegt" :
                area == SpotArea.Workbench && sim.State.BenchOwner(index) is EmployeeState owner ? $"Werkbank von {owner.name}" :
                area == SpotArea.Pickup && !sim.ReadyForPickup(carried) ? "Zuerst Funktionstest bestehen" : null;
            string label = area == SpotArea.Pickup ? "Zur Abholung abstellen" : "Hier abstellen";
            o.Add(InteractOption.Make(InteractKey.Primary, blocked ?? label, () =>
            {
                var r = root.Execute(Command.Place(carried.id, area, index), quietSuccess: true);
                if (r.ok) Sfx.PlayAt(SfxId.Clunk, transform.position, 0.8f);
            }, enabled: blocked == null));
        }
    }
}
