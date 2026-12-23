using System;
using System.Collections.Generic;

namespace NexusIT.Core
{
    /// <summary>
    /// The authoritative game rules of NEXUS IT. Pure C#, deterministic (seeded RNG stored in the state),
    /// no UnityEngine dependency: the same class runs in singleplayer, on a multiplayer host and in tests.
    /// </summary>
    public sealed partial class Simulation
    {
        public GameState State { get; }
        public ContentDatabase Content { get; }

        /// <summary>Raised for every observable change. Views subscribe; they never mutate state themselves.</summary>
        public event Action<SimEvent> Changed;

        public Simulation(GameState state, ContentDatabase content)
        {
            State = state ?? throw new ArgumentNullException(nameof(state));
            Content = content ?? throw new ArgumentNullException(nameof(content));
            Normalize(State);
        }

        /// <summary>Fills fields that older saves (version 1) do not have.</summary>
        static void Normalize(GameState s)
        {
            int types = Enum.GetValues(typeof(PartType)).Length;
            if (s.marketPercent == null) s.marketPercent = new List<int>();
            if (s.marketYesterday == null) s.marketYesterday = new List<int>();
            if (s.regulars == null) s.regulars = new List<string>();
            while (s.marketPercent.Count < types) s.marketPercent.Add(100);
            while (s.marketYesterday.Count < types) s.marketYesterday.Add(100);
            foreach (var j in s.jobs)
            {
                if (j.faultyParts == null) j.faultyParts = new List<PartType>();
                if (j.fixedParts == null) j.fixedParts = new List<PartType>();
            }
            // Older saves can contain a "repaired" PC that was reopened or modified after its test.
            foreach (var pc in s.computers)
            {
                if (pc.caseOpen) pc.passedTest = false;
                var job = s.Job(pc.jobId);
                if (job?.status == JobStatus.Repaired && !pc.passedTest)
                {
                    job.status = JobStatus.Accepted;
                    pc.lastTestResult = "";
                }
            }
            if (s.facility == null) s.facility = new FacilityState();
            if (s.facility.furniture == null) s.facility.furniture = new List<PlacedFurniture>();
            if (s.facility.devices == null) s.facility.devices = new List<RackDevice>();
            if (s.facility.cables == null) s.facility.cables = new List<CableLink>();
            if (s.employees == null) s.employees = new List<EmployeeState>();
            if (s.applicants == null) s.applicants = new List<EmployeeState>();
            if (s.company.perks == null) s.company.perks = new List<string>();
            if (s.contracts == null) s.contracts = new List<HostingContract>();
            if (s.contractOffers == null) s.contractOffers = new List<HostingContract>();
            if (s.saveVersion < 6)
            {
                foreach (var d in s.facility.devices) d.health = 100f;
                s.facility.roomTempC = Balance.AmbientTempC;
            }
            if (s.software == null) s.software = new SoftwareState();
            if (s.software.task == null) s.software.task = new DevTask();
            if (s.software.products == null) s.software.products = new List<SoftwareProduct>();
            if (s.software.clients == null) s.software.clients = new List<GuardClient>();
            if (s.software.offers == null) s.software.offers = new List<GuardClient>();
            if (s.market == null) s.market = new MarketState();
            if (s.market.rivals == null) s.market.rivals = new List<RivalState>();
            foreach (var r in s.market.rivals) if (r.cities == null) r.cities = new List<string>();
            if (s.market.tenders == null) s.market.tenders = new List<TenderState>();
            if (s.market.branches == null) s.market.branches = new List<BranchState>();
            if (s.market.subsidiaries == null) s.market.subsidiaries = new List<SubsidiaryState>();
            if (s.market.firmOffers == null) s.market.firmOffers = new List<SubsidiaryState>();
            if (s.web == null) s.web = new WebState();
            if (s.web.jobs == null) s.web.jobs = new List<WebJob>();
            foreach (var j in s.web.jobs)
            {
                if (j.reqs == null) j.reqs = new List<WebRequirement>();
                if (j.files == null) j.files = new List<WebFile>();
            }
            s.saveVersion = 9;
        }

        // ------------------------------------------------------------------ new game

        public static Simulation NewGame(ContentDatabase content, int seed, string companyName = "Garagen-IT")
        {
            var s = new GameState
            {
                seed = seed,
                rng = (uint)seed == 0 ? 0x9E3779B9u : (uint)seed,
                minute = Balance.DayStartHour * 60,
            };
            s.company.name = string.IsNullOrWhiteSpace(companyName) ? "Garagen-IT" : companyName.Trim();
            s.company.moneyCents = Balance.StartMoneyCents;
            s.company.reputation = Balance.StartReputation;
            s.company.rentCents = Balance.RentCents;
            s.company.nextRentMinute = s.minute + Balance.RentIntervalDays * 24 * 60;
            s.nextOfferMinute = s.minute + 2;

            var sim = new Simulation(s, content);
            sim.AddItem("tool_screwdriver", ItemKind.Tool, false);
            sim.AddItem("tool_diag", ItemKind.Tool, false);
            sim.AddItem("tool_install_usb", ItemKind.Tool, false);
            sim.AddItem("ram_t2", ItemKind.Part, false);
            sim.AddItem("psu_300", ItemKind.Part, false);
            sim.Log("Die Garage ist offen. Das Startkapital reicht knapp für die erste Miete.");
            // The first offers are there right away so a new player has something to do.
            sim.OfferJob(forceEasy: true, introductory: true);
            sim.OfferJob(forceEasy: true);
            return sim;
        }

        // ------------------------------------------------------------------ time

        public void Tick(float realSeconds)
        {
            if (State.company.bankrupt || realSeconds <= 0f) return;
            State.minuteFraction += realSeconds * Balance.GameMinutesPerRealSecond;
            while (State.minuteFraction >= 1f)
            {
                State.minuteFraction -= 1f;
                State.minute++;
                OnMinute();
                if (State.company.bankrupt) return;
            }
        }

        /// <summary>Advance whole game minutes (tests, sleep, server catch-up).</summary>
        public void AdvanceMinutes(int minutes)
        {
            for (int i = 0; i < minutes && !State.company.bankrupt; i++)
            {
                State.minute++;
                OnMinute();
            }
        }

        void OnMinute()
        {
            var s = State;
            if (s.minute >= s.nextOfferMinute)
            {
                if (CountJobs(JobStatus.Offered) < MaxOpenOffers) OfferJob(false);
                // Better reputation -> customers call more often.
                float repFactor = (1.2f - s.company.reputation / 100f * 0.6f) * OfferGapFactor;
                s.nextOfferMinute = s.minute + (long)(NextRange(Balance.MinOfferGapMinutes, Balance.MaxOfferGapMinutes) * repFactor);
            }

            for (int i = s.jobs.Count - 1; i >= 0; i--)
            {
                var j = s.jobs[i];
                if (j.status == JobStatus.Offered && s.minute >= j.offeredUntilMinute)
                {
                    j.status = JobStatus.Expired;
                    s.jobs.RemoveAt(i);
                    Emit(SimEventType.JobFinished, j.id, 0, $"{j.customer} hat einen anderen Techniker gefunden.", Tone.Neutral);
                }
                else if ((j.status == JobStatus.Accepted || j.status == JobStatus.Repaired) && s.minute >= j.deadlineMinute)
                {
                    FailJob(j);
                }
            }

            FacilityMinute();
            StaffMinute();
            ReturnQueuedComputers();
            if (s.minute % 60 == 0) ContractsHour();

            bool morning = s.minute % (24 * 60) == Balance.DayStartHour * 60;
            if (morning) UpdateMarket();
            if (morning) BillEnergy();
            if (morning) StaffMorning();
            if (morning) ContractsMorning();
            if (morning) SoftwareMorning();
            if (morning) MarketMorning();
            ExpireWebJobs();
            if (morning) WebMorning();
            if (s.minute % 60 == 0) ResearchHour();
            if (s.minute >= s.company.nextRentMinute) DueRent();
            if (morning && !s.company.bankrupt) DueLoanRate();
        }

