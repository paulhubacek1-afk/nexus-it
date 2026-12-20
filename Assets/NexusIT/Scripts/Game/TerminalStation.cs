using System.Collections.Generic;

namespace NexusIT.Game
{
    /// <summary>The old desk computer: job board, parts shop and company finances.</summary>
    public class TerminalStation : Interactable
    {
        public override string Title => "Alter Büro-PC";
        public override string Subtitle => "Aufträge · Teilehandel · Firma";

        public override void GetOptions(List<InteractOption> o)
        {
            o.Add(InteractOption.Make(InteractKey.Primary, "Computer benutzen", () =>
            {
                Sfx.Play(SfxId.Click);
                Sfx.Play(SfxId.Keys, 0.5f, 0.03f);
                if (TerminalUI.Instance != null) TerminalUI.Instance.Open();
            }));
        }
    }
}
