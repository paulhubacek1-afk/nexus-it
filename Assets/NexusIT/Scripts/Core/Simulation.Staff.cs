using System;
using System.Collections.Generic;

namespace NexusIT.Core
{
    /// <summary>
    /// Phase 4: staff. Applicants arrive every morning. Technicians take accepted jobs from the intake shelf,
    /// repair them at their own workbench (buying missing parts at market price) and put them on the pickup shelf.
    /// Server admins keep the server room running. Everyone has skill, pace, salary, motivation and fatigue.
    /// </summary>
    public sealed partial class Simulation
    {
        static readonly string[] FirstNames =
            { "Lena", "Jonas", "Mia", "Felix", "Sara", "Tim", "Aylin", "Lukas", "Nina", "Deniz", "Paul", "Emma", "Can", "Hannah", "Milan", "Lea", "Ben", "Zoe" };
        static readonly string[] LastNames =
            { "Berger", "Kaya", "Wagner", "Novak", "Huber", "Schmid", "Yilmaz", "Bauer", "Gruber", "Hofer", "Petrovic", "Lang", "Fischer", "Wolf", "Brandl" };

        public bool StaffUnlocked => State.company.level >= Balance.StaffMinLevel;

        public List<int> WorkbenchSpotList()
        {
            var list = new List<int> { 0 };
            if (State.company.garageLevel >= 2) list.Add(1);
            foreach (var f in F.furniture) if (f.spot >= 2) list.Add(f.spot);
            return list;
        }

        public int TechnicianCount
        {
            get { int n = 0; foreach (var e in State.employees) if (e.role == EmployeeRole.Technician) n++; return n; }
        }

        public bool HasAdminOnDuty
        {
            get
            {
                foreach (var e in State.employees)
                    if (e.role == EmployeeRole.ServerAdmin && e.status != EmployeeStatus.OffDuty && e.status != EmployeeStatus.Training) return true;
                return false;
            }
        }

        public bool HasAdmin
        {
            get { foreach (var e in State.employees) if (e.role == EmployeeRole.ServerAdmin) return true; return false; }
        }

        /// <summary>A workbench a new technician can have: not the player's last bench, nobody's yet, no PC on it.</summary>
        public int FreeTechBench()
        {
            var benches = WorkbenchSpotList();
            if (TechnicianCount >= benches.Count - 1) return -1;
            for (int i = benches.Count - 1; i >= 0; i--)
            {
                int b = benches[i];
                if (State.BenchOwner(b) == null && State.ComputerAt(SpotArea.Workbench, b) == null) return b;
            }
            return -1;
        }

        public bool CanHire(EmployeeState a, out string reason)
        {
            reason = null;
            if (!StaffUnlocked) { reason = $"Personal ab Firmenlevel {Balance.StaffMinLevel}."; return false; }
            if (a.role == EmployeeRole.Technician && FreeTechBench() < 0)
            {
                reason = "Keine freie Werkbank (eine bleibt immer für dich; leere Werkbank nötig).";
                return false;
            }
            if (a.role == EmployeeRole.Developer && DeveloperCount >= DevDesks.Count)
            {
                reason = "Kein freier Entwickler-Arbeitsplatz (Ausbau → Einrichtung).";
                return false;
            }
            if (a.role == EmployeeRole.ServerAdmin)
            {
                if (State.company.garageLevel < Balance.AdminMinGarageLevel) { reason = "Admins erst mit Serverraum (Anbau)."; return false; }
                if (HasAdmin) { reason = "Ein Admin reicht für diesen Serverraum."; return false; }
            }
            if (State.company.debtCents > 0) { reason = "Mit offenen Schulden fängt hier niemand an."; return false; }
            if (State.company.moneyCents < a.salaryCents) { reason = $"Mindestens ein Tageslohn ({Money.Format(a.salaryCents)}) muss auf dem Konto sein."; return false; }
            return true;
        }

        public static string RoleName(EmployeeRole r) => r == EmployeeRole.ServerAdmin ? "Serveradmin" : r == EmployeeRole.Developer ? "Entwickler" : "IT-Techniker";