        // ------------------------------------------------------------------ commands

        public CommandResult Execute(Command cmd)
        {
            if (State.company.bankrupt) return CommandResult.Fail("Das Unternehmen ist insolvent.");
            switch (cmd.type)
            {
                case CommandType.AcceptJob: return AcceptJob(cmd.target);
                case CommandType.BuyItem: return Buy(cmd.defId);
                case CommandType.ToggleCase: return ToggleCase(cmd.target);
                case CommandType.Diagnose: return Diagnose(cmd.target);
                case CommandType.RemovePart: return RemovePart(cmd.target, cmd.slot);
                case CommandType.InstallPart: return InstallPart(cmd.target, cmd.slot, cmd.itemUid);
                case CommandType.InstallOs: return InstallOs(cmd.target);
                case CommandType.RemoveVirus: return RemoveVirus(cmd.target);
                case CommandType.PowerTest: return PowerTest(cmd.target);
                case CommandType.PickUpComputer: return PickUp(cmd.target, cmd.playerId);
                case CommandType.PlaceComputer: return Place(cmd.target, cmd.area, cmd.spot, cmd.playerId);
                case CommandType.ReleaseCarried: return ReleaseCarried(cmd.target);
                case CommandType.AcceptWebJob: return AcceptWebJob(cmd.target);
                case CommandType.SaveWebFile: return SaveWebFile(cmd.target, cmd.defId, cmd.text);
                case CommandType.DeleteWebFile: return DeleteWebFile(cmd.target, cmd.defId);
                case CommandType.PublishWebJob: return PublishWebJob(cmd.target, cmd.text);
                case CommandType.SellScrap: return SellScrap();
                case CommandType.PayDebt: return PayDebt();
                case CommandType.UpgradeGarage: return UpgradeGarage();
                case CommandType.BuyUsed: return BuyUsed(cmd.defId);
                case CommandType.TakeLoan: return TakeLoan(cmd.target);
                case CommandType.RepayLoan: return RepayLoan();
                case CommandType.PlaceFurniture: return PlaceFurniture(cmd.defId, cmd.x, cmd.z, cmd.rot);
                case CommandType.RemoveFurniture: return RemoveFurniture(cmd.target);
                case CommandType.InstallDevice: return InstallDevice(cmd.target, cmd.spot, cmd.itemUid);
                case CommandType.RemoveDevice: return RemoveDevice(cmd.target);
                case CommandType.ConnectCable: return ConnectCable(cmd.target, cmd.spot, cmd.deviceB, cmd.portB);
                case CommandType.DisconnectCable: return DisconnectCable(cmd.target, cmd.spot);
                case CommandType.ResetBreaker: return ResetBreaker();
                case CommandType.UpgradeCircuit: return UpgradeCircuit();
                case CommandType.HireApplicant: return Hire(cmd.target);
                case CommandType.FireEmployee: return Fire(cmd.target);
                case CommandType.TrainEmployee: return Train(cmd.target);
                case CommandType.PromoteEmployee: return Promote(cmd.target);
                case CommandType.BuyPerk: return BuyPerk(cmd.defId);
                case CommandType.AcceptContract: return AcceptContract(cmd.target);
                case CommandType.ServiceDevice: return ServiceDevice(cmd.target);
                case CommandType.BuyDronePad: return BuyDronePad();
                case CommandType.StartSoftware: return StartSoftware(cmd.defId);
                case CommandType.StartGuardTask: return StartGuardTask(cmd.spot);
                case CommandType.SetStrictness: return SetStrictness(cmd.spot);
                case CommandType.AcceptGuardClient: return AcceptGuardClient(cmd.target);
                case CommandType.BidTender: return BidTender(cmd.target, cmd.spot);
                case CommandType.OpenBranch: return OpenBranch(cmd.defId);
                case CommandType.UpgradeBranch: return UpgradeBranch(cmd.defId);
                case CommandType.CloseBranch: return CloseBranch(cmd.defId);
                case CommandType.BuyFirm: return BuyFirm(cmd.target);
                case CommandType.AcquireRival: return AcquireRival(cmd.defId);
                case CommandType.StartResearch: return StartResearch();
                default: return CommandResult.Fail("Unbekannter Befehl.");
            }
        }

        CommandResult AcceptJob(int jobId)
        {
            var j = State.Job(jobId);
            if (j == null || j.status != JobStatus.Offered) return CommandResult.Fail("Dieser Auftrag ist nicht mehr verfügbar.");
            int spot = FreeSpot(SpotArea.Intake, Balance.IntakeSpots);
            if (spot < 0) return CommandResult.Fail("Das Eingangsregal ist voll. Erst Geräte abarbeiten.");

            var pc = SpawnComputer(j, spot);
            j.status = JobStatus.Accepted;
            j.acceptedAtMinute = State.minute;
            j.deadlineMinute = State.minute + (j.introductory ? 16 : 6 + 4 * j.difficulty) * 60;
            j.computerId = pc.id;
            Emit(SimEventType.JobAccepted, j.id, 0, j.remote
                ? $"Auftrag angenommen: {j.customer}. Die Lieferdrohne bringt das Gerät ins Eingangsregal."
                : $"Auftrag angenommen: {j.customer}. Das Gerät steht im Eingangsregal.", Tone.Good);
            if (j.remote) Emit(SimEventType.DroneFlight, j.id, 1, null, Tone.Neutral);
            Emit(SimEventType.ComputerSpawned, pc.id, 0, null, Tone.Neutral);
            return CommandResult.Ok();
        }

        CommandResult Buy(string defId)
        {
            var part = Content.Part(defId);
            var tool = part == null ? Content.Tool(defId) : null;
            if (part == null && tool == null) return BuyDevice(defId);
            if (tool != null && HasTool(tool.kind)) return CommandResult.Fail($"{tool.name} ist bereits vorhanden.");
            long price = part != null ? MarketPrice(part) : tool.priceCents;
            if (State.company.moneyCents < price) return CommandResult.Fail("Nicht genug Geld auf dem Konto.");

            Spend(price, $"Einkauf: {(part != null ? part.name : tool.name)}");
            AddItem(defId, part != null ? ItemKind.Part : ItemKind.Tool, false);
            return CommandResult.Ok($"{(part != null ? part.name : tool.name)} gekauft.");
        }

