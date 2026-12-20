using System;
using System.Collections.Generic;

namespace NexusIT.Core
{
    /// <summary>
    /// Phase 7: a software studio in the annex. Developers at desks work on one task at a time (a product, an update,
    /// or NEXUS Guard research). Released products sell every morning, less each day until an update.
    /// NEXUS Guard earns licence fees from game studios; its detection rate erodes as cheat makers adapt, and strict
    /// settings cause false positives. GPU clusters run the AI lab's research, step by step up to NEXUS AI.
    /// </summary>
    public sealed partial class Simulation
    {
        SoftwareState SW => State.software;

        // ------------------------------------------------------------------ team

        public List<PlacedFurniture> DevDesks
        {
            get
            {
                var list = new List<PlacedFurniture>();
                foreach (var f in F.furniture)
                {
                    var def = Content.Furniture(f.defId);
                    if (def != null && def.kind == FurnitureKind.DevDesk) list.Add(f);
                }
                return list;
            }
        }

        public int DeveloperCount
        {
            get { int n = 0; foreach (var e in State.employees) if (e.role == EmployeeRole.Developer) n++; return n; }
        }

        /// <summary>The desk a developer works at: the n-th developer gets the n-th desk.</summary>
        public PlacedFurniture DeveloperDesk(EmployeeState dev)
        {
            var desks = DevDesks;
            int i = 0;
            foreach (var e in State.employees)
            {
                if (e.role != EmployeeRole.Developer) continue;
                if (e == dev) return i < desks.Count ? desks[i] : null;
                i++;
            }
            return null;
        }

        public float DevPointsPerHour(EmployeeState e) =>
            (Balance.DevPointsBase + Balance.DevPointsPerSkill * e.skill) * e.speedPercent / 100f * (HasPerk(Perks.StaffDevelopment) ? 1.1f : 1f);

        /// <summary>Team output per work hour (developers with a desk).</summary>
        public float TeamPointsPerHour
        {
            get
            {
                float sum = 0f;
                foreach (var e in State.employees)
                    if (e.role == EmployeeRole.Developer && DeveloperDesk(e) != null) sum += DevPointsPerHour(e);
                return sum;
            }
        }

        public string TaskName(DevTask t)
        {
            switch (t.kind)
            {
                case DevTaskKind.Update: return $"Update für {SoftwareCatalog.Get(t.defId)?.name}";
                case DevTaskKind.Signatures: return "NEXUS Guard: neue Cheat-Signaturen";
                case DevTaskKind.Heuristics: return "NEXUS Guard: bessere Verhaltens-Erkennung";
                default: return SoftwareCatalog.Get(t.defId)?.name ?? "Projekt";
            }
        }

        void DeveloperMinute(EmployeeState e)
        {
            if (e.fatigue >= Balance.RestAtFatigue)
            {
                e.status = EmployeeStatus.Resting;
                e.busyUntilMinute = State.minute + Balance.RestMinutes;
                return;
            }
            if (DeveloperDesk(e) == null) { e.status = EmployeeStatus.Blocked; e.note = "kein freier Arbeitsplatz"; return; }
            if (!SW.hasTask) { e.status = EmployeeStatus.Idle; e.note = ""; return; }

            e.status = EmployeeStatus.Working;
            e.note = "";
            float work = DevPointsPerHour(e) / 60f;
            var t = SW.task;
            t.progress += work;
            t.skillWork += work * e.skill;
            e.fatigue = Math.Min(100f, e.fatigue + Balance.FatiguePerWorkMinute * 0.8f);
            if (State.minute % 60 == 0) e.xp += 2;
            if (t.progress >= t.required) FinishTask();
        }

        // ------------------------------------------------------------------ commands

        bool TeamBusy(out CommandResult fail)
        {
            fail = default;
            if (DeveloperCount == 0) { fail = CommandResult.Fail("Erst Entwickler einstellen (Personal) und Arbeitsplätze aufstellen (Ausbau)."); return true; }
            if (SW.hasTask) { fail = CommandResult.Fail($"Das Team arbeitet schon an: {TaskName(SW.task)}."); return true; }
            return false;
        }

        public SoftwareProduct Product(string defId)
        {
            foreach (var p in SW.products) if (p.defId == defId) return p;
            return null;
        }

        public long UpdateCost(SoftwareDef def) => def.costCents * Balance.UpdateCostPercent / 100;