        public static string StatusText(EmployeeState e)
        {
            switch (e.status)
            {
                case EmployeeStatus.OffDuty: return "Feierabend";
                case EmployeeStatus.Idle: return e.role == EmployeeRole.ServerAdmin ? "überwacht die Server" : e.role == EmployeeRole.Developer ? "wartet auf ein Projekt" : "wartet auf Aufträge";
                case EmployeeStatus.Working:
                    if (e.role == EmployeeRole.Developer) return "programmiert";
                    return e.workTotal > 0 ? $"repariert ({(int)(e.workDone / e.workTotal * 100)} %)" : "arbeitet";
                case EmployeeStatus.Resting: return "macht Pause";
                case EmployeeStatus.Training: return "in Schulung";
                case EmployeeStatus.Blocked: return string.IsNullOrEmpty(e.note) ? "kommt nicht weiter" : e.note;
            }
            return "";
        }

        /// <summary>Promotion needs the XP of the next rank.</summary>
        public bool CanPromote(EmployeeState e, out string reason)
        {
            reason = null;
            if (e.rank + 1 >= Balance.Ranks.Length) { reason = "Höchste Stufe erreicht."; return false; }
            int need = Balance.RankXp[e.rank + 1];
            if (e.xp < need) { reason = $"Braucht {need} Erfahrung (hat {e.xp})."; return false; }
            return true;
        }

        public long TrainingCost(EmployeeState e) => Balance.TrainingCost(e.skill) * (HasPerk(Perks.StaffDevelopment) ? 70 : 100) / 100;

        public int StaffXpForNextRank(EmployeeState e) => e.rank + 1 < Balance.RankXp.Length ? Balance.RankXp[e.rank + 1] : e.xp;

        // ------------------------------------------------------------------ commands

        CommandResult Hire(int applicantId)
        {
            EmployeeState a = null;
            foreach (var x in State.applicants) if (x.id == applicantId) a = x;
            if (a == null) return CommandResult.Fail("Diese Bewerbung ist nicht mehr da.");
            if (!CanHire(a, out var reason)) return CommandResult.Fail(reason);

            State.applicants.Remove(a);
            if (a.role == EmployeeRole.Technician) a.bench = FreeTechBench();
            a.hiredMinute = State.minute;
            a.status = OnDuty ? EmployeeStatus.Idle : EmployeeStatus.OffDuty;
            State.employees.Add(a);
            Emit(SimEventType.StaffChanged, a.id, 1,
                $"{a.name} fängt als {RoleName(a.role)} an" + (a.role == EmployeeRole.Technician ? $" (Werkbank {a.bench + 1})." : "."), Tone.Good);
            return CommandResult.Ok();
        }

        CommandResult Fire(int id)
        {
            var e = State.Employee(id);
            if (e == null) return CommandResult.Fail("Mitarbeiter nicht gefunden.");
            Leave(e, $"{e.name} wurde entlassen.", Tone.Neutral);
            return CommandResult.Ok();
        }

        CommandResult Train(int id)
        {
            var e = State.Employee(id);
            if (e == null) return CommandResult.Fail("Mitarbeiter nicht gefunden.");
            if (e.skill >= Balance.MaxSkill) return CommandResult.Fail("Mehr lernt man in keinem Kurs.");
            if (e.status == EmployeeStatus.Training) return CommandResult.Fail("Ist schon in einer Schulung.");
            if (e.computerId != 0) return CommandResult.Fail("Erst den laufenden Auftrag fertig machen lassen.");
            long cost = TrainingCost(e);
            if (State.company.moneyCents < cost) return CommandResult.Fail($"Die Schulung kostet {Money.Format(cost)}.");
            Spend(cost, $"Schulung für {e.name}");
            e.skill++;
            e.motivation = Math.Min(100f, e.motivation + 10f);
            e.status = EmployeeStatus.Training;
            e.busyUntilMinute = State.minute + Balance.TrainingMinutes;
            Emit(SimEventType.StaffChanged, e.id, 0, $"{e.name} ist {Balance.TrainingMinutes / 60} Stunden auf Schulung (Fähigkeit jetzt {e.skill}).", Tone.Good);
            return CommandResult.Ok();
        }