        CommandResult ToggleCase(int pcId)
        {
            var pc = WorkbenchComputer(pcId, out var err);
            if (pc == null) return err;
            if (!HasTool(ToolKind.Screwdriver)) return CommandResult.Fail("Ohne Schraubendreher geht das Gehäuse nicht auf.");
            pc.caseOpen = !pc.caseOpen;
            if (pc.caseOpen) InvalidateTest(pc);
            Emit(SimEventType.ComputerChanged, pc.id, 0, null, Tone.Neutral);
            return CommandResult.Ok(pc.caseOpen ? "Seitenwand abgenommen." : "Seitenwand montiert.");
        }

        CommandResult Diagnose(int pcId)
        {
            var pc = WorkbenchComputer(pcId, out var err);
            if (pc == null) return err;
            if (!HasTool(ToolKind.DiagnosticStick)) return CommandResult.Fail("Kein Diagnose-Stick im Inventar.");

            bool newInfo = !pc.osDiagnosed;
            foreach (var p in pc.parts)
            {
                if (!p.IsEmpty && !p.diagnosed) newInfo = true;
                p.diagnosed = true;
            }
            pc.osDiagnosed = true;
            if (newInfo) GainXp(Balance.XpDiagnose);

            var report = new System.Text.StringBuilder("DIAGNOSE\n");
            foreach (var p in pc.parts)
            {
                string state = p.IsEmpty ? "FEHLT" : p.defective ? "DEFEKT" : "ok";
                report.Append(PartTypeNames.German(p.slot)).Append(": ").Append(state).Append('\n');
            }
            report.Append(PartTypeNames.German(pc.os));
            pc.lastTestResult = report.ToString();
            Emit(SimEventType.ComputerChanged, pc.id, 0, null, Tone.Neutral);
            Emit(SimEventType.TestResult, pc.id, 0, pc.lastTestResult, Tone.Neutral);
            return CommandResult.Ok("Diagnose abgeschlossen.");
        }

        CommandResult RemovePart(int pcId, PartType slot)
        {
            var pc = WorkbenchComputer(pcId, out var err);
            if (pc == null) return err;
            if (!pc.caseOpen) return CommandResult.Fail("Zuerst das Gehäuse öffnen.");
            var p = pc.Slot(slot);
            if (p == null || p.IsEmpty) return CommandResult.Fail("Der Steckplatz ist leer.");
            if (slot == PartType.Cpu && pc.Slot(PartType.Cooler) is InstalledPart cool && !cool.IsEmpty)
                return CommandResult.Fail("Der CPU-Kühler sitzt noch darauf. Erst den Kühler abnehmen.");

            AddItem(p.partId, ItemKind.Part, p.defective);
            string name = Content.ItemName(p.partId) + (p.defective ? " (defekt)" : "");
            p.partId = "";
            p.defective = false;
            p.diagnosed = false;
            InvalidateTest(pc);
            if (slot == PartType.Storage) { pc.os = OsState.Missing; pc.osDiagnosed = false; }
            Emit(SimEventType.ComputerChanged, pc.id, 0, null, Tone.Neutral);
            return CommandResult.Ok($"{name} ausgebaut.");
        }

        CommandResult InstallPart(int pcId, PartType slot, int itemUid)
        {
            var pc = WorkbenchComputer(pcId, out var err);
            if (pc == null) return err;
            if (!pc.caseOpen) return CommandResult.Fail("Zuerst das Gehäuse öffnen.");
            var p = pc.Slot(slot);
            if (p == null) return CommandResult.Fail("Diesen Steckplatz hat das Gerät nicht.");
            if (!p.IsEmpty) return CommandResult.Fail("Der Steckplatz ist belegt. Erst das alte Teil ausbauen.");
            if (slot == PartType.Cooler && (pc.Slot(PartType.Cpu)?.IsEmpty ?? true))
                return CommandResult.Fail("Ohne Prozessor hält der Kühler nicht. Erst die CPU einsetzen.");
            var item = State.Item(itemUid);
            if (item == null || item.kind != ItemKind.Part) return CommandResult.Fail("Dieses Teil ist nicht im Inventar.");
            var def = Content.Part(item.defId);
            if (def == null || def.type != slot) return CommandResult.Fail($"Das passt nicht in den Steckplatz {PartTypeNames.German(slot)}.");
            var model = Content.Model(pc.modelId);
            if (!FitsSlot(pc, slot, def))
                return CommandResult.Fail($"Falsche Generation: Das Mainboard braucht Generation {model.boardTier}, das Teil ist Generation {def.tier}.");

            State.inventory.Remove(item);
            p.partId = item.defId;
            p.defective = item.defective;
            p.diagnosed = !item.used;
            InvalidateTest(pc);
            State.stats.partsSwapped++;
            // XP only for actually fixing a fault of this job, once per slot (no farming by swapping good parts back and forth).
            var job = State.Job(pc.jobId);
            if (!item.defective && job != null && job.faultyParts.Contains(slot) && !job.fixedParts.Contains(slot))
            {
                job.fixedParts.Add(slot);
                GainXp(Balance.XpPartSwap);
            }
            Emit(SimEventType.InventoryChanged, 0, 0, null, Tone.Neutral);
            Emit(SimEventType.ComputerChanged, pc.id, 0, null, Tone.Neutral);
            return CommandResult.Ok($"{def.name} eingebaut.");
        }

        CommandResult InstallOs(int pcId)
        {
            var pc = WorkbenchComputer(pcId, out var err);
            if (pc == null) return err;
            if (!HasTool(ToolKind.InstallUsb)) return CommandResult.Fail("Kein Installations-USB im Inventar.");
            var disk = pc.Slot(PartType.Storage);
            if (disk == null || disk.IsEmpty) return CommandResult.Fail("Keine Festplatte eingebaut.");
            if (disk.defective) return CommandResult.Fail("Installation bricht ab: Die Festplatte hat Lesefehler.");
            if (!PoweredHardwareOk(pc, out var hwProblem)) return CommandResult.Fail($"Installation unmöglich: {hwProblem}");
            if (pc.os == OsState.Ok) return CommandResult.Fail("Das Betriebssystem läuft bereits einwandfrei.");

            pc.os = OsState.Ok;
            pc.osDiagnosed = true;
            InvalidateTest(pc);
            GainXp(Balance.XpOsInstall);
            Emit(SimEventType.ComputerChanged, pc.id, 0, null, Tone.Neutral);
            return CommandResult.Ok("Betriebssystem neu installiert.");
        }

        CommandResult RemoveVirus(int pcId)
        {
            var pc = WorkbenchComputer(pcId, out var err);
            if (pc == null) return err;
            if (!HasTool(ToolKind.AntivirusUsb)) return CommandResult.Fail("Kein Antivirus-USB im Inventar (im Teilehandel erhältlich).");
            if (!PoweredHardwareOk(pc, out var hwProblem)) return CommandResult.Fail($"Scan unmöglich: {hwProblem}");
            if (pc.os == OsState.Corrupted) return CommandResult.Fail("Das System ist beschädigt, nicht infiziert. Neu installieren.");
            if (pc.os == OsState.Missing) return CommandResult.Fail("Kein Betriebssystem zum Scannen.");
            if (pc.os != OsState.Infected) return CommandResult.Fail("Scan sauber: keine Schadsoftware gefunden.");

            pc.os = OsState.Ok;
            pc.osDiagnosed = true;
            InvalidateTest(pc);
            GainXp(Balance.XpVirusRemoval);
            Emit(SimEventType.ComputerChanged, pc.id, 0, null, Tone.Neutral);
            return CommandResult.Ok("Schadsoftware entfernt, Daten des Kunden bleiben erhalten.");
        }