        CommandResult StartSoftware(string defId)
        {
            var def = SoftwareCatalog.Get(defId);
            if (def == null || def.id == SoftwareCatalog.NexusAi) return CommandResult.Fail("Unbekanntes Produkt.");
            if (State.company.level < def.minLevel) return CommandResult.Fail($"Benötigt Firmenlevel {def.minLevel}.");
            if (TeamBusy(out var fail)) return fail;
            var released = Product(defId);
            if (def.antiCheat && released != null) return CommandResult.Fail("NEXUS Guard wird über Signaturen und Erkennung verbessert, nicht über Updates.");
            long cost = released != null ? UpdateCost(def) : def.costCents;
            if (State.company.moneyCents < cost) return CommandResult.Fail($"Benötigt {Money.Format(cost)}.");
            Spend(cost, released != null ? $"Update-Start: {def.name}" : $"Projektstart: {def.name}");
            SW.task = new DevTask
            {
                kind = released != null ? DevTaskKind.Update : DevTaskKind.Product,
                defId = defId,
                required = released != null ? def.devPoints * Balance.UpdatePercentOfDev / 100f : def.devPoints,
            };
            SW.hasTask = true;
            Emit(SimEventType.SoftwareChanged, 0, 1, $"Das Team beginnt: {TaskName(SW.task)}.", Tone.Good);
            return CommandResult.Ok();
        }

        CommandResult StartGuardTask(int kind)
        {
            if (Product(SoftwareCatalog.Guard) == null) return CommandResult.Fail("Erst NEXUS Guard entwickeln.");
            if (TeamBusy(out var fail)) return fail;
            float points;
            if (kind == 1)
            {
                if (SW.heuristicLevel >= Balance.GuardHeuristicPoints.Length) return CommandResult.Fail("Die Verhaltens-Erkennung ist ausgereizt. Mehr geht nur mit dem KI-Labor.");
                points = Balance.GuardHeuristicPoints[SW.heuristicLevel];
            }
            else
            {
                if (SW.detection >= GuardCap - 0.5f) return CommandResult.Fail("Die Signaturen sind aktuell. Für mehr Erkennung braucht es bessere Verhaltens-Erkennung.");
                points = Balance.GuardSignaturePoints;
            }
            SW.task = new DevTask { kind = kind == 1 ? DevTaskKind.Heuristics : DevTaskKind.Signatures, defId = SoftwareCatalog.Guard, required = points };
            SW.hasTask = true;
            Emit(SimEventType.SoftwareChanged, 0, 1, $"Das Team beginnt: {TaskName(SW.task)}.", Tone.Good);
            return CommandResult.Ok();
        }

        void FinishTask()
        {
            var t = SW.task;
            SW.hasTask = false;
            var def = SoftwareCatalog.Get(t.defId);
            float avgSkill = t.progress > 0 ? t.skillWork / t.progress : 1f;
            switch (t.kind)
            {
                case DevTaskKind.Product:
                {
                    int quality = Math.Max(30, Math.Min(100, (int)(40 + avgSkill * 10) + NextRange(-8, 9) + 0));
                    SW.products.Add(new SoftwareProduct { defId = t.defId, quality = quality, lastUpdateDay = State.Day });
                    GainXp(def.devPoints / 4);
                    if (def.antiCheat)
                    {
                        SW.detection = Balance.GuardStartDetection;
                        RefreshGuardOffers();
                        Emit(SimEventType.SoftwareChanged, 0, 2,
                            $"NEXUS Guard ist fertig! Geschätzte Erkennungsrate {SW.detection:0} %. Spielestudios können jetzt Lizenzen kaufen – " +
                            "aber Cheat-Entwickler schlafen nicht: Die Erkennung muss laufend gepflegt werden.", Tone.Good);
                    }
                    else
                        Emit(SimEventType.SoftwareChanged, 0, 2, $"{def.name} 1.0 ist veröffentlicht! Qualität {quality} %. Die Verkäufe laufen jeden Morgen ein.", Tone.Good);
                    break;
                }
                case DevTaskKind.Update:
                {
                    var p = Product(t.defId);
                    if (p == null) break;
                    p.version++;
                    p.quality = Math.Min(100, p.quality + 5);
                    p.lastUpdateDay = State.Day;
                    GainXp(def.devPoints / 10);
                    Emit(SimEventType.SoftwareChanged, 0, 1, $"{def.name} {p.version}.0 ist draußen: Qualität {p.quality} %, die Verkäufe ziehen wieder an.", Tone.Good);
                    break;
                }
                case DevTaskKind.Signatures:
                    SW.detection = Math.Min(GuardCap, SW.detection + Balance.GuardSignatureGain);
                    GainXp(10);
                    Emit(SimEventType.SoftwareChanged, 0, 1, $"Neue Cheat-Signaturen ausgeliefert. Geschätzte Erkennungsrate jetzt {SW.detection:0} %.", Tone.Good);
                    break;
                case DevTaskKind.Heuristics:
                    SW.heuristicLevel++;
                    GainXp(40);
                    Emit(SimEventType.SoftwareChanged, 0, 1, $"Bessere Verhaltens-Erkennung: NEXUS Guard kann jetzt bis zu {GuardCap} % erreichen (mit aktuellen Signaturen).", Tone.Good);
                    break;
            }
        }

