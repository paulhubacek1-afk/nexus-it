using System.Collections.Generic;
using NexusIT.Core;

namespace NexusIT.Game
{
    /// <summary>Scrap bin: defective parts from the inventory are sold to the scrap dealer.</summary>
    public class ScrapBin : Interactable
    {
        public override string Title => "Schrottkiste";

        public override string Subtitle
        {
            get
            {
                var sim = GameRoot.Instance?.Sim;
                if (sim == null) return null;
                int n = 0;
                foreach (var i in sim.State.inventory) if (i.kind == ItemKind.Part && i.KnownDefective) n++;
                return n == 0 ? "Keine defekten Teile im Inventar" : $"{n} defekte Teile im Inventar";
            }
        }

        public override void GetOptions(List<InteractOption> o)
        {
            var root = GameRoot.Instance;
            if (root?.Sim == null) return;
            o.Add(InteractOption.Make(InteractKey.Primary, "Defekte Teile verkaufen", () =>
            {
                var r = root.Execute(Command.SellScrap());
                if (r.ok) Sfx.Play(SfxId.Cash, 0.7f);
            }, hold: 0.5f));
        }
    }
}