        /// <summary>Single source of truth for the bench, tutorial and parts inventory.</summary>
        public bool FitsSlot(ComputerState pc, PartType slot, PartDef part)
        {
            if (part == null || part.type != slot) return false;
            if (slot != PartType.Cpu && slot != PartType.Ram) return true;
            var model = Content.Model(pc.modelId);
            return model == null || part.tier == model.boardTier;
        }

        public bool ReadyForPickup(ComputerState pc)
        {
            return pc.passedTest && !pc.caseOpen && State.Job(pc.jobId)?.status == JobStatus.Repaired;
        }

        void InvalidateTest(ComputerState pc)
        {
            var job = State.Job(pc.jobId);
            if (pc.passedTest || job?.status == JobStatus.Repaired) pc.lastTestResult = "";
            pc.passedTest = false;
            if (job?.status == JobStatus.Repaired) job.status = JobStatus.Accepted;
        }

        CommandResult PowerTest(int pcId)
        {
            var pc = WorkbenchComputer(pcId, out var err);
            if (pc == null) return err;
            pc.lastTestResult = BootResult(pc, out bool ok);
            pc.passedTest = ok && !pc.caseOpen;
            if (ok && pc.caseOpen) pc.lastTestResult = "PC startet. Seitenwand montieren und Funktionstest wiederholen.";

            var job = State.Job(pc.jobId);
            if (job != null && job.status == JobStatus.Accepted && pc.passedTest)
            {
                job.status = JobStatus.Repaired;
                Emit(SimEventType.Notice, job.id, 0, $"Reparatur erfolgreich! Gerät von {job.customer} ins Abholregal stellen.", Tone.Good);
            }
            else if (job != null && job.status == JobStatus.Repaired && !pc.passedTest)
            {
                job.status = JobStatus.Accepted;
            }
            Emit(SimEventType.ComputerChanged, pc.id, 0, null, Tone.Neutral);
            Emit(SimEventType.TestResult, pc.id, pc.passedTest ? 1 : 0, pc.lastTestResult,
                pc.passedTest ? Tone.Good : ok ? Tone.Warning : Tone.Bad);
            if (pc.passedTest) return CommandResult.Ok("Funktionstest bestanden.");
            return CommandResult.Fail(ok
                ? "PC startet. Seitenwand montieren und noch einmal testen."
                : "Funktionstest fehlgeschlagen. Prüfe den Monitor und wiederhole die Diagnose.");
        }

        CommandResult PickUp(int pcId, int playerId)
        {
            var pc = State.Computer(pcId);
            if (pc == null) return CommandResult.Fail("Gerät nicht gefunden.");
            if (pc.area == SpotArea.Carried) return CommandResult.Fail("Das Gerät wird bereits getragen.");
            foreach (var c in State.computers)
                if (c.area == SpotArea.Carried && c.carriedBy == playerId) return CommandResult.Fail("Du trägst schon ein Gerät.");
            if (pc.area == SpotArea.Pickup) return CommandResult.Fail("Das Gerät wartet auf den Kunden.");
            if (pc.area == SpotArea.Workbench && State.BenchOwner(pc.spot) is EmployeeState worker)
                return CommandResult.Fail($"{worker.name} arbeitet an diesem Gerät.");

            pc.area = SpotArea.Carried;
            pc.spot = 0;
            pc.carriedBy = playerId;
            Emit(SimEventType.ComputerMoved, pc.id, 0, null, Tone.Neutral);
            return CommandResult.Ok();
        }

        /// <summary>A co-op player left while carrying a device: put it into a free intake spot (or a free bench).</summary>
        CommandResult ReleaseCarried(int playerId)
        {
            foreach (var pc in State.computers)
            {
                if (pc.area != SpotArea.Carried || pc.carriedBy != playerId || playerId < 0) continue;
                pc.carriedBy = -1; // queued; never attach it to the next peer that receives the same ID
                if (!TryReturnComputer(pc)) Emit(SimEventType.ComputerMoved, pc.id, 0, null, Tone.Neutral);
            }
            return CommandResult.Ok();
        }

        /// <summary>Disk reload or end of hosting: remote players no longer own anything in the company.</summary>
        public void ReleaseRemoteComputers()
        {
            foreach (var pc in State.computers)
            {
                if (pc.area != SpotArea.Carried || pc.carriedBy == 0) continue;
                pc.carriedBy = -1;
                if (!TryReturnComputer(pc)) Emit(SimEventType.ComputerMoved, pc.id, 0, null, Tone.Neutral);
            }
        }

        void ReturnQueuedComputers()
        {
            foreach (var pc in State.computers)
                if (pc.area == SpotArea.Carried && pc.carriedBy < 0) TryReturnComputer(pc);
        }

        bool TryReturnComputer(ComputerState pc)
        {
            SpotArea area = SpotArea.Intake;
            int spot = FreeSpot(area, Balance.IntakeSpots);
            if (spot < 0)
            {
                area = SpotArea.Workbench;
                for (int b = 0; WorkbenchExists(b); b++)
                    if (State.ComputerAt(area, b) == null && State.BenchOwner(b) == null) { spot = b; break; }
            }
            if (spot < 0) return false;
            pc.area = area;
            pc.spot = spot;
            pc.carriedBy = -1;
            Emit(SimEventType.ComputerMoved, pc.id, 0, null, Tone.Neutral);
            return true;
        }

        CommandResult Place(int pcId, SpotArea area, int spot, int playerId)
        {
            var pc = State.Computer(pcId);
            if (pc == null) return CommandResult.Fail("Gerät nicht gefunden.");
            if (pc.area != SpotArea.Carried || pc.carriedBy != playerId) return CommandResult.Fail("Du trägst dieses Gerät nicht.");
            bool exists = area == SpotArea.Workbench ? WorkbenchExists(spot)
                    : area == SpotArea.Intake ? spot >= 0 && spot < Balance.IntakeSpots
                    : area == SpotArea.Pickup && spot >= 0 && spot < Balance.PickupSpots;
            if (!exists) return CommandResult.Fail("Dieser Platz ist nicht verfügbar.");
            if (State.ComputerAt(area, spot) != null) return CommandResult.Fail("Der Platz ist belegt.");
            if (area == SpotArea.Workbench && State.BenchOwner(spot) is EmployeeState owner)
                return CommandResult.Fail($"Das ist die Werkbank von {owner.name}. Stell das Gerät ins Eingangsregal, dann holt sie/er es sich.");

            var job = State.Job(pc.jobId);
            if (area == SpotArea.Pickup && !ReadyForPickup(pc))
                return CommandResult.Fail("Nur reparierte Geräte mit bestandenem Funktionstest kommen ins Abholregal.");

            pc.area = area;
            pc.spot = spot;
            pc.carriedBy = -1;
            Emit(SimEventType.ComputerMoved, pc.id, 0, null, Tone.Neutral);
            if (area == SpotArea.Pickup) Deliver(job, pc);
            return CommandResult.Ok();
        }

