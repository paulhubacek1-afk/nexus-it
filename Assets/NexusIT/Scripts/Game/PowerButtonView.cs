using System.Collections.Generic;
using NexusIT.Core;

namespace NexusIT.Game
{
    /// <summary>The PC's power button: runs the function test; the workbench monitor shows the boot result.</summary>
    public class PowerButtonView : Interactable
    {
        ComputerView _pc;

        public void Init(ComputerView pc) => _pc = pc;

        public override string Title => "Netzschalter";
        public override string Subtitle => _pc.State?.area == SpotArea.Workbench ? "Funktionstest – Ergebnis am Werkbank-Monitor" : "Nur auf der Werkbank angeschlossen";

        public override void GetOptions(List<InteractOption> o)
        {
            var st = _pc.State;
            if (st == null || st.area != SpotArea.Workbench) return;
            o.Add(InteractOption.Make(InteractKey.Primary, "Einschalten & testen", () =>
            {
                Sfx.PlayAt(SfxId.Boot, _pc.transform.position);
                var station = WorldController.Instance != null ? WorldController.Instance.StationFor(st.spot) : null;
                if (station != null) station.ShowBoot(() => GameRoot.Instance.Execute(Command.PowerTest(_pc.ComputerId), quietSuccess: true));
                else GameRoot.Instance.Execute(Command.PowerTest(_pc.ComputerId), quietSuccess: true);
            }));
        }
    }
}
