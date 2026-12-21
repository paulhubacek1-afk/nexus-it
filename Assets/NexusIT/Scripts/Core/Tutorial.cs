using System.Linq;

namespace NexusIT.Core
{
    public enum TutorialAction
    {
        None, AcceptJob, Wait, PickUp, PlaceOnBench, Diagnose, OpenCase, RemovePart, BuyPart,
        InstallPart, BuyAntivirus, Scan, InstallOs, CloseCase, Test, PickUpRepaired, Deliver,
        PlaceRack, BuyServer, InstallServer, ConnectServer
    }

    /// <summary>A contextual instruction. The game replaces {E}/{F}/{R} with the player's bindings.</summary>
    public struct TutorialStep
    {
        public int index;
        public int count;
        public string title;
        public string text;
        public TutorialAction action;
        public int computerId;
        public PartType part;
        public string purchaseId;
        public bool Active => action != TutorialAction.None;
    }

    public static class Tutorial
    {
        public const int Steps = 5;

        public static TutorialStep Step(Simulation sim, int playerId = 0)
        {
            var s = sim.State;
            if (s.stats.jobsDelivered > 0 || s.company.bankrupt) return default;

            // Prefer a job this player can actually work on. A coworker or a technician may be busy elsewhere.
            ComputerState pc = null;
            int bestRank = int.MaxValue;
            foreach (var candidate in s.computers)
            {
                var job = s.Job(candidate.jobId);
                if (job?.status != JobStatus.Accepted && job?.status != JobStatus.Repaired) continue;
                int rank;
                switch (candidate.area)
                {
                    case SpotArea.Carried: rank = candidate.carriedBy == playerId ? 0 : 4; break;
                    case SpotArea.Workbench: rank = s.BenchOwner(candidate.spot) == null ? 1 : 3; break;
                    case SpotArea.Intake: rank = 2; break;
                    default: continue;
                }
                if (rank >= bestRank) continue;
                bestRank = rank;
                pc = candidate;
            }

            if (pc == null)
            {
                if (s.jobs.Any(j => j.status == JobStatus.Offered && j.introductory))
                    return Make(1, "Auftrag annehmen", "Schau den Büro-PC an und drück {E}. Wähl unter „Aufträge“ den markierten Einstiegsauftrag.", TutorialAction.AcceptJob);
                return s.jobs.Any(j => j.status == JobStatus.Offered)
                    ? Make(1, "Auftrag annehmen", "Schau den Büro-PC an und drück {E}. Wähl unter „Aufträge“ eine Anfrage aus.", TutorialAction.AcceptJob)
                    : Make(1, "Auf Auftrag warten", "Gerade ist kein Gerät verfügbar. Neue Aufträge erscheinen am Büro-PC unter „Aufträge“.", TutorialAction.Wait);
            }

            TutorialStep At(int index, string title, string text, TutorialAction action, PartType part = default, string purchase = null) =>
                Make(index, title, text, action, pc.id, part, purchase);

            bool ready = sim.ReadyForPickup(pc);
            if (pc.area == SpotArea.Carried)
            {
                if (pc.carriedBy != playerId)
                    return At(1, "Gerät unterwegs", pc.carriedBy < 0
                        ? "Das Gerät kommt zurück, sobald im Eingangsregal oder an einer Werkbank Platz frei ist."
                        : "Ein Mitspieler trägt das Gerät gerade.", TutorialAction.Wait);
                return ready
                    ? At(5, "Auftrag abgeben", "Schau einen freien Platz im Abholregal an und drück {E}. Der Kunde zahlt bei der Abgabe.", TutorialAction.Deliver)
                    : At(2, "Zur Werkbank", "Schau eine freie Werkbank an und drück {E}, um den PC abzustellen.", TutorialAction.PlaceOnBench);
            }

            if (pc.area == SpotArea.Intake)
                return At(ready ? 5 : 2, ready ? "Zur Abgabe abholen" : "Gerät abholen",
                    "Schau den PC im Eingangsregal an und drück {E}, um ihn aufzuheben.", TutorialAction.PickUp);
            if (s.BenchOwner(pc.spot) is EmployeeState worker)
                return At(3, "Reparatur läuft", $"{worker.name} bearbeitet das Gerät an dieser Werkbank.", TutorialAction.Wait);
            if (ready)
                return At(5, "Auftrag abgeben", "Schau das PC-Gehäuse an und drück {R}. Trag den PC zum Abholregal.", TutorialAction.PickUpRepaired);
            if (!pc.osDiagnosed && !pc.parts.Any(p => p.diagnosed))
                return At(2, "Fehler finden", "Schau das PC-Gehäuse an und halte {F}. Der Monitor zeigt defekte Teile und Softwarefehler.", TutorialAction.Diagnose);

            var broken = pc.parts.FirstOrDefault(p => !p.IsEmpty && p.defective && p.diagnosed);
            var empty = pc.parts.FirstOrDefault(p => p.IsEmpty && p.slot != PartType.Cooler);
            if (empty == null && pc.Slot(PartType.Cooler) is InstalledPart cooler && cooler.IsEmpty) empty = cooler;

            if ((broken != null || empty != null) && !pc.caseOpen)
                return At(3, "Gehäuse öffnen", "Schau das PC-Gehäuse an und halte {E}, um die Seitenwand abzunehmen.", TutorialAction.OpenCase);
            if (broken?.slot == PartType.Cpu && pc.Slot(PartType.Cooler) is InstalledPart mounted && !mounted.IsEmpty)
                return At(3, "CPU freilegen", "Schau den CPU-Kühler an und halte {E}, um ihn vor dem Prozessor auszubauen.",
                    TutorialAction.RemovePart, PartType.Cooler);
            if (broken != null)
                return At(3, "Defektes Teil ausbauen", $"Schau das markierte Teil an: {PartTypeNames.German(broken.slot)}. Halte {{E}} zum Ausbauen.",
                    TutorialAction.RemovePart, broken.slot);

            if (empty != null)
            {
                bool have = s.inventory.Any(i => i.kind == ItemKind.Part && !i.KnownDefective && sim.FitsSlot(pc, empty.slot, sim.Content.Part(i.defId)));
                if (have)
                    return empty.slot == PartType.Cooler
                        ? At(3, "CPU-Kühler montieren", "Schau den eingesetzten Prozessor an und halte {F}, um den Kühler aufzusetzen.",
                            TutorialAction.InstallPart, empty.slot)
                        : At(3, "Ersatzteil einbauen", $"Schau den leeren Steckplatz an ({PartTypeNames.German(empty.slot)}). Halte {{E}} zum Einbauen; {{R}} wechselt das ausgewählte Teil.",
                            TutorialAction.InstallPart, empty.slot);

                var replacement = sim.Content.parts.Where(p => sim.FitsSlot(pc, empty.slot, p))
                    .OrderBy(p => sim.MarketPrice(p)).FirstOrDefault();
                if (replacement != null)
                    return At(3, "Passendes Ersatzteil kaufen",
                        $"Kauf am Büro-PC unter „Teile“: {replacement.name} ({Money.Format(sim.MarketPrice(replacement))}). Nimm Neuware, wenn du sicher sein willst.",
                        TutorialAction.BuyPart, empty.slot, replacement.id);
                return At(3, "Kein passendes Teil", $"Für {PartTypeNames.German(empty.slot)} ist kein kompatibles Teil im Sortiment.", TutorialAction.Wait);
            }

            if (pc.parts.Any(p => !p.IsEmpty && !p.diagnosed))
                return At(3, "Eingebautes Teil prüfen", "Schau das PC-Gehäuse an und halte {F}. So erkennst du, ob das eingebaute Teil funktioniert.", TutorialAction.Diagnose);
            if (pc.os == OsState.Corrupted || pc.os == OsState.Missing)
                return At(3, "System neu installieren", "Schau die Tastatur an der Werkbank an und halte {E}.", TutorialAction.InstallOs);
            if (pc.os == OsState.Infected)
                return !sim.HasTool(ToolKind.AntivirusUsb)
                    ? At(3, "Antivirus-USB kaufen", "Kauf am Büro-PC unter „Teile“ den Antivirus-USB. Ohne ihn kannst du den Virenscan nicht starten.",
                        TutorialAction.BuyAntivirus, purchase: "tool_av_usb")
                    : At(3, "Viren entfernen", "Schau die Tastatur an der Werkbank an und halte {F}, um den Virenscan zu starten.", TutorialAction.Scan);
            if (pc.caseOpen)
                return At(4, "Gehäuse schließen", "Schau das PC-Gehäuse an und halte {E}, um die Seitenwand zu montieren.", TutorialAction.CloseCase);
            return At(4, "Funktionstest starten", "Schau den Netzschalter am PC an und drück {E}. Warte auf das Ergebnis am Monitor.", TutorialAction.Test);
        }

