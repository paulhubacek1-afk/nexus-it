using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// ART BIBLE — single source of every color in NEXUS IT.
    /// Style: "Heruntergekommene Garagen-Werkstatt: abgenutzter Beton und Holz in warmem Glühbirnenlicht,
    ///         Technik leuchtet in Nexus-Cyan, Probleme in Signal-Orange."
    /// Mood:  eine nackte, flackernde Glühbirne als Hauptlicht, kühles Tageslicht durch ein schmutziges Fenster;
    ///        Schatten bleiben bläulich, nie schwarz. Nach dem Umbau: helles, sauberes LED-Licht.
    /// </summary>
    public static class Palette
    {
        static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        public static readonly Color Floor = Hex("#4A4740");        // stained concrete
        public static readonly Color Wall = Hex("#6E6A5E");         // grimy cinder block
        public static readonly Color WallRenovated = Hex("#D9D4C7"); // fresh paint after the upgrade
        public static readonly Color Wood = Hex("#7A5A3A");         // old desk / bench wood
        public static readonly Color Metal = Hex("#5A6472");        // slate steel: racks, garage door
        public static readonly Color MetalDark = Hex("#2E343D");
        public static readonly Color Prop = Hex("#4E5A50");         // olive drab boxes, cabinets
        public static readonly Color Beige = Hex("#C9BFA5");        // old computer plastic
        public static readonly Color Shadow = Hex("#1C2026");       // void blue
        public static readonly Color Accent = Hex("#19D3F0");       // nexus cyan: tech, XP, interaction
        public static readonly Color Warning = Hex("#FF6A2B");      // signal orange: faults, debt
        public static readonly Color Money = Hex("#8BD36A");        // income green
        public static readonly Color Text = Hex("#E8E2D0");         // warm off-white text
        public static readonly Color TextDim = Hex("#9C9686");
        public static readonly Color Bulb = Hex("#FFD9A0");         // incandescent bulb light
        public static readonly Color Daylight = Hex("#BFD2E6");     // cool window light
        public static readonly Color Led = Hex("#F2F5FF");          // renovated LED panels

        public static readonly Color PanelBg = new Color(0.075f, 0.085f, 0.105f, 0.92f); // Shadow-ish, translucent
        public static readonly Color PanelLine = new Color(0.098f, 0.827f, 0.941f, 0.35f);

        public static Color PartColor(Core.PartType t)
        {
            switch (t)
            {
                case Core.PartType.Psu: return Hex("#3A3F46");
                case Core.PartType.Cpu: return Hex("#B8BCC4");
                case Core.PartType.Ram: return Hex("#2F6B4F");
                case Core.PartType.Cooler: return Hex("#8A9099");
                case Core.PartType.Gpu: return Hex("#24282E");
                case Core.PartType.Storage: return Hex("#6B7480");
                default: return Metal;
            }
        }

        public static string Rich(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
    }
}
