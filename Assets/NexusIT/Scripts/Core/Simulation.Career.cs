using System;
using System.Collections.Generic;

namespace NexusIT.Core
{
    /// <summary>Phase 5: career shop (perks bought with XP) and hosting contracts as a second kind of job.</summary>
    public sealed partial class Simulation
    {
        public bool HasPerk(string id) => State.company.perks.Contains(id);

        /// <summary>XP that can still be spent. The company level keeps counting all XP ever earned.</summary>
        public int XpAvailable => State.company.xp - State.company.xpSpent;

        public string MasterBranchPerk
        {
            get
            {
                foreach (var id in State.company.perks) { var p = Perks.Get(id); if (p != null && p.tier == 3) return id; }
                return null;
            }
        }

        public bool CanBuyPerk(PerkDef p, out string reason)
        {
            reason = null;
            var c = State.company;
            if (HasPerk(p.id)) { reason = "Freigeschaltet"; return false; }
            var prev = Perks.Previous(p);
            if (prev != null && !HasPerk(prev.id)) { reason = $"Erst „{prev.name}“ freischalten."; return false; }
            if (p.tier == 3 && MasterBranchPerk != null)
            {
                reason = $"Nur ein Meister-Zweig möglich (du hast {Perks.Get(MasterBranchPerk).name}).";
                return false;
            }
            if (p.needsAnnex && c.garageLevel < 3) { reason = "Braucht den Anbau mit Serverraum."; return false; }
            if (c.level < p.minLevel) { reason = $"Braucht Firmenlevel {p.minLevel}."; return false; }
            if (XpAvailable < p.xpCost) { reason = $"Braucht {p.xpCost} XP (frei: {XpAvailable})."; return false; }
            if (c.moneyCents < p.moneyCents) { reason = $"Braucht {Money.Format(p.moneyCents)}."; return false; }
            return true;
        }

        CommandResult BuyPerk(string id)
        {
            var p = Perks.Get(id);
            if (p == null) return CommandResult.Fail("Unbekannte Freischaltung.");
            if (!CanBuyPerk(p, out var reason)) return CommandResult.Fail(reason);
            State.company.xpSpent += p.xpCost;
            if (p.moneyCents > 0) Spend(p.moneyCents, $"Freischaltung: {p.name}");
            State.company.perks.Add(p.id);
            if (p.id == Perks.HostingContracts) RefreshContractOffers();
            if (p.id == Perks.EfficientPsus) UpdateNetwork();
            Emit(SimEventType.PerkUnlocked, 0, p.tier, $"Freigeschaltet: {p.name}. {p.effect}", Tone.Good);
            return CommandResult.Ok();
        }

        // ------------------------------------------------------------------ perk effects (used by the other partials)

        int UsedDefectChance => HasPerk(Perks.UsedPartsExpert) ? 8 : Balance.UsedDefectChancePercent;

        /// <summary>Express bonus: delivered within this share of the allowed time.</summary>
        int ExpressPercentOfDeadline => HasPerk(Perks.ExpressService) ? 60 : 50;
        int ExpressBonusPercent => HasPerk(Perks.ExpressService) ? 20 : 10;

        float OfferGapFactor => (HasPerk(Perks.WordOfMouth) ? 0.75f : 1f) * (HasResearch(SoftwareCatalog.AiSupport) ? 0.85f : 1f);
        int MaxOpenOffers => Balance.MaxOpenOffers + (HasPerk(Perks.WordOfMouth) ? 1 : 0) + (HasResearch(SoftwareCatalog.AiSupport) ? 1 : 0);

        public int DeviceWatts(DeviceDef def) => def == null ? 0 : HasPerk(Perks.EfficientPsus) ? def.watts * 80 / 100 : def.watts;

        // ------------------------------------------------------------------ hosting contracts

        static readonly string[] ContractCustomers =
            { "Steuerkanzlei Moser", "Online-Shop Fahrradwelt", "Physio am Park", "Architekturbüro Lindner", "Bäckerei-Kette Korn & Co",
              "Fitnessstudio Pulse", "Gemeinde Waldbach", "Agentur Pixelwerk", "Spedition Huber", "Zahnarzt Dr. Novak" };

        public int OnlineServerCount
        {
            get
            {
                int n = 0;
                foreach (var d in F.devices)
                {
                    var def = Content.Device(d.defId);
                    if (d.online && def != null && def.kind == DeviceKind.Server) n++;
                }
                return n;
            }
        }

        public int ReservedServers
        {
            get { int n = 0; foreach (var k in State.contracts) n += k.servers; return n; }
        }

        // Open bids do not reserve capacity. Once awarded, a tender shares the same
        // physical servers as ordinary contracts; exclude itself when checking delivery.
        public int MarketReservedServers => MarketServersExcept(null);
        int MarketServersExcept(TenderState except)
        {
            int n = 0;
            foreach (var t in State.market.tenders)
                if (t != except && t.kind == TenderKind.Hosting && t.status == TenderStatus.Running) n += t.need;
            return n;
        }

        public int FreeHostingServers => HostingCapacityExcept(null);
        int HostingCapacityExcept(TenderState except)
            => OnlineServerCount - ReservedServers - MarketServersExcept(except);