        CommandResult SellScrap()
        {
            long total = 0;
            int count = 0;
            for (int i = State.inventory.Count - 1; i >= 0; i--)
            {
                var item = State.inventory[i];
                if (item.kind != ItemKind.Part || !item.KnownDefective) continue;
                var def = Content.Part(item.defId);
                total += def != null ? def.scrapCents : 100;
                count++;
                State.inventory.RemoveAt(i);
            }
            if (count == 0) return CommandResult.Fail("Keine defekten Teile im Inventar.");
            Earn(total, $"Altteile verkauft ({count} Stk.)");
            Emit(SimEventType.InventoryChanged, 0, 0, null, Tone.Neutral);
            return CommandResult.Ok($"{count} defekte Teile für {Money.Format(total)} an den Schrotthändler verkauft.");
        }

        CommandResult PayDebt()
        {
            var c = State.company;
            if (c.debtCents <= 0) return CommandResult.Fail("Keine offenen Schulden.");
            if (c.moneyCents < c.debtCents) return CommandResult.Fail($"Zu wenig Geld: offen sind {Money.Format(c.debtCents)}.");
            long debt = c.debtCents;
            c.debtCents = 0;
            c.dunningStage = 0;
            Spend(debt, "Offene Forderungen und Gebühren beglichen");
            Emit(SimEventType.RentPaid, 0, debt, "Alle Schulden beglichen. Der Vermieter ist wieder freundlich.", Tone.Good);
            return CommandResult.Ok();
        }

        CommandResult UpgradeGarage()
        {
            var c = State.company;
            if (c.garageLevel >= 3) return CommandResult.Fail("Weitere Gebäude kommen in einer späteren Phase.");
            bool annex = c.garageLevel == 2;
            long cost = annex ? Balance.AnnexCostCents : Balance.GarageUpgradeCostCents;
            int minLevel = annex ? Balance.AnnexMinLevel : Balance.GarageUpgradeMinLevel;
            int minRep = annex ? Balance.AnnexMinReputation : Balance.GarageUpgradeMinReputation;
            if (c.level < minLevel) return CommandResult.Fail($"Benötigt Firmenlevel {minLevel}.");
            if (c.reputation < minRep) return CommandResult.Fail($"Benötigt Ruf {minRep}.");
            if (c.debtCents > 0) return CommandResult.Fail("Mit offenen Schulden gibt dir niemand Handwerker.");
            if (c.moneyCents < cost) return CommandResult.Fail($"Benötigt {Money.Format(cost)}.");

            if (annex)
            {
                Spend(cost, "Anbau: Büro und Serverraum");
                c.garageLevel = 3;
                c.rentCents = Balance.AnnexRentCents;
                Emit(SimEventType.GarageUpgraded, 0, c.garageLevel,
                    $"Der Anbau ist fertig: Durch die Tür hinten geht es ins Büro mit Serverecke. Möbel und Server gibt es am Terminal (Ausbau). Neue Miete: {Money.Format(Balance.AnnexRentCents)}.", Tone.Good);
                return CommandResult.Ok();
            }

            Spend(cost, "Garage renoviert");
            c.garageLevel = 2;
            c.rentCents = Balance.RenovatedRentCents;
            Emit(SimEventType.GarageUpgraded, 0, c.garageLevel,
                $"Garage renoviert! Neues Licht, frische Wände und eine zweite Werkbank. Die Miete steigt auf {Money.Format(Balance.RenovatedRentCents)}.", Tone.Good);
            return CommandResult.Ok();
        }

        ComputerState WorkbenchComputer(int pcId, out CommandResult err)
        {
            var pc = State.Computer(pcId);
            if (pc == null) { err = CommandResult.Fail("Gerät nicht gefunden."); return null; }
            if (pc.area != SpotArea.Workbench) { err = CommandResult.Fail("Das Gerät muss dafür auf der Werkbank stehen."); return null; }
            if (State.BenchOwner(pc.spot) is EmployeeState worker) { err = CommandResult.Fail($"{worker.name} arbeitet an diesem Gerät."); return null; }
            err = CommandResult.Ok();
            return pc;
        }

        bool PoweredHardwareOk(ComputerState pc, out string problem)
        {
            foreach (var t in new[] { PartType.Psu, PartType.Cpu, PartType.Ram, PartType.Cooler })
            {
                var p = pc.Slot(t);
                if (p == null || p.IsEmpty || p.defective)
                {
                    problem = $"{PartTypeNames.German(t)} {(p == null || p.IsEmpty ? "fehlt" : "ist defekt")}.";
                    return false;
                }
            }
            problem = null;
            return true;
        }

        /// <summary>What the monitor shows on power-up. The first failing component masks everything after it.</summary>
        public string BootResult(ComputerState pc, out bool ok)
        {
            ok = false;
            InstalledPart S(PartType t) => pc.Slot(t);
            bool Bad(PartType t) { var p = S(t); return p == null || p.IsEmpty || p.defective; }

            if (Bad(PartType.Psu)) return "Keine Reaktion.\nLüfter drehen nicht, keine LED.";
            if (Bad(PartType.Cpu)) return "Lüfter drehen, aber kein Bild\nund kein Piepton.";
            if (Bad(PartType.Ram)) return "3 lange Pieptöne.\nKein Bild.";
            if (Bad(PartType.Cooler)) return "Startet, schaltet nach 30 s ab.\nCPU-Temperatur 98 °C.";
            if (Bad(PartType.Gpu)) return "Bootet, aber bunte Streifen\nund Bildfehler auf dem Monitor.";
            if (Bad(PartType.Storage)) return "BIOS: Kein bootfähiges\nMedium gefunden.";
            switch (pc.os)
            {
                case OsState.Missing: return "Kein Betriebssystem gefunden.\nInstallation nötig.";
                case OsState.Corrupted: return "Bluescreen:\nINACCESSIBLE_BOOT_DEVICE";
                case OsState.Infected: return "Bootet langsam, Werbefenster,\nCPU 100 % durch 'svch0st.exe'.";
            }
            ok = true;
            return "Bootet einwandfrei.\nAlle Tests bestanden.";
        }