        CommandResult Promote(int id)
        {
            var e = State.Employee(id);
            if (e == null) return CommandResult.Fail("Mitarbeiter nicht gefunden.");
            if (!CanPromote(e, out var reason)) return CommandResult.Fail(reason);
            e.rank++;
            e.salaryCents = e.salaryCents * (100 + Balance.PromotionSalaryPercent) / 100 / 50 * 50;
            e.motivation = Math.Min(100f, e.motivation + 25f);
            e.speedPercent += 5;
            Emit(SimEventType.StaffChanged, e.id, 0,
                $"{e.name} ist jetzt {Balance.Ranks[e.rank]}. Neues Gehalt: {Money.Format(e.salaryCents)} pro Tag.", Tone.Good);
            return CommandResult.Ok();
        }

        // ------------------------------------------------------------------ daily

        void StaffMorning()
        {
            // Salaries
            long total = 0;
            foreach (var e in State.employees) total += e.salaryCents;
            if (total > 0)
            {
                if (State.company.moneyCents >= total)
                {
                    Spend(total, $"Gehälter ({State.employees.Count} Mitarbeiter)");
                    foreach (var e in State.employees) e.motivation = Math.Min(100f, e.motivation + 4f);
                }
                else
                {
                    MissedPayment(total, "Die Gehälter");
                    StaffShock(Balance.UnpaidMotivationLoss, "das ausbleibende Gehalt");
                }
            }
            // A worn-out team the day before costs mood.
            foreach (var e in State.employees.ToArray())
            {
                if (e.fatigue > 70f) e.motivation -= 6f;
                e.fatigue = Math.Max(0f, e.fatigue - 60f);
                if (e.motivation <= 0f) Leave(e, $"{e.name} hat gekündigt: keine Lust mehr auf diesen Laden.", Tone.Bad);
            }
            RefreshApplicants();
        }

        void StaffShock(int loss, string cause)
        {
            if (State.employees.Count == 0) return;
            foreach (var e in State.employees.ToArray())
            {
                e.motivation -= loss;
                if (e.motivation <= 0f) Leave(e, $"{e.name} hat wegen {cause} gekündigt.", Tone.Bad);
            }
            if (State.employees.Count > 0)
                Emit(SimEventType.StaffChanged, 0, 0, $"Die Stimmung im Team ist wegen {cause} im Keller.", Tone.Warning);
        }

        void RefreshApplicants()
        {
            if (!StaffUnlocked) { State.applicants.Clear(); return; }
            State.applicants.Clear();
            State.applicantsDay = State.Day;
            for (int i = 0; i < Balance.ApplicantCount; i++)
            {
                var role = i == Balance.ApplicantCount - 1 && State.company.garageLevel >= Balance.AdminMinGarageLevel
                    ? EmployeeRole.ServerAdmin : EmployeeRole.Technician;
                // With developer desks, the middle applicant is a developer (phase 7).
                if (i == 1 && DevDesks.Count > 0) role = EmployeeRole.Developer;
                State.applicants.Add(MakeApplicant(role));
            }
            Emit(SimEventType.StaffChanged, 0, 0, null, Tone.Neutral);
        }

        EmployeeState MakeApplicant(EmployeeRole role)
        {
            // Better reputation attracts better people.
            int maxSkill = 2 + State.company.reputation / 30;
            int skill = Math.Max(1, Math.Min(Balance.MaxSkill, NextRange(1, maxSkill + 1)));
            int speed = NextRange(80, 131);
            long salary = Balance.Salary(role, skill) + (speed - 100) * 30;   // fast people cost a bit more
            return new EmployeeState
            {
                id = State.nextId++,
                name = FirstNames[NextRange(0, FirstNames.Length)] + " " + LastNames[NextRange(0, LastNames.Length)],
                role = role,
                skill = skill,
                speedPercent = speed,
                salaryCents = Math.Max(20_00, salary / 50 * 50),
                motivation = NextRange(55, 86),
                fatigue = 0f,
                status = EmployeeStatus.OffDuty,
            };
        }