        /// <summary>A separate lesson that appears only once a company has room for a server rack.</summary>
        public static TutorialStep ServerStep(Simulation sim, bool cableInHand = false)
        {
            var s = sim.State;
            var facility = s.facility;
            if (!sim.HasAnnex || s.company.bankrupt || facility.firstServerOnline) return default;
            TutorialStep Server(int index, string title, string text, TutorialAction action) =>
                Make(index, title, text, action, count: 4);

            var server = facility.devices.FirstOrDefault(d => sim.Content.Device(d.defId)?.kind == DeviceKind.Server);
            if (server != null)
            {
                if (server.online) return default;
                if (facility.breakerTripped)
                    return Server(4, "Strom wiederherstellen", "Prüf die Last im Ausbau und schalte die Sicherung im Anbau wieder ein.", TutorialAction.ConnectServer);
                if (facility.overheated || server.failed)
                    return Server(4, "Server prüfen", "Der Server ist wegen Hitze oder eines Defekts aus. Schau ihn an, um den Zustand zu prüfen.", TutorialAction.ConnectServer);
                if (s.company.moneyCents < Balance.CableCostCents)
                    return Server(4, "Kabel finanzieren", $"Ein Patchkabel kostet {Money.Format(Balance.CableCostCents)}. Verdien zuerst genug mit einem Auftrag.", TutorialAction.ConnectServer);
                bool cabled = facility.cables.Any(c => c.deviceA == server.uid || c.deviceB == server.uid);
                return Server(4, "Server verbinden", cableInHand
                    ? "Schau am anderen Gerät einen freien Port an und drück {E}, um das zweite Ende anzuschließen."
                    : cabled
                        ? "Der Server hat ein Kabel, erreicht aber den Router nicht. Verbinde den Switch mit dem Glasfaser-Router oder verbinde Server und Router direkt."
                        : "Schau einen freien Server-Port an und drück {E}. Steck das andere Ende am Glasfaser-Router ein.",
                    TutorialAction.ConnectServer);
            }

            var racks = facility.furniture.Where(f => sim.Content.Furniture(f.defId)?.kind == FurnitureKind.ServerRack).ToList();
            bool hasFreeSlot = racks.Any(rack => facility.devices.Count(device => device.rackUid == rack.uid) < Balance.RackSlots);
            if (!hasFreeSlot)
                return Server(1, "Platz fürs Rack schaffen", racks.Count == 0
                    ? "Wähl am Büro-PC unter „Ausbau“ ein Server-Rack. Such im Anbau eine freie Bodenfläche und drück {E}."
                    : "Die Racks sind voll. Mach einen Einschub frei oder stell unter „Ausbau“ ein weiteres Rack auf.", TutorialAction.PlaceRack);
            if (!s.inventory.Any(item => item.kind == ItemKind.Device && sim.Content.Device(item.defId)?.kind == DeviceKind.Server))
            {
                var cheapest = sim.Content.devices.Where(d => d.kind == DeviceKind.Server && d.minLevel <= s.company.level).OrderBy(d => d.priceCents).FirstOrDefault();
                return Server(2, "Server kaufen", cheapest == null
                    ? "Unter „Ausbau“ siehst du, welches Firmenlevel der erste Server braucht."
                    : $"Kauf am Büro-PC unter „Ausbau“: {cheapest.name} ({Money.Format(cheapest.priceCents)}). Plane zusätzlich {Money.Format(Balance.CableCostCents)} fürs Kabel ein.",
                    TutorialAction.BuyServer);
            }
            return Server(3, "Server einbauen", "Schau einen freien Einschub im Rack an und halte {E}, um den Server einzubauen.", TutorialAction.InstallServer);
        }

        static TutorialStep Make(int index, string title, string text, TutorialAction action, int pc = 0, PartType part = default, string purchase = null, int count = Steps) =>
            new TutorialStep { index = index, count = count, title = title, text = text, action = action, computerId = pc, part = part, purchaseId = purchase };
    }
}