        void Deliver(JobState job, ComputerState pc)
        {
            var c = State.company;
            long allowed = Math.Max(1, job.deadlineMinute - job.acceptedAtMinute);
            long used = State.minute - job.acceptedAtMinute;
            bool fast = used * 100 <= allowed * ExpressPercentOfDeadline;
            long pay = job.budgetCents + (fast ? job.budgetCents * ExpressBonusPercent / 100 : 0);
            // Rating: fast = 5 stars, comfortably on time = 4, scraped in at the end = 3.
            int stars = fast ? 5 : used * 100 <= allowed * 85 ? 4 : 3;
            job.rating = stars;
            State.stats.ratingSum += stars;
            State.stats.ratingCount++;
            bool newRegular = stars >= 4 && !job.remote && !State.regulars.Contains(job.customer) && State.regulars.Count < Balance.MaxRegularCustomers;
            if (newRegular) State.regulars.Add(job.customer);

            job.status = JobStatus.Delivered;
            job.paidCents = pay;
            State.stats.jobsDelivered++;
            Earn(pay, $"Auftrag {job.customer}");
            AddReputation(Balance.ReputationForRating(stars));
            GainXp(job.xpReward);
            RemoveComputer(pc);
            State.jobs.Remove(job);
            if (job.remote) Emit(SimEventType.DroneFlight, job.id, 0, null, Tone.Neutral);
            Emit(SimEventType.JobFinished, job.id, pay,
                $"{(job.remote ? $"Die Drohne bringt das Gerät zu {job.customer}. Bezahlt:" : $"{job.customer} holt das Gerät ab und zahlt")} {Money.Format(pay)}{(fast ? " (inkl. Expressbonus)" : "")}. Bewertung: {stars}/5" +
                (newRegular ? " – wird Stammkunde!" : "."), Tone.Good);
        }

        void FailJob(JobState job)
        {
            job.status = JobStatus.Failed;
            State.stats.jobsFailed++;
            AddReputation(Balance.ReputationFailedJob);
            var pc = State.Computer(job.computerId);
            if (pc != null) RemoveComputer(pc);
            State.jobs.Remove(job);
            Emit(SimEventType.JobFinished, job.id, 0,
                $"Frist verpasst: {job.customer} holt das Gerät unrepariert ab. Der Ruf leidet.", Tone.Bad);
        }

        void RemoveComputer(ComputerState pc)
        {
            State.computers.Remove(pc);
            Emit(SimEventType.ComputerRemoved, pc.id, 0, null, Tone.Neutral);
        }

        void DueRent()
        {
            var c = State.company;
            c.nextRentMinute += Balance.RentIntervalDays * 24 * 60;
            long due = c.rentCents + c.debtCents;
            if (c.moneyCents >= due)
            {
                c.debtCents = 0;
                c.dunningStage = 0;
                Spend(due, "Garagenmiete");
                Emit(SimEventType.RentPaid, 0, due, $"Miete abgebucht: {Money.Format(due)}.", Tone.Neutral);
                return;
            }

            MissedPayment(c.rentCents, "Die Miete");
        }

        void DueLoanRate()
        {
            var c = State.company;
            if (c.loanBalanceCents <= 0) return;
            long rate = Math.Min(c.loanInstallmentCents, c.loanBalanceCents);
            c.loanBalanceCents -= rate;
            if (c.moneyCents >= rate)
            {
                Spend(rate, "Kreditrate");
                Emit(SimEventType.LoanChanged, 0, rate, c.loanBalanceCents == 0
                    ? "Letzte Kreditrate bezahlt – der Kredit ist getilgt."
                    : $"Kreditrate abgebucht: {Money.Format(rate)}. Restschuld bei der Bank: {Money.Format(c.loanBalanceCents)}.",
                    c.loanBalanceCents == 0 ? Tone.Good : Tone.Neutral);
                return;
            }
            Emit(SimEventType.LoanChanged, 0, rate, null, Tone.Neutral);
            MissedPayment(rate, "Die Kreditrate");
        }

        /// <summary>
        /// A payment bounced: the amount becomes debt and the dunning stage rises (once per morning at most):
        /// reminder, dunning letter, debt collection, then seizure – and insolvency only if seizure cannot cover it.
        /// </summary>
        void MissedPayment(long amount, string what)
        {
            var c = State.company;
            c.debtCents += amount;
            if (c.dunningStage > 0 && c.lastDunningDay == State.Day)
            {
                Emit(SimEventType.RentMissed, 0, c.debtCents,
                    $"{what} ({Money.Format(amount)}) ist ebenfalls geplatzt. Offen: {Money.Format(c.debtCents)}.", Tone.Bad);
                return;
            }
            c.lastDunningDay = State.Day;
            c.dunningStage++;
            switch (c.dunningStage)
            {
                case 1:
                    c.debtCents += Balance.ReminderFeeCents;
                    Emit(SimEventType.RentMissed, 0, c.debtCents,
                        $"Zahlungserinnerung: {what} konnte nicht abgebucht werden. Offen: {Money.Format(c.debtCents)}.", Tone.Warning);
                    break;
                case 2:
                    c.debtCents += Balance.DunningFeeCents;
                    Emit(SimEventType.RentMissed, 0, c.debtCents,
                        $"MAHNUNG mit {Money.Format(Balance.DunningFeeCents)} Gebühr. Offen: {Money.Format(c.debtCents)}.", Tone.Bad);
                    break;
                case 3:
                    c.debtCents += Balance.CollectionFeeCents;
                    Emit(SimEventType.RentMissed, 0, c.debtCents,
                        $"INKASSO eingeschaltet (+{Money.Format(Balance.CollectionFeeCents)}). Nächste Stufe: Pfändung! Offen: {Money.Format(c.debtCents)}.", Tone.Bad);
                    break;
                default:
                    if (Seize()) break;
                    c.bankrupt = true;
                    Emit(SimEventType.Bankrupt, 0, c.debtCents,
                        "Insolvenz: Auch die Pfändung deckt die Schulden nicht. Der Vermieter kündigt, die Garage wird geräumt.", Tone.Bad);
                    break;
            }
        }

        /// <summary>
        /// The bailiff takes the account balance and sellable goods (at half value) until the debt is covered.
        /// Screwdriver, diagnosis stick and install USB are work tools and protected. Returns false if it is not enough.
        /// </summary>
        bool Seize()
        {
            var c = State.company;
            long available = c.moneyCents;
            var goods = new List<(InventoryItem item, long value)>();
            foreach (var i in State.inventory)
            {
                long v = SeizureValue(i);
                if (v > 0) { goods.Add((i, v)); available += v; }
            }
            if (available < c.debtCents) return false;

            long debt = c.debtCents;
            long fromAccount = Math.Min(c.moneyCents, debt);
            if (fromAccount > 0) Spend(fromAccount, "Kontopfändung");
            debt -= fromAccount;
            goods.Sort((a, b) => b.value.CompareTo(a.value));
            int taken = 0;
            long surplus = 0;
            foreach (var g in goods)
            {
                if (debt <= 0) break;
                State.inventory.Remove(g.item);
                taken++;
                if (g.value > debt) surplus = g.value - debt;
                debt -= Math.Min(debt, g.value);
            }
            if (surplus > 0) Earn(surplus, "Überschuss aus der Pfändung");
            c.debtCents = 0;
            c.dunningStage = 0;
            c.seizures++;
            AddReputation(-10);
            StaffShock(Balance.StaffSeizureMotivationLoss, "die Pfändung");
            Emit(SimEventType.InventoryChanged, 0, 0, null, Tone.Neutral);
            Emit(SimEventType.Seizure, 0, fromAccount, $"PFÄNDUNG: Der Gerichtsvollzieher nimmt {Money.Format(fromAccount)} vom Konto" +
                (taken > 0 ? $" und {taken} Teil(e) aus dem Lager mit" : "") + ". Die Schulden sind gedeckt, der Ruf hat gelitten.", Tone.Bad);
            return true;
        }