        void Leave(EmployeeState e, string text, Tone tone)
        {
            ReleaseComputer(e);
            State.employees.Remove(e);
            Emit(SimEventType.StaffChanged, e.id, -1, text, tone);
        }

        /// <summary>An unfinished PC goes back to the intake shelf (or stays on the bench if the shelf is full).</summary>
        void ReleaseComputer(EmployeeState e)
        {
            var pc = e.computerId != 0 ? State.Computer(e.computerId) : null;
            e.computerId = 0;
            e.workDone = e.workTotal = 0f;
            if (pc == null || pc.area != SpotArea.Workbench) return;
            int spot = FreeSpot(SpotArea.Intake, Balance.IntakeSpots);
            if (spot < 0) return;
            pc.area = SpotArea.Intake;
            pc.spot = spot;
            Emit(SimEventType.ComputerMoved, pc.id, 0, null, Tone.Neutral);
        }

        bool OnDuty
        {
            get { int h = State.HourOfDay; return h >= Balance.WorkStartHour && h < Balance.WorkEndHour; }
        }

        // ------------------------------------------------------------------ per minute

        void StaffMinute()
        {
            if (State.applicantsDay == 0 && StaffUnlocked) RefreshApplicants();   // first time the level is reached
            if (State.employees.Count == 0) return;
            bool duty = OnDuty;
            foreach (var e in State.employees.ToArray())
            {
                var before = e.status;
                if (e.status == EmployeeStatus.Training || e.status == EmployeeStatus.Resting)
                {
                    if (e.status == EmployeeStatus.Resting) e.fatigue = Math.Max(0f, e.fatigue - 1f);
                    if (State.minute < e.busyUntilMinute) continue;
                    e.status = duty ? EmployeeStatus.Idle : EmployeeStatus.OffDuty;
                }
                if (!duty)
                {
                    if (e.status != EmployeeStatus.OffDuty)
                    {
                        e.status = EmployeeStatus.OffDuty;   // work is paused, the PC stays on the bench
                        Emit(SimEventType.StaffChanged, e.id, 0, null, Tone.Neutral);
                    }
                    continue;
                }
                if (e.status == EmployeeStatus.OffDuty) e.status = e.computerId != 0 ? EmployeeStatus.Working : EmployeeStatus.Idle;

                if (e.role == EmployeeRole.Technician) TechnicianMinute(e);
                else if (e.role == EmployeeRole.Developer) DeveloperMinute(e);
                else AdminMinute(e);

                if (e.status != before) Emit(SimEventType.StaffChanged, e.id, 0, null, Tone.Neutral);
            }
        }

        void TechnicianMinute(EmployeeState e)
        {
            if (e.fatigue >= Balance.RestAtFatigue)
            {
                e.status = EmployeeStatus.Resting;
                e.busyUntilMinute = State.minute + Balance.RestMinutes;
                return;
            }

            var pc = e.computerId != 0 ? State.Computer(e.computerId) : null;
            if (pc == null || pc.area != SpotArea.Workbench || pc.spot != e.bench)
            {
                // The job failed, or the player took the PC away.
                e.computerId = 0;
                e.workDone = e.workTotal = 0f;
                pc = ClaimJob(e);
                if (pc == null) { e.status = EmployeeStatus.Idle; return; }
            }

            var job = State.Job(pc.jobId);
            if (job == null) { e.computerId = 0; e.status = EmployeeStatus.Idle; return; }

            if (job.status == JobStatus.Repaired)
            {
                // Finished, waiting for room on the pickup shelf.
                if (!TryHandOver(e, pc, job)) { e.status = EmployeeStatus.Blocked; e.note = "Abholregal voll"; }
                return;
            }

            e.status = EmployeeStatus.Working;
            e.note = "";
            e.workDone += Pace(e) * (HasPerk(Perks.StaffDevelopment) ? 1.1f : 1f) * (HasResearch(SoftwareCatalog.AiDiagnosis) ? 1.15f : 1f);
            e.fatigue = Math.Min(100f, e.fatigue + Balance.FatiguePerWorkMinute);
            if (e.workDone < e.workTotal) return;

            // Mistakes: less skilled people need a second go now and then.
            int mistakePercent = (Balance.MaxSkill + 1 - e.skill) * 4;
            if (NextRange(0, 100) < mistakePercent)
            {
                e.workTotal += e.workTotal * 0.3f;
                Emit(SimEventType.Notice, e.id, 0, $"{e.name}: Funktionstest fehlgeschlagen, sucht weiter.", Tone.Warning);
                return;
            }
            if (!RepairAsEmployee(e, pc, job, out var problem))
            {
                e.status = EmployeeStatus.Blocked;
                if (e.note != problem) Emit(SimEventType.Notice, e.id, 0, $"{e.name} kommt nicht weiter: {problem}", Tone.Warning);
                e.note = problem;
                e.workDone = e.workTotal - 30f;   // tries again in about half an hour
                return;
            }
            e.xp += 10 * job.difficulty;
            e.jobsDone++;
            TryHandOver(e, pc, job);
        }

