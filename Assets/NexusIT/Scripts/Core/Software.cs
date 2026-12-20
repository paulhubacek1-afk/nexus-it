using System.Collections.Generic;

namespace NexusIT.Core
{
    /// <summary>A software product the team can develop and sell (phase 7).</summary>
    public sealed class SoftwareDef
    {
        public string id, name, description;
        public int devPoints;           // work needed for version 1.0
        public long costCents;          // licences, tools, marketing at the start
        public long baseDailyCents;     // daily sales at 100 % quality right after release
        public int minLevel;
        public bool antiCheat;          // NEXUS Guard: earns from studio licences, not shop sales
    }

    /// <summary>A research step in the AI lab (phase 7). Done strictly in order.</summary>
    public sealed class ResearchDef
    {
        public string id, name, description;
        public int points;
        public long costCents;
    }

    public static class SoftwareCatalog
    {
        public const string Guard = "sw_guard";
        public const string NexusAi = "sw_ai";

        public static readonly SoftwareDef[] Products =
        {
            new SoftwareDef { id = "sw_pos", name = "Kassensystem 'KassaPlus'", devPoints = 240, costCents = 500_00, baseDailyCents = 90_00, minLevel = 6,
                description = "Kassensoftware für Bäckereien und kleine Läden. Schnell gebaut, solide Einnahmen." },
            new SoftwareDef { id = "sw_praxis", name = "Praxisverwaltung 'MediDesk'", devPoints = 480, costCents = 1_200_00, baseDailyCents = 170_00, minLevel = 7,
                description = "Termine, Abrechnung und Kartei für Arztpraxen. Mehr Arbeit, treue Kunden." },
            new SoftwareDef { id = "sw_shop", name = "Shop-Baukasten 'ShopWerk'", devPoints = 800, costCents = 2_500_00, baseDailyCents = 300_00, minLevel = 8,
                description = "Online-Shops zum Zusammenklicken. Großes Projekt, großer Markt." },
            new SoftwareDef { id = Guard, name = "NEXUS Guard (Anti-Cheat)", devPoints = 600, costCents = 3_000_00, baseDailyCents = 0, minLevel = 8, antiCheat = true,
                description = "Anti-Cheat für Spielestudios. Prüft Spielserver-Daten auf unmögliche Werte – keine Überwachung der Spieler-PCs. " +
                              "Kein Anti-Cheat erkennt alles: Cheat-Entwickler passen sich laufend an." },
        };

        /// <summary>Released by the last AI research step, not developed by the team.</summary>
        public static readonly SoftwareDef AiProduct = new SoftwareDef
        {
            id = NexusAi, name = "NEXUS AI Assistent", devPoints = 0, costCents = 0, baseDailyCents = 1_500_00, minLevel = 0,
            description = "Ein KI-Assistent für Firmen – das Ergebnis deines KI-Labors.",
        };

        public static SoftwareDef Get(string id)
        {
            if (id == NexusAi) return AiProduct;
            foreach (var p in Products) if (p.id == id) return p;
            return null;
        }

        public const string AiDiagnosis = "ai_diag", AiSupport = "ai_support", AiCooling = "ai_cooling", AiGuard = "ai_guard", AiNexus = "ai_nexus";

        public static readonly ResearchDef[] Research =
        {
            new ResearchDef { id = AiDiagnosis, name = "Automatische Fehlerdiagnose", points = 300, costCents = 2_000_00,
                description = "Techniker reparieren 15 % schneller." },
            new ResearchDef { id = AiSupport, name = "KI-Kundenservice", points = 500, costCents = 3_000_00,
                description = "Ein Chatbot nimmt Anfragen an: mehr Kunden, ein Angebot mehr gleichzeitig." },
            new ResearchDef { id = AiCooling, name = "Intelligente Kühlung", points = 700, costCents = 4_000_00,
                description = "Die KI steuert Lüfter und Klima: 25 % mehr Kühlleistung." },
            new ResearchDef { id = AiGuard, name = "Cheat-Erkennung per KI", points = 900, costCents = 5_000_00,
                description = "NEXUS Guard: höhere mögliche Erkennungsrate, Cheats veralten langsamer. Fehlalarme bleiben möglich." },
            new ResearchDef { id = AiNexus, name = "NEXUS AI", points = 1_500, costCents = 10_000_00,
                description = "Das eigene KI-Produkt. Bringt dauerhaft hohe Einnahmen – das Ziel deines Technologie-Imperiums." },
        };

        public static ResearchDef GetResearch(string id)
        {
            foreach (var r in Research) if (r.id == id) return r;
            return null;
        }

        public static readonly string[] Studios =
        {
            "Pixelforge Games", "Alpenrausch Studios", "Nordlicht Interactive", "Blockwerk", "Rasterbande",
            "Fernweh Games", "Kristall Software", "Donauwelle Entertainment", "Funkenflug", "Steinbock Studios",
        };

        public static readonly string[] StrictnessNames = { "Mild", "Ausgewogen", "Streng" };
    }
}
