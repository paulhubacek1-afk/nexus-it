using System.Collections.Generic;
using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>The annex circuit's fuse box: shows the load and switches a tripped breaker back on.</summary>
    public class FuseBoxView : Interactable
    {
        public Renderer lamp;
        bool? _lastTripped;

        public override string Title => "Sicherungskasten Serverraum";

        public override string Subtitle
        {
            get
            {
                var sim = GameRoot.Instance?.Sim;
                if (sim == null) return null;
                string state = sim.State.facility.breakerTripped ? $"<color={Palette.Rich(Palette.Warning)}>AUSGELÖST</color>" : "eingeschaltet";
                return $"Last {sim.PowerLoad} W von {sim.CircuitCapacity} W · {state}";
            }
        }

        public override void GetOptions(List<InteractOption> o)
        {
            var root = GameRoot.Instance;
            if (root?.Sim == null || !root.Sim.State.facility.breakerTripped) return;
            o.Add(InteractOption.Make(InteractKey.Primary, "Sicherung wieder einschalten", () =>
            {
                var r = root.Execute(Command.ResetBreaker(), quietSuccess: true);
                Sfx.PlayAt(r.ok ? SfxId.Clunk : SfxId.Error, transform.position, 0.9f);
            }, hold: 0.8f));
        }

        void Update()
        {
            var sim = GameRoot.Instance?.Sim;
            bool tripped = sim != null && sim.State.facility.breakerTripped;
            if (lamp == null || _lastTripped == tripped) return;
            _lastTripped = tripped;
            var c = tripped ? Palette.Warning : Palette.Money;
            lamp.sharedMaterial = Mats.Get(c, c * 2.5f, 0.5f);
        }
    }
}