        long SeizureValue(InventoryItem i)
        {
            if (i.kind == ItemKind.Tool)
            {
                var t = Content.Tool(i.defId);
                if (t == null || t.kind == ToolKind.Screwdriver || t.kind == ToolKind.DiagnosticStick || t.kind == ToolKind.InstallUsb) return 0;
                return t.priceCents * Balance.SeizureValuePercent / 100;
            }
            if (i.kind == ItemKind.Device)
            {
                var d = Content.Device(i.defId);
                return d == null ? 0 : d.priceCents * Balance.SeizureValuePercent / 100;
            }
            var p = Content.Part(i.defId);
            if (p == null) return 0;
            if (i.KnownDefective) return p.scrapCents;
            return p.priceCents * (i.used ? Balance.UsedPricePercent : 100) / 100 * Balance.SeizureValuePercent / 100;
        }

        // ------------------------------------------------------------------ bank

        public bool LoanAvailable(int index, out string reason)
        {
            var c = State.company;
            reason = "";
            if (index < 0 || index >= Balance.LoanAmountsCents.Length) { reason = "Unbekanntes Kreditangebot."; return false; }
            if (c.loanBalanceCents > 0) { reason = "Erst den laufenden Kredit tilgen."; return false; }
            if (c.dunningStage > 0) { reason = "Mit offenen Mahnungen gibt die Bank kein Geld."; return false; }
            if (c.level < Balance.LoanMinLevel[index]) { reason = $"Benötigt Firmenlevel {Balance.LoanMinLevel[index]}."; return false; }
            if (c.reputation < Balance.LoanMinReputation[index]) { reason = $"Benötigt Ruf {Balance.LoanMinReputation[index]}."; return false; }
            return true;
        }

        public static long LoanTotal(int index) => Balance.LoanAmountsCents[index] * (100 + Balance.LoanInterestPercent) / 100;
        public static long LoanRate(int index) => (LoanTotal(index) + Balance.LoanDays - 1) / Balance.LoanDays;

        CommandResult TakeLoan(int index)
        {
            if (!LoanAvailable(index, out string reason)) return CommandResult.Fail(reason);
            var c = State.company;
            long amount = Balance.LoanAmountsCents[index];
            c.loanBalanceCents = LoanTotal(index);
            c.loanInstallmentCents = LoanRate(index);
            c.loansTaken++;
            Earn(amount, "Bankkredit ausgezahlt");
            Emit(SimEventType.LoanChanged, 0, amount,
                $"Kredit über {Money.Format(amount)} ausgezahlt. Zurück: {Money.Format(c.loanBalanceCents)} in {Balance.LoanDays} Tagesraten à {Money.Format(c.loanInstallmentCents)}.", Tone.Good);
            return CommandResult.Ok();
        }

        /// <summary>Early repayment: the rest of the balance, minus half of the interest not yet due.</summary>
        public long EarlyRepayAmount()
        {
            var c = State.company;
            if (c.loanBalanceCents <= 0) return 0;
            long total = c.loanInstallmentCents * Balance.LoanDays;
            long interest = total - total * 100 / (100 + Balance.LoanInterestPercent);
            long interestLeft = interest * c.loanBalanceCents / Math.Max(1, total);
            return c.loanBalanceCents - interestLeft / 2;
        }

        CommandResult RepayLoan()
        {
            var c = State.company;
            if (c.loanBalanceCents <= 0) return CommandResult.Fail("Kein laufender Kredit.");
            long amount = EarlyRepayAmount();
            if (c.moneyCents < amount) return CommandResult.Fail($"Für die Sondertilgung fehlen {Money.Format(amount - c.moneyCents)}.");
            Spend(amount, "Kredit vorzeitig getilgt");
            c.loanBalanceCents = 0;
            Emit(SimEventType.LoanChanged, 0, amount, $"Kredit vorzeitig getilgt ({Money.Format(amount)}). Die Bank erlässt die halben Restzinsen.", Tone.Good);
            return CommandResult.Ok();
        }

        // ------------------------------------------------------------------ market

        public int MarketPercent(PartType t) => State.marketPercent.Count > (int)t ? State.marketPercent[(int)t] : 100;
        public int MarketTrend(PartType t) => MarketPercent(t) - (State.marketYesterday.Count > (int)t ? State.marketYesterday[(int)t] : 100);

        public long MarketPrice(PartDef p) => p.priceCents * MarketPercent(p.type) / 100 * (HasPerk(Perks.BuyingGroup) ? 85 : 100) / 100 / 50 * 50;
        public long UsedPrice(PartDef p) => MarketPrice(p) * Balance.UsedPricePercent / 100 / 50 * 50;

        void UpdateMarket()
        {
            for (int t = 0; t < State.marketPercent.Count; t++)
            {
                State.marketYesterday[t] = State.marketPercent[t];
                int step = NextRange(-Balance.MarketMaxDailyStep, Balance.MarketMaxDailyStep + 1);
                // gentle pull back to list price so prices do not drift to an edge forever
                if (State.marketPercent[t] > 110) step -= 2;
                if (State.marketPercent[t] < 90) step += 2;
                State.marketPercent[t] = Math.Max(Balance.MarketMinPercent, Math.Min(Balance.MarketMaxPercent, State.marketPercent[t] + step));
            }
            Emit(SimEventType.MarketChanged, 0, 0, null, Tone.Neutral);
        }

        CommandResult BuyUsed(string defId)
        {
            var part = Content.Part(defId);
            if (part == null) return CommandResult.Fail("Gebraucht gibt es nur Hardware-Teile.");
            long price = UsedPrice(part);
            if (State.company.moneyCents < price) return CommandResult.Fail("Nicht genug Geld auf dem Konto.");
            bool broken = NextRange(0, 100) < UsedDefectChance;
            Spend(price, $"Gebrauchtkauf: {part.name}");
            var item = AddItem(defId, ItemKind.Part, broken);
            item.used = true;
            return CommandResult.Ok($"{part.name} (gebraucht) gekauft. Zustand unbekannt – erst im PC zeigt sich, ob es geht.");
        }

        // ------------------------------------------------------------------ jobs

        int CountJobs(JobStatus status)
        {
            int n = 0;
            foreach (var j in State.jobs) if (j.status == status) n++;
            return n;
        }