        /// <summary>Work units per minute: personal pace, mood and tiredness.</summary>
        public static float Pace(EmployeeState e)
        {
            float mood = 0.55f + e.motivation / 100f * 0.6f;      // 0.55 .. 1.15
            float tired = 1f - e.fatigue / 100f * 0.4f;            // 1 .. 0.6
            return e.speedPercent / 100f * mood * tired;
        }

        ComputerState ClaimJob(EmployeeState e)
        {
            ComputerState best = null;
            long bestDeadline = long.MaxValue;
            foreach (var pc in State.computers)
            {
                if (pc.area != SpotArea.Intake) continue;
                var j = State.Job(pc.jobId);
                if (j == null || j.status != JobStatus.Accepted) continue;
                if (j.deadlineMinute < bestDeadline) { bestDeadline = j.deadlineMinute; best = pc; }
            }
            if (best == null) return null;
            if (State.ComputerAt(SpotArea.Workbench, e.bench) != null) { e.note = "Werkbank belegt"; return null; }

            int faults = 0;
            foreach (var p in best.parts) if (p.IsEmpty || p.defective) faults++;
            if (best.os != OsState.Ok) faults++;
            best.area = SpotArea.Workbench;
            best.spot = e.bench;
            best.caseOpen = true;
            e.computerId = best.id;
            e.workDone = 0f;
            e.workTotal = (Balance.RepairBaseMinutes + Balance.RepairMinutesPerFault * Math.Max(1, faults)) * (1.3f - e.skill * 0.1f);
            var job = State.Job(best.jobId);
            Emit(SimEventType.ComputerMoved, best.id, 0, null, Tone.Neutral);
            Emit(SimEventType.ComputerChanged, best.id, 0, null, Tone.Neutral);
            Emit(SimEventType.Notice, e.id, 0, $"{e.name} übernimmt den Auftrag von {job.customer}.", Tone.Neutral);
            return best;
        }