        // ------------------------------------------------------------------ sales

        public long DailySales(SoftwareProduct p)
        {
            var def = SoftwareCatalog.Get(p.defId);
            if (def == null || def.antiCheat) return 0;
            int days = Math.Max(0, State.Day - (int)p.lastUpdateDay);
            float floor = def.id == SoftwareCatalog.NexusAi ? Balance.AiSalesFloor : Balance.SalesFloor;
            float decay = Math.Max(floor, (float)Math.Pow(Balance.SalesDecayPerDay, days));
            return (long)(def.baseDailyCents * p.quality / 100f * decay * SoftwareCompetition(p)) / 50 * 50;
        }

        void SoftwareMorning()
        {
            foreach (var p in SW.products)
            {
                long sales = DailySales(p);
                if (sales <= 0) continue;
                p.earnedCents += sales;
                Earn(sales, $"Softwareverkäufe: {SoftwareCatalog.Get(p.defId)?.name} {p.version}.0");
            }
            if (Product(SoftwareCatalog.Guard) != null) GuardMorning();
        }

        // ------------------------------------------------------------------ NEXUS Guard

        public int GuardCap => Balance.GuardCaps[Math.Min(SW.heuristicLevel, Balance.GuardCaps.Length - 1)] + (HasResearch(SoftwareCatalog.AiGuard) ? Balance.GuardAiCapBonus : 0);

        /// <summary>Estimated share of cheaters caught, including the strictness setting. Never 100 %.</summary>
        public float GuardEffectiveDetection => Math.Min(97f, SW.detection + SW.strictness * Balance.StrictnessDetectionBonus);

        CommandResult SetStrictness(int level)
        {
            if (level < 0 || level > 2) return CommandResult.Fail("Unbekannte Stufe.");
            SW.strictness = level;
            Emit(SimEventType.SoftwareChanged, 0, 0, null, Tone.Neutral);
            return CommandResult.Ok($"NEXUS Guard: Einstellung „{SoftwareCatalog.StrictnessNames[level]}“.");
        }

        CommandResult AcceptGuardClient(int id)
        {
            GuardClient o = null;
            foreach (var x in SW.offers) if (x.id == id) o = x;
            if (o == null) return CommandResult.Fail("Dieses Angebot gibt es nicht mehr.");
            SW.offers.Remove(o);
            SW.clients.Add(o);
            Emit(SimEventType.SoftwareChanged, o.id, 1, $"{o.studio} schützt sein Spiel jetzt mit NEXUS Guard: {Money.Format(o.feePerDayCents)} pro Tag.", Tone.Good);
            return CommandResult.Ok();
        }

        int MaxGuardClients => 2 + State.company.level / 3;

        void RefreshGuardOffers()
        {
            SW.offers.Clear();
            if (SW.detection < 55f || SW.clients.Count >= MaxGuardClients) return;
            int n = NextRange(1, 3);
            for (int i = 0; i < n; i++)
            {
                string studio = SoftwareCatalog.Studios[NextRange(0, SoftwareCatalog.Studios.Length)];
                bool taken = false;
                foreach (var c in SW.clients) if (c.studio == studio) taken = true;
                foreach (var c in SW.offers) if (c.studio == studio) taken = true;
                if (taken) continue;
                int players = NextRange(5, 201) * 1000;
                SW.offers.Add(new GuardClient
                {
                    id = State.nextId++,
                    studio = studio,
                    players = players,
                    feePerDayCents = (20_00 + players / 1000 * 60) / 50 * 50,
                });
            }
        }