        void RefreshContractOffers()
        {
            State.contractOffers.Clear();
            if (!HasPerk(Perks.HostingContracts) || State.company.garageLevel < 3) return;
            int maxServers = Math.Min(3, 1 + State.company.level / 4);
            for (int i = 0; i < 2; i++)
            {
                int servers = NextRange(1, maxServers + 1);
                long perServer = NextRange(40, 61) * 100;
                if (HasPerk(Perks.DataCenterKnowHow)) perServer = perServer * 120 / 100;
                bool sla = State.company.level >= 5 && NextRange(0, 100) < Balance.SlaChancePercent;
                if (sla) perServer = perServer * (100 + Balance.SlaPayBonusPercent) / 100;
                string customer = ContractCustomers[NextRange(0, ContractCustomers.Length)];
                foreach (var o in State.contractOffers) if (o.customer == customer) customer = ContractCustomers[NextRange(0, ContractCustomers.Length)];
                long perDay = servers * perServer / 50 * 50;
                State.contractOffers.Add(new HostingContract
                {
                    id = State.nextId++,
                    customer = customer,
                    servers = servers,
                    payPerDayCents = perDay,
                    days = NextRange(3, 8),
                    slaPercent = sla ? Balance.SlaPercent : 0,
                    penaltyPerHourCents = sla ? perDay / 6 / 50 * 50 : 0,
                });
            }
            Emit(SimEventType.ContractsChanged, 0, 0, null, Tone.Neutral);
        }

        CommandResult AcceptContract(int id)
        {
            HostingContract k = null;
            foreach (var x in State.contractOffers) if (x.id == id) k = x;
            if (k == null) return CommandResult.Fail("Dieses Angebot gibt es nicht mehr.");
            int free = FreeHostingServers;
            if (free < k.servers)
                return CommandResult.Fail($"Zu wenig freie Server online: {k.servers} nötig, {Math.Max(0, free)} frei.");
            State.contractOffers.Remove(k);
            k.daysLeft = k.days;
            k.startedMinute = State.minute;
            State.contracts.Add(k);
            Emit(SimEventType.ContractsChanged, k.id, 1,
                $"Hosting-Vertrag mit {k.customer}: {k.servers} Server für {k.days} Tage, {Money.Format(k.payPerDayCents)} pro Tag bei voller Verfügbarkeit.", Tone.Good);
            return CommandResult.Ok();
        }

        /// <summary>Every full hour: contracts get their servers in the order they were signed.</summary>
        void ContractsHour()
        {
            if (State.contracts.Count == 0) return;
            int available = OnlineServerCount;
            foreach (var k in State.contracts)
            {
                if (available >= k.servers)
                {
                    available -= k.servers;
                    k.hoursUp++;
                    k.down = false;
                }
                else
                {
                    k.hoursDown++;
                    if (!k.down)
                        Emit(SimEventType.ContractsChanged, k.id, 0,
                            $"AUSFALL: {k.customer} erreicht die gemieteten Server nicht! Jede Stunde Ausfall kostet Geld und Ruf.", Tone.Bad);
                    k.down = true;
                }
            }
        }

        void ContractsMorning()
        {
            RefreshContractOffers();
            for (int i = State.contracts.Count - 1; i >= 0; i--)
            {
                var k = State.contracts[i];
                int hours = k.hoursUp + k.hoursDown;
                if (hours > 0)
                {
                    long pay = k.payPerDayCents * k.hoursUp / Math.Max(24, hours);
                    if (pay > 0) Earn(pay, $"Hosting-Vertrag {k.customer} ({k.hoursUp}/{hours} h verfügbar)");
                    if (k.hoursDown > 2) AddReputation(-2);
                    if (k.slaPercent > 0 && k.hoursDown > 0)
                    {
                        long penalty = Math.Min(k.penaltyPerHourCents * k.hoursDown, k.payPerDayCents * 2);
                        if (State.company.moneyCents >= penalty) Spend(penalty, $"SLA-Vertragsstrafe {k.customer} ({k.hoursDown} h Ausfall)");
                        else MissedPayment(penalty, $"Die SLA-Vertragsstrafe an {k.customer}");
                        Emit(SimEventType.ContractsChanged, k.id, 0, $"SLA verletzt: {k.customer} verlangt {Money.Format(penalty)} Vertragsstrafe für {k.hoursDown} h Ausfall.", Tone.Bad);
                    }
                }
                k.uptimeHoursTotal += k.hoursUp;
                k.hoursTotal += hours;
                k.hoursUp = k.hoursDown = 0;
                k.daysLeft--;
                if (k.daysLeft > 0) continue;

                State.contracts.RemoveAt(i);
                int needed = k.slaPercent > 0 ? k.slaPercent : 95;
                bool good = k.hoursTotal == 0 || k.uptimeHoursTotal * 100 / k.hoursTotal >= needed;
                if (good)
                {
                    AddReputation(2);
                    GainXp(Balance.XpPerContractServer * k.servers * k.days / 3 * (k.slaPercent > 0 ? 2 : 1));
                }
                Emit(SimEventType.ContractsChanged, k.id, -1,
                    good ? $"Vertrag mit {k.customer} sauber erfüllt. Ruf steigt."
                         : $"Vertrag mit {k.customer} beendet – zu viele Ausfälle, der Kunde verlängert nicht.", good ? Tone.Good : Tone.Warning);
            }
        }
    }
}