        /// <summary>Swap every bad part (stock first, otherwise bought at market price) and fix the OS.</summary>
        bool RepairAsEmployee(EmployeeState e, ComputerState pc, JobState job, out string problem)
        {
            problem = null;
            if (pc.os == OsState.Infected && !HasTool(ToolKind.AntivirusUsb)) { problem = "Antivirus-USB fehlt"; return false; }
            if ((pc.os == OsState.Missing || pc.os == OsState.Corrupted) && !HasTool(ToolKind.InstallUsb)) { problem = "Installations-USB fehlt"; return false; }

            var model = Content.Model(pc.modelId);
            // Plan first, so nothing is half done when the money runs out.
            var plan = new List<(InstalledPart slot, InventoryItem stock, PartDef buy)>();
            long cost = 0;
            var reserved = new HashSet<int>();
            foreach (var p in pc.parts)
            {
                if (!p.IsEmpty && !p.defective) continue;
                bool needsTier = p.slot == PartType.Cpu || p.slot == PartType.Ram;
                int tier = model != null ? model.boardTier : 0;
                InventoryItem stock = null;
                foreach (var i in State.inventory)
                {
                    if (i.kind != ItemKind.Part || i.defective || i.used || reserved.Contains(i.uid)) continue;
                    var d = Content.Part(i.defId);
                    if (d == null || d.type != p.slot || (needsTier && d.tier != tier)) continue;
                    stock = i;
                    break;
                }
                if (stock != null) { reserved.Add(stock.uid); plan.Add((p, stock, null)); continue; }
                PartDef cheapest = null;
                foreach (var d in Content.parts)
                {
                    if (d.type != p.slot || (needsTier && d.tier != tier)) continue;
                    if (cheapest == null || MarketPrice(d) < MarketPrice(cheapest)) cheapest = d;
                }
                if (cheapest == null) { problem = $"kein passendes Teil für {PartTypeNames.German(p.slot)}"; return false; }
                cost += MarketPrice(cheapest);
                plan.Add((p, null, cheapest));
            }
            if (cost > State.company.moneyCents) { problem = $"zu wenig Geld für Ersatzteile ({Money.Format(cost)})"; return false; }

            foreach (var (slot, stock, buy) in plan)
            {
                if (!slot.IsEmpty) AddItem(slot.partId, ItemKind.Part, true);    // the broken part goes to the scrap pile
                if (stock != null) { State.inventory.Remove(stock); slot.partId = stock.defId; }
                else { Spend(MarketPrice(buy), $"Ersatzteil für {job.customer}: {buy.name}"); slot.partId = buy.id; }
                slot.defective = false;
                slot.diagnosed = true;
                if (!job.fixedParts.Contains(slot.slot)) job.fixedParts.Add(slot.slot);
                State.stats.partsSwapped++;
            }
            pc.os = OsState.Ok;
            pc.osDiagnosed = true;
            pc.caseOpen = false;
            pc.lastTestResult = BootResult(pc, out bool ok);
            pc.passedTest = ok;
            if (!ok) { problem = "Gerät startet trotzdem nicht"; return false; }
            job.status = JobStatus.Repaired;
            if (plan.Count > 0) Emit(SimEventType.InventoryChanged, 0, 0, null, Tone.Neutral);
            Emit(SimEventType.ComputerChanged, pc.id, 0, null, Tone.Neutral);
            return true;
        }

        bool TryHandOver(EmployeeState e, ComputerState pc, JobState job)
        {
            int spot = FreeSpot(SpotArea.Pickup, Balance.PickupSpots);
            if (spot < 0) return false;
            pc.area = SpotArea.Pickup;
            pc.spot = spot;
            e.computerId = 0;
            e.workDone = e.workTotal = 0f;
            e.status = EmployeeStatus.Idle;
            e.note = "";
            Emit(SimEventType.ComputerMoved, pc.id, 0, null, Tone.Neutral);
            Emit(SimEventType.Notice, e.id, 0, $"{e.name} hat das Gerät von {job.customer} repariert.", Tone.Good);
            Deliver(job, pc);
            return true;
        }

        /// <summary>
        /// The admin watches the server room: after a blown fuse they pull the newest server until the load fits
        /// and switch the breaker back on. Hosting pays more and power costs less while an admin is employed (see PayHosting/BillEnergy).
        /// </summary>
        void AdminMinute(EmployeeState e)
        {
            e.status = EmployeeStatus.Idle;
            e.fatigue = Math.Min(100f, e.fatigue + Balance.FatiguePerWorkMinute * 0.5f);
            if (!F.breakerTripped || State.minute % 10 != 0) return;
            var pulled = new List<string>();
            while (PowerLoad > CircuitCapacity)
            {
                RackDevice newest = null;
                foreach (var d in F.devices)
                {
                    var def = Content.Device(d.defId);
                    if (def != null && def.kind == DeviceKind.Server && (newest == null || d.uid > newest.uid)) newest = d;
                }
                if (newest == null) break;
                pulled.Add(Content.ItemName(newest.defId));
                RemoveDevice(newest.uid);
            }
            if (PowerLoad > CircuitCapacity) return;
            F.breakerTripped = false;
            UpdateNetwork();
            e.xp += 5;
            Emit(SimEventType.PowerChanged, 0, 1,
                $"{e.name} hat die Sicherung wieder eingeschaltet" + (pulled.Count > 0 ? $" und wegen Überlast ausgebaut: {string.Join(", ", pulled)}." : "."), Tone.Good);
        }
    }
}