        void GuardMorning()
        {
            // Cheat makers adapt: yesterday's signatures catch fewer cheats today.
            int erosion = NextRange(2, 5);
            if (HasResearch(SoftwareCatalog.AiGuard)) erosion = (erosion + 1) / 2;
            SW.detection = Math.Max(20f, SW.detection - erosion);
            float eff = GuardEffectiveDetection;

            for (int i = SW.clients.Count - 1; i >= 0; i--)
            {
                var c = SW.clients[i];
                long fee = eff >= 50f ? c.feePerDayCents : c.feePerDayCents / 2;
                Earn(fee, $"NEXUS Guard Lizenz: {c.studio}");
                c.satisfaction += eff >= 75f ? 4 : eff >= 60f ? 0 : -10;
                if (NextRange(0, 1000) < Balance.FalsePositivePerMille[SW.strictness])
                {
                    c.satisfaction -= 15;
                    SW.falsePositives++;
                    AddReputation(-1);
                    Emit(SimEventType.SoftwareChanged, c.id, 0,
                        $"Fehlalarm bei {c.studio}: NEXUS Guard hat ehrliche Spieler gesperrt. Kein Anti-Cheat ist fehlerfrei – " +
                        "eine strenge Einstellung fängt mehr Cheater, sperrt aber auch öfter die Falschen.", Tone.Warning);
                }
                c.satisfaction = Math.Max(0, Math.Min(100, c.satisfaction));
                if (c.satisfaction < 25)
                {
                    SW.clients.RemoveAt(i);
                    AddReputation(-2);
                    Emit(SimEventType.SoftwareChanged, c.id, -1, $"{c.studio} kündigt die NEXUS-Guard-Lizenz: zu viele Cheater oder Fehlalarme.", Tone.Bad);
                }
            }
            if (eff < 55f && SW.clients.Count > 0)
                Emit(SimEventType.SoftwareChanged, 0, 0, $"NEXUS Guard erkennt nur noch etwa {eff:0} % der Cheats. Die Kunden werden unruhig – neue Signaturen entwickeln!", Tone.Warning);
            RefreshGuardOffers();
        }

        // ------------------------------------------------------------------ AI lab

        public bool HasResearch(string id)
        {
            for (int i = 0; i < SW.researchIndex && i < SoftwareCatalog.Research.Length; i++)
                if (SoftwareCatalog.Research[i].id == id) return true;
            return false;
        }

        public ResearchDef NextResearch => SW.researchIndex < SoftwareCatalog.Research.Length ? SoftwareCatalog.Research[SW.researchIndex] : null;

        public int GpuClusters
        {
            get
            {
                int n = 0;
                foreach (var f in F.furniture)
                {
                    var def = Content.Furniture(f.defId);
                    if (def != null && def.kind == FurnitureKind.GpuCluster) n++;
                }
                return n;
            }
        }

        /// <summary>Research points per hour: clusters only compute with power and below the emergency temperature.</summary>
        public int ResearchPerHour => F.breakerTripped || F.overheated ? 0 : GpuClusters * Balance.GpuPointsPerHour;

        CommandResult StartResearch()
        {
            var r = NextResearch;
            if (r == null) return CommandResult.Fail("Das KI-Labor hat alles erforscht.");
            if (SW.researching) return CommandResult.Fail($"Das Labor forscht schon an: {r.name}.");
            if (GpuClusters == 0) return CommandResult.Fail("Ohne GPU-Cluster gibt es keine Rechenleistung (Ausbau → Einrichtung).");
            if (State.company.moneyCents < r.costCents) return CommandResult.Fail($"Benötigt {Money.Format(r.costCents)}.");
            Spend(r.costCents, $"KI-Labor: {r.name}");
            SW.researching = true;
            SW.researchPoints = 0f;
            Emit(SimEventType.SoftwareChanged, 0, 1, $"KI-Labor startet: {r.name}.", Tone.Good);
            return CommandResult.Ok();
        }

        void ResearchHour()
        {
            if (!SW.researching) return;
            var r = NextResearch;
            if (r == null) { SW.researching = false; return; }
            SW.researchPoints += ResearchPerHour;
            if (SW.researchPoints < r.points) return;

            SW.researching = false;
            SW.researchPoints = 0f;
            SW.researchIndex++;
            GainXp(r.points / 5);
            if (r.id == SoftwareCatalog.AiNexus)
            {
                SW.products.Add(new SoftwareProduct { defId = SoftwareCatalog.NexusAi, quality = 100, lastUpdateDay = State.Day });
                Emit(SimEventType.SoftwareChanged, 0, 9,
                    "NEXUS AI ist live! Firmen in ganz Europa nutzen deinen KI-Assistenten. Aus der Garage ist ein Technologie-Unternehmen geworden.", Tone.Good);
            }
            else
                Emit(SimEventType.SoftwareChanged, 0, 3, $"KI-Labor: „{r.name}“ erforscht. {r.description}", Tone.Good);
        }
    }
}