        void OfferJob(bool forceEasy, bool introductory = false)
        {
            var c = State.company;
            var models = new List<ComputerModel>();
            foreach (var m in Content.models) if (m.minCompanyLevel <= c.level) models.Add(m);
            if (models.Count == 0) return;

            var model = models[NextRange(0, models.Count)];
            int difficulty = forceEasy ? 1 : Math.Min(3, 1 + NextRange(0, Math.Min(3, c.level + 1)));
            var faults = introductory
                ? new List<Fault> { new Fault { isOs = true, os = OsState.Corrupted } }
                : RollFaults(model, difficulty);

            bool regular = State.regulars.Count > 0 && NextRange(0, 100) < Balance.RegularCustomerChancePercent;
            float repBonus = 1f + c.reputation / 400f;
            if (regular) repBonus += Balance.RegularBudgetBonusPercent / 100f;
            if (HasPerk(Perks.MasterWorkshop)) repBonus += 0.2f;
            bool remote = !regular && c.dronePad && NextRange(0, 100) < Balance.RemoteJobChancePercent;
            if (remote) repBonus += Balance.RemoteBudgetBonusPercent / 100f;
            long budget = (long)((40_00 + FaultValue(model, faults) * 1.6f + difficulty * 25_00) * repBonus) * JobBudgetPercent / 100;
            budget = budget / 500 * 500; // round to 5 euro
            string customer = regular
                ? State.regulars[NextRange(0, State.regulars.Count)]
                : Content.customerNames[NextRange(0, Content.customerNames.Count)];
            if (remote) customer += $" ({RemoteTowns[NextRange(0, RemoteTowns.Length)]})";

            var job = new JobState
            {
                id = State.nextId++,
                customer = customer,
                regular = regular,
                introductory = introductory,
                modelId = model.id,
                symptom = Describe(model, faults),
                difficulty = difficulty,
                budgetCents = budget,
                xpReward = (30 + 20 * difficulty) * (HasPerk(Perks.MasterWorkshop) ? 125 : 100) / 100,
                status = JobStatus.Offered,
                remote = remote,
                offeredUntilMinute = State.minute + (introductory ? 24 * 60 : Balance.OfferLifetimeMinutes),
                computerId = 0,
            };
            foreach (var f in faults)
            {
                if (f.isOs) job.faultOs = f.os;
                else job.faultyParts.Add(f.part);
            }
            State.jobs.Add(job);
            Emit(SimEventType.JobOffered, job.id, budget, $"Neue Anfrage von {(regular ? "Stammkunde " : remote ? "Fernkunde " : "")}{job.customer}: {model.name}.", Tone.Neutral);
        }

        struct Fault
        {
            public bool isOs;
            public PartType part;
            public OsState os;
        }

        List<Fault> RollFaults(ComputerModel model, int difficulty)
        {
            var faults = new List<Fault>();
            var usedTypes = new HashSet<PartType>();
            bool hasOs = false;
            int count = difficulty >= 3 ? 2 : 1;
            if (difficulty == 2 && NextFloat() < 0.5f) count = 2;
            int guard = 0;
            while (faults.Count < count && guard++ < 20)
            {
                if (!hasOs && NextFloat() < 0.35f)
                {
                    var os = NextFloat() < 0.5f ? OsState.Infected : OsState.Corrupted;
                    faults.Add(new Fault { isOs = true, os = os });
                    hasOs = true;
                    continue;
                }
                var t = (PartType)NextRange(0, 6);
                if (usedTypes.Add(t)) faults.Add(new Fault { part = t });
            }
            return faults;
        }

        long FaultValue(ComputerModel model, List<Fault> faults)
        {
            long v = 0;
            foreach (var f in faults)
            {
                if (f.isOs) { v += f.os == OsState.Infected ? 35_00 : 25_00; continue; }
                var def = Content.Part(model.partIds[(int)f.part]);
                v += def != null ? def.priceCents : 30_00;
            }
            return v;
        }

        string Describe(ComputerModel model, List<Fault> faults)
        {
            // The customer describes the FIRST symptom they notice: what the boot sequence shows.
            var probe = new ComputerState { os = OsState.Ok };
            for (int i = 0; i < 6; i++)
                probe.parts.Add(new InstalledPart { slot = (PartType)i, partId = model.partIds[i] });
            foreach (var f in faults)
            {
                if (f.isOs) probe.os = f.os;
                else probe.Slot(f.part).defective = true;
            }
            string boot = BootResult(probe, out _).Replace('\n', ' ');
            string extra = faults.Count > 1 ? " Außerdem war er vorher schon komisch." : "";
            return $"\"{boot}\"{extra}";
        }

        ComputerState SpawnComputer(JobState job, int intakeSpot)
        {
            var model = Content.Model(job.modelId);
            var pc = new ComputerState
            {
                id = State.nextId++,
                modelId = model.id,
                jobId = job.id,
                os = OsState.Ok,
                area = SpotArea.Intake,
                spot = intakeSpot,
            };
            for (int i = 0; i < 6; i++)
                pc.parts.Add(new InstalledPart { slot = (PartType)i, partId = model.partIds[i] });

            pc.os = job.faultOs;
            foreach (var t in job.faultyParts) pc.Slot(t).defective = true;
            State.computers.Add(pc);
            return pc;
        }

        int FreeSpot(SpotArea area, int count)
        {
            for (int i = 0; i < count; i++) if (State.ComputerAt(area, i) == null) return i;
            return -1;
        }

        // ------------------------------------------------------------------ company

        public bool HasTool(ToolKind kind)
        {
            var def = Content.ToolOfKind(kind);
            if (def == null) return false;
            foreach (var i in State.inventory) if (i.kind == ItemKind.Tool && i.defId == def.id) return true;
            return false;
        }

        InventoryItem AddItem(string defId, ItemKind kind, bool defective)
        {
            var item = new InventoryItem { uid = State.nextId++, defId = defId, kind = kind, defective = defective };
            State.inventory.Add(item);
            Emit(SimEventType.InventoryChanged, item.uid, 0, null, Tone.Neutral);
            return item;
        }

        void Earn(long cents, string reason, bool log = true)
        {
            State.company.moneyCents += cents;
            State.stats.earnedCents += cents;
            if (log) Log($"+{Money.Format(cents)} {reason}");
            Emit(SimEventType.MoneyChanged, 0, cents, reason, Tone.Good);
        }

        void Spend(long cents, string reason)
        {
            State.company.moneyCents -= cents;
            State.stats.spentCents += cents;
            Log($"-{Money.Format(cents)} {reason}");
            Emit(SimEventType.MoneyChanged, 0, -cents, reason, Tone.Neutral);
        }

        void AddReputation(int delta)
        {
            State.company.reputation = Math.Max(0, Math.Min(100, State.company.reputation + delta));
        }

        void GainXp(int xp)
        {
            var c = State.company;
            c.xp += xp;
            Emit(SimEventType.XpGained, 0, xp, null, Tone.Good);
            while (c.xp >= Balance.XpForLevel(c.level + 1))
            {
                c.level++;
                Emit(SimEventType.LevelUp, 0, c.level, $"Firmenlevel {c.level} erreicht!", Tone.Good);
            }
        }

        void Log(string text)
        {
            State.log.Add(new LogEntry { minute = State.minute, text = text });
            if (State.log.Count > 60) State.log.RemoveAt(0);
        }

        void Emit(SimEventType type, int id, long amount, string text, Tone tone)
        {
            if (!string.IsNullOrEmpty(text) && type != SimEventType.MoneyChanged) Log(text);
            Changed?.Invoke(new SimEvent { type = type, id = id, amount = amount, text = text, tone = tone });
        }

        // ------------------------------------------------------------------ deterministic RNG (xorshift32, state saved)

        uint NextU()
        {
            uint x = State.rng;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            State.rng = x == 0 ? 0x9E3779B9u : x;
            return State.rng;
        }

        int NextRange(int minInclusive, int maxExclusive) =>
            maxExclusive <= minInclusive ? minInclusive : minInclusive + (int)(NextU() % (uint)(maxExclusive - minInclusive));

        float NextFloat() => (NextU() & 0xFFFFFF) / (float)0x1000000;
    }
}
