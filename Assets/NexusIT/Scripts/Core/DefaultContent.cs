using System.Collections.Generic;

namespace NexusIT.Core
{
    /// <summary>Baseline content for the garage phase. The Unity ContentDatabaseAsset is seeded from this.</summary>
    public static class DefaultContent
    {
        static PartDef P(string id, string name, PartType type, int tier, long euro, long scrapEuro) =>
            new PartDef { id = id, name = name, type = type, tier = tier, priceCents = euro * 100, scrapCents = scrapEuro * 100 };

        public static ContentDatabase Build()
        {
            var c = new ContentDatabase();
            c.parts.AddRange(new[]
            {
                P("psu_300", "Netzteil 300 W Basic", PartType.Psu, 1, 25, 3),
                P("psu_500", "Netzteil 500 W Bronze", PartType.Psu, 2, 55, 5),
                P("cpu_t1", "CPU Core 2 Duo (Sockel 775)", PartType.Cpu, 1, 30, 4),
                P("cpu_t2", "CPU Core i5-4570 (Sockel 1150)", PartType.Cpu, 2, 70, 8),
                P("cpu_t3", "CPU Ryzen 5 3600 (AM4)", PartType.Cpu, 3, 120, 12),
                P("ram_t1", "RAM DDR2 2 GB", PartType.Ram, 1, 12, 2),
                P("ram_t2", "RAM DDR3 8 GB", PartType.Ram, 2, 28, 3),
                P("ram_t3", "RAM DDR4 16 GB", PartType.Ram, 3, 55, 5),
                P("cool_basic", "Boxed-Kühler", PartType.Cooler, 1, 12, 1),
                P("cool_tower", "Tower-Kühler 120 mm", PartType.Cooler, 2, 35, 3),
                P("gpu_t1", "Grafikkarte GT 210", PartType.Gpu, 1, 25, 3),
                P("gpu_t2", "Grafikkarte GTX 960", PartType.Gpu, 2, 80, 9),
                P("gpu_t3", "Grafikkarte RX 6600", PartType.Gpu, 3, 190, 18),
                P("hdd_250", "HDD 250 GB", PartType.Storage, 1, 18, 2),
                P("ssd_500", "SSD 500 GB", PartType.Storage, 2, 45, 4),
            });

            c.tools.AddRange(new[]
            {
                new ToolDef { id = "tool_screwdriver", name = "Schraubendreher-Set", kind = ToolKind.Screwdriver, priceCents = 1500,
                    description = "Zum Öffnen von Gehäusen und Tauschen von Teilen." },
                new ToolDef { id = "tool_diag", name = "Diagnose-Stick", kind = ToolKind.DiagnosticStick, priceCents = 3000,
                    description = "Prüft alle Komponenten und das Betriebssystem." },
                new ToolDef { id = "tool_install_usb", name = "Installations-USB", kind = ToolKind.InstallUsb, priceCents = 2000,
                    description = "Installiert das Betriebssystem neu (benötigt intakte Festplatte)." },
                new ToolDef { id = "tool_av_usb", name = "Antivirus-USB", kind = ToolKind.AntivirusUsb, priceCents = 4000,
                    description = "Entfernt Schadsoftware ohne Neuinstallation." },
            });

            c.models.Add(Model("pc_office_old", "Büro-PC 'Medion' (2008)", 1, 1, "psu_300", "cpu_t1", "ram_t1", "cool_basic", "gpu_t1", "hdd_250"));
            c.models.Add(Model("pc_family", "Familien-PC 'Aldi Spezial'", 2, 1, "psu_300", "cpu_t2", "ram_t2", "cool_basic", "gpu_t1", "hdd_250"));
            c.models.Add(Model("pc_gamer_old", "Gaming-PC 'Midnight'", 2, 2, "psu_500", "cpu_t2", "ram_t2", "cool_tower", "gpu_t2", "ssd_500"));
            c.models.Add(Model("pc_gamer_new", "Gaming-PC 'Vortex'", 3, 3, "psu_500", "cpu_t3", "ram_t3", "cool_tower", "gpu_t3", "ssd_500"));

            c.furniture.AddRange(new[]
            {
                new FurnitureDef { id = "furn_workbench", name = "Werkbank", kind = FurnitureKind.Workbench, sizeX = 2, sizeZ = 1, priceCents = 600_00, minLevel = 3,
                    description = "Ein weiterer Reparaturplatz mit Diagnose-Monitor. Mehr Werkbänke = mehr Geräte gleichzeitig." },
                new FurnitureDef { id = "furn_rack", name = "Server-Rack (4 Einschübe)", kind = FurnitureKind.ServerRack, sizeX = 1, sizeZ = 1, priceCents = 450_00, minLevel = 3,
                    description = "Nimmt bis zu vier Switches oder Server auf." },
                new FurnitureDef { id = "furn_fan", name = "Standventilator", kind = FurnitureKind.Cooling, sizeX = 1, sizeZ = 1, priceCents = 150_00, minLevel = 3,
                    watts = 50, coolingWatts = 500, description = "Bewegt warme Luft weg von den Racks. Kühlt etwa 500 W Abwärme." },
                new FurnitureDef { id = "furn_ac", name = "Klimagerät", kind = FurnitureKind.Cooling, sizeX = 1, sizeZ = 1, priceCents = 1_800_00, minLevel = 5,
                    watts = 450, coolingWatts = 2_200, description = "Echte Kühlung für einen Serverraum: etwa 2.200 W Abwärme. Braucht selbst Strom." },
                new FurnitureDef { id = "furn_devdesk", name = "Entwickler-Arbeitsplatz", kind = FurnitureKind.DevDesk, sizeX = 1, sizeZ = 1, priceCents = 900_00, minLevel = 6,
                    watts = 150, description = "Schreibtisch mit zwei Monitoren. Jeder Entwickler braucht einen." },
                new FurnitureDef { id = "furn_gpu", name = "GPU-Cluster (KI-Labor)", kind = FurnitureKind.GpuCluster, sizeX = 1, sizeZ = 1, priceCents = 9_000_00, minLevel = 9,
                    watts = 1_100, description = "Rechenleistung für das KI-Labor: 12 Forschungspunkte pro Stunde. Sehr heiß – Kühlung einplanen." },
                new FurnitureDef { id = "furn_robot", name = "Wartungsroboter mit Ladestation", kind = FurnitureKind.RobotDock, sizeX = 1, sizeZ = 1, priceCents = 3_500_00, minLevel = 6,
                    watts = 60, description = "Fährt selbstständig zu defekten oder verschlissenen Servern und repariert sie – zum halben Teilepreis." },
            });

            c.devices.AddRange(new[]
            {
                new DeviceDef { id = "dev_switch8", name = "Switch 8-Port", kind = DeviceKind.Switch, ports = 8, watts = 15, priceCents = 120_00, minLevel = 3,
                    description = "Verteilt den Internetanschluss auf mehrere Server." },
                new DeviceDef { id = "dev_srv_basic", name = "Server 1HE 'Basis'", kind = DeviceKind.Server, ports = 1, watts = 220, priceCents = 900_00,
                    incomeCentsPerHour = 4_50, minLevel = 3, description = "Webhosting für kleine Firmen. Zahlt nur, solange er online ist." },
                new DeviceDef { id = "dev_srv_pro", name = "Server 2HE 'Pro'", kind = DeviceKind.Server, ports = 1, watts = 480, priceCents = 2_400_00,
                    incomeCentsPerHour = 11_00, minLevel = 5, description = "Mehr Leistung für Online-Shops. Braucht viel Strom." },
            });

            c.customerNames.AddRange(new[]
            {
                "Frau Huber", "Herr Gruber", "Familie Wagner", "Bäckerei Steiner", "Herr Pichler", "Frau Moser",
                "Fahrschule Lang", "Herr Berger", "Frau Hofer", "Tischlerei Eder", "Student Leitner", "Oma Fuchs",
            });
            return c;
        }

        static ComputerModel Model(string id, string name, int tier, int minLevel, params string[] parts) =>
            new ComputerModel { id = id, name = name, boardTier = tier, minCompanyLevel = minLevel, partIds = new List<string>(parts) };
    }
}
