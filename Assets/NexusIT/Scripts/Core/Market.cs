namespace NexusIT.Core
{
    public enum RivalStyle { Discount, Quality, Global }

    /// <summary>A computer-controlled competitor (phase 8).</summary>
    public sealed class RivalDef
    {
        public string id, name, tagline, home, color;
        public RivalStyle style;
        public float startPower, maxPower;   // growth slows towards maxPower
        public int startReputation;
        public string softwareId;       // the product category it competes in
        public int softwareQuality;
        public string[] startCities;
    }

    /// <summary>A city where the company can open a branch (phase 8). Map position in degrees.</summary>
    public sealed class CityDef
    {
        public string id, name, country;
        public float lon, lat;
        public int minLevel, minReputation;
        public long openCents, dailyCostCents;
    }

    public static class MarketCatalog
    {
        public const string HomeName = "Wels";
        public const float HomeLon = 14.03f, HomeLat = 48.16f;

        public static readonly RivalDef[] Rivals =
        {
            new RivalDef { id = "rv_byte", name = "ByteWerk GmbH", tagline = "Billig, schnell, laut – lebt von Preisschlachten.", home = "wien",
                color = "#FF7A3D", style = RivalStyle.Discount, startPower = 45f, maxPower = 120f, startReputation = 45, softwareId = "sw_shop", softwareQuality = 55,
                startCities = new[] { "wien", "graz" } },
            new RivalDef { id = "rv_alpen", name = "Alpen Systems AG", tagline = "Teuer, gründlich, beliebt bei Ärzten und Ämtern.", home = "zuerich",
                color = "#8FD16A", style = RivalStyle.Quality, startPower = 60f, maxPower = 140f, startReputation = 72, softwareId = "sw_praxis", softwareQuality = 74,
                startCities = new[] { "zuerich", "muenchen" } },
            new RivalDef { id = "rv_nova", name = "Novacore International", tagline = "Internationaler Konzern mit Niederlassungen in ganz Europa.", home = "london",
                color = "#C77DFF", style = RivalStyle.Global, startPower = 115f, maxPower = 230f, startReputation = 62, softwareId = "sw_pos", softwareQuality = 64,
                startCities = new[] { "london", "paris", "berlin", "amsterdam" } },
        };

        public static readonly CityDef[] Cities =
        {
            City("linz", "Linz", "Österreich", 14.29f, 48.31f, 8, 40, 6_000_00, 100_00),
            City("salzburg", "Salzburg", "Österreich", 13.05f, 47.80f, 8, 45, 8_000_00, 130_00),
            City("graz", "Graz", "Österreich", 15.44f, 47.07f, 9, 45, 7_000_00, 120_00),
            City("wien", "Wien", "Österreich", 16.37f, 48.21f, 9, 50, 12_000_00, 200_00),
            City("muenchen", "München", "Deutschland", 11.58f, 48.14f, 10, 55, 18_000_00, 300_00),
            City("prag", "Prag", "Tschechien", 14.42f, 50.08f, 10, 55, 14_000_00, 230_00),
            City("zuerich", "Zürich", "Schweiz", 8.54f, 47.37f, 11, 60, 25_000_00, 420_00),
            City("mailand", "Mailand", "Italien", 9.19f, 45.46f, 11, 60, 22_000_00, 370_00),
            City("berlin", "Berlin", "Deutschland", 13.40f, 52.52f, 12, 65, 30_000_00, 500_00),
            City("amsterdam", "Amsterdam", "Niederlande", 4.90f, 52.37f, 13, 70, 35_000_00, 580_00),
            City("paris", "Paris", "Frankreich", 2.35f, 48.86f, 14, 75, 40_000_00, 670_00),
            City("london", "London", "Vereinigtes Königreich", -0.13f, 51.51f, 15, 80, 50_000_00, 830_00),
        };

        static CityDef City(string id, string name, string country, float lon, float lat, int level, int rep, long open, long daily) =>
            new CityDef { id = id, name = name, country = country, lon = lon, lat = lat, minLevel = level, minReputation = rep, openCents = open, dailyCostCents = daily };

        public static readonly string[] TenderBuyers =
        {
            "Stadtwerke Talheim", "Klinikum Nordtal", "Landesamt für Bildung", "Universität Seeburg", "Bergbahnen Alpenblick",
            "Logistikpark Donau", "Gemeindeverband Mühlviertel", "Versicherung Hanse & Söhne", "Messe Südost", "Verkehrsverbund Traunland",
        };

        public static readonly string[] LocalFirms =
        {
            "PC-Doktor Steyr", "Netzwerk Nord", "Datenrettung Express", "WebStudio Blau", "Druckerprofi Huemer",
            "Kassenservice Ebner", "Funknetz Innviertel", "IT-Hilfe Vöcklabruck",
        };

        public static readonly string[] BidNames = { "Günstig", "Normal", "Premium" };
        public static readonly int[] BidPercents = { 85, 100, 115 };

        public static RivalDef Rival(string id)
        {
            foreach (var r in Rivals) if (r.id == id) return r;
            return null;
        }

        public static CityDef CityById(string id)
        {
            foreach (var c in Cities) if (c.id == id) return c;
            return null;
        }
    }
}
