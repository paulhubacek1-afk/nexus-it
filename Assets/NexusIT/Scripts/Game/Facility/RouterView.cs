using System.Collections.Generic;
using NexusIT.Core;

namespace NexusIT.Game
{
    /// <summary>The building's fiber router on the annex wall. Its LAN ports are PortViews with device id 0.</summary>
    public class RouterView : Interactable
    {
        public override string Title => "Glasfaser-Router";
        public override string Subtitle => $"Internetanschluss · {Balance.RouterPorts} LAN-Ports – Switches und Server hier anschließen";
        public override void GetOptions(List<InteractOption> o) { }
    }
}
