using System;
using System.Collections.Generic;

namespace NexusIT.Core
{
    /// <summary>
    /// Phase 8: competition and the world market. From level 8 three computer-controlled rivals grow, start price wars,
    /// release competing software and open offices. Public tenders go to the best mix of price and standing; won tenders
    /// must be delivered every day. Branches in other cities earn (or lose) money depending on reputation and local
    /// competition. Local firms and weakened rivals can be bought.
    /// </summary>
    public sealed partial class Simulation
    {
        MarketState MK => State.market;

        public bool MarketOpen => MK.open;

        // ------------------------------------------------------------------ market power and share

        /// <summary>A rough "size of the company" score; rivals have the same kind of number.</summary>
        public float PlayerPower
        {
            get
            {
                var c = State.company;
                float p = 5f + c.level * 3f + c.reputation * 0.4f;
                foreach (var b in MK.branches) p += 5f * b.level;
                foreach (var s in MK.subsidiaries) p += string.IsNullOrEmpty(s.rivalId) ? 6f : 20f;
                foreach (var pr in SW.products) p += 4f;
                p += SW.clients.Count * 2f;
                foreach (var t in MK.tenders) if (t.status == TenderStatus.Running) p += 3f;
                p += State.employees.Count * 1.5f;
                return p;
            }
        }

        public RivalState Rival(string id)
        {
            foreach (var r in MK.rivals) if (r.id == id) return r;
            return null;
        }

        /// <summary>Market share of the player in percent (0 while the market is closed).</summary>
        public float PlayerShare
        {
            get
            {
                if (!MK.open) return 0f;
                float total = PlayerPower;
                foreach (var r in MK.rivals) if (!r.acquired) total += r.power;
                return PlayerPower / total * 100f;
            }
        }

        public float RivalShare(RivalState r)
        {
            if (r.acquired) return 0f;
            float total = PlayerPower;
            foreach (var x in MK.rivals) if (!x.acquired) total += x.power;
            return r.power / total * 100f;
        }

        public bool PriceWar
        {
            get { foreach (var r in MK.rivals) if (!r.acquired && r.priceWarDays > 0) return true; return false; }
        }

        /// <summary>Applied to new repair offers while a rival undercuts the market.</summary>
        int JobBudgetPercent => PriceWar ? Balance.PriceWarBudgetPercent : 100;

        /// <summary>Software sales drop when an active rival sells a better product in the same category.</summary>
        public float SoftwareCompetition(SoftwareProduct p)
        {
            float f = 1f;
            foreach (var r in MK.rivals)
            {
                if (r.acquired) continue;
                var def = MarketCatalog.Rival(r.id);
                if (def == null || def.softwareId != p.defId || r.softwareQuality <= p.quality) continue;
                f = Math.Min(f, Math.Max(Balance.SoftwareCompetitionFloorPercent / 100f, 1f - (r.softwareQuality - p.quality) / 100f));
            }
            return f;
        }

        public RivalState CompetitorFor(string softwareId)
        {
            foreach (var r in MK.rivals)
                if (!r.acquired && MarketCatalog.Rival(r.id)?.softwareId == softwareId) return r;
            return null;
        }

        // ------------------------------------------------------------------ daily

        void MarketMorning()
        {
            if (!MK.open)
            {
                if (State.company.level < Balance.MarketUnlockLevel) return;
                OpenMarket();
            }
            foreach (var r in MK.rivals) RivalDay(r);
            TendersMorning();
            BranchesMorning();
            SubsidiariesMorning();
            if (State.Day >= MK.firmOffersDay + Balance.FirmOfferIntervalDays) RefreshFirmOffers();

            if (!MK.leader)
            {
                bool lead = true;
                float me = PlayerPower;
                foreach (var r in MK.rivals) if (!r.acquired && r.power >= me) lead = false;
                if (lead)
                {
                    MK.leader = true;
                    GainXp(500);
                    AddReputation(5);
                    Emit(SimEventType.WorldMarket, 0, 9,
                        $"{State.company.name} ist Marktführer! Kein Konkurrent ist mehr so groß wie dein Unternehmen – aus der Garage ist ein Technologie-Imperium geworden.", Tone.Good);
                }
            }
            Emit(SimEventType.WorldMarket, 0, 0, null, Tone.Neutral);
        }

        void OpenMarket()
        {
            MK.open = true;
            foreach (var d in MarketCatalog.Rivals)
            {
                var r = new RivalState { id = d.id, power = d.startPower, reputation = d.startReputation, softwareQuality = d.softwareQuality };
                r.cities.AddRange(d.startCities);
                MK.rivals.Add(r);
            }
            RefreshFirmOffers();
            NewTender();
            Emit(SimEventType.WorldMarket, 0, 5,
                "Dein Unternehmen spielt jetzt im großen Markt mit: Drei Konkurrenten, öffentliche Ausschreibungen, neue Standorte und Übernahmen (Terminal → Markt).", Tone.Good);
        }

        void RivalDay(RivalState r)
        {
            if (r.acquired) return;
            var def = MarketCatalog.Rival(r.id);
            if (r.priceWarDays > 0) r.priceWarDays--;
            float growth = def.style == RivalStyle.Global ? 0.03f : def.style == RivalStyle.Discount ? 0.025f : 0.02f;
            r.power += r.power * growth * (0.5f + NextFloat()) * Math.Max(-0.5f, 1f - r.power / def.maxPower);
            r.reputation += r.reputation < 60 ? 1 : r.reputation > 75 ? -1 : 0;

            if (NextRange(0, 1000) >= Balance.RivalEventPerMille) return;
            int roll = NextRange(0, 100);
            // Each style has its favourite move.
            int priceWar = def.style == RivalStyle.Discount ? 45 : 10;
            int product = def.style == RivalStyle.Quality ? 40 : 25;
            int expand = def.style == RivalStyle.Global ? 40 : 20;
            if (roll < priceWar)
            {
                r.priceWarDays = Balance.PriceWarDays;
                Emit(SimEventType.WorldMarket, 0, 4,
                    $"{def.name} startet eine Preisschlacht: {Balance.PriceWarDays} Tage lang bieten Kunden etwa {100 - Balance.PriceWarBudgetPercent} % weniger für Reparaturen.", Tone.Warning);
            }
            else if (roll < priceWar + product)
            {
                r.softwareQuality = Math.Min(90, r.softwareQuality + NextRange(4, 10));
                var sw = SoftwareCatalog.Get(def.softwareId);
                var mine = Product(def.softwareId);
                string hint = mine != null && mine.quality < r.softwareQuality
                    ? $" Deine Version ist schlechter ({mine.quality} % gegen {r.softwareQuality} %) und verkauft sich weniger – ein Update hilft."
                    : "";
                Emit(SimEventType.WorldMarket, 0, 4, $"{def.name} bringt eine neue Version seiner Konkurrenz zu {sw?.name} heraus.{hint}", mine != null ? Tone.Warning : Tone.Neutral);
            }
            else if (roll < priceWar + product + expand)
            {
                var free = new List<CityDef>();
                foreach (var c in MarketCatalog.Cities) if (!r.cities.Contains(c.id)) free.Add(c);
                if (free.Count == 0) return;
                var city = free[NextRange(0, free.Count)];
                r.cities.Add(city.id);
                r.power += 3f;
                bool mine = Branch(city.id) != null;
                Emit(SimEventType.WorldMarket, 0, 4,
                    $"{def.name} eröffnet ein Büro in {city.name}." + (mine ? " Dein Standort dort bekommt direkte Konkurrenz." : ""), mine ? Tone.Warning : Tone.Neutral);
            }
            else
            {
                r.reputation = Math.Max(10, r.reputation - 8);
                r.power *= 0.9f;
                AddReputation(1);
                Emit(SimEventType.WorldMarket, 0, 4, $"Datenpanne bei {def.name}: Kunden suchen Alternativen. Gut für deinen Ruf.", Tone.Good);
            }
        }

        // ------------------------------------------------------------------ tenders

        public bool TenderRequirementMet(TenderState t)
        {
            switch (t.kind)
            {
                case TenderKind.Service: return TechnicianCount >= t.need;
                case TenderKind.Hosting:
                {
                    int used = ReservedServers;
                    foreach (var x in MK.tenders)
                        if (x != t && x.kind == TenderKind.Hosting && x.status == TenderStatus.Running) used += x.need;
                    return OnlineServerCount - used >= t.need;
                }
                case TenderKind.Software:
                {
                    var p = Product(t.defId);
                    return p != null && p.quality >= t.need;
                }
            }
            return false;
        }

        public string TenderNeedText(TenderState t)
        {
            switch (t.kind)
            {
                case TenderKind.Service: return $"Wartungsvertrag: mindestens {t.need} IT-Techniker im Team";
                case TenderKind.Hosting: return $"Hosting: {t.need} freie Server dauerhaft online";
                case TenderKind.Software: return $"Software: {SoftwareCatalog.Get(t.defId)?.name} mit mindestens {t.need} % Qualität";
            }
            return "";
        }

        void NewTender()
        {
            int open = 0;
            foreach (var t in MK.tenders) if (t.status == TenderStatus.Open) open++;
            if (open >= Balance.MaxOpenTenders) return;
            int level = State.company.level;
            var tender = new TenderState
            {
                id = State.nextId++,
                buyer = MarketCatalog.TenderBuyers[NextRange(0, MarketCatalog.TenderBuyers.Length)],
                days = NextRange(4, 9),
                closesDay = State.Day + Balance.TenderBidDays,
                status = TenderStatus.Open,
            };
            int kind = NextRange(0, 3);
            if (kind == 0)
            {
                tender.kind = TenderKind.Service;
                tender.need = NextRange(2, Math.Max(3, 1 + level / 4) + 1);
                tender.payPerDayCents = tender.need * 150_00L;
            }
            else if (kind == 1)
            {
                tender.kind = TenderKind.Hosting;
                tender.need = NextRange(2, Math.Max(3, 1 + level / 3) + 1);
                tender.payPerDayCents = tender.need * 70_00L;
            }
            else
            {
                var options = new List<SoftwareDef>();
                foreach (var d in SoftwareCatalog.Products) if (!d.antiCheat && d.minLevel <= level) options.Add(d);
                var def = options[NextRange(0, options.Count)];
                tender.kind = TenderKind.Software;
                tender.defId = def.id;
                tender.need = NextRange(12, 17) * 5;
                tender.payPerDayCents = def.baseDailyCents * 12 / 10;
            }
            tender.payPerDayCents = tender.payPerDayCents / 50_00 * 50_00;
            tender.bonusCents = tender.payPerDayCents * tender.days / 4 / 50_00 * 50_00;
            MK.tenders.Add(tender);
            Emit(SimEventType.WorldMarket, tender.id, 0,
                $"Neue Ausschreibung von {tender.buyer}: {TenderNeedText(tender)}. Angebote bis Tag {tender.closesDay}.", Tone.Neutral);
        }

        CommandResult BidTender(int id, int level)
        {
            if (!MK.open) return CommandResult.Fail($"Ausschreibungen gibt es ab Level {Balance.MarketUnlockLevel}.");
            TenderState t = null;
            foreach (var x in MK.tenders) if (x.id == id) t = x;
            if (t == null || t.status != TenderStatus.Open) return CommandResult.Fail("Diese Ausschreibung ist schon vergeben.");
            if (level < 0 || level > 2) return CommandResult.Fail("Unbekanntes Preisniveau.");
            if (!TenderRequirementMet(t)) return CommandResult.Fail($"Voraussetzung fehlt: {TenderNeedText(t)}.");
            t.bidPercent = MarketCatalog.BidPercents[level];
            Emit(SimEventType.WorldMarket, t.id, 0, null, Tone.Neutral);
            return CommandResult.Ok($"Angebot an {t.buyer}: {MarketCatalog.BidNames[level]} ({Money.Format(t.payPerDayCents * t.bidPercent / 100)} pro Tag).");
        }

        /// <summary>Score of an offer: standing, scaled by price (cheaper counts quadratically).</summary>
        float PlayerTenderScore(TenderState t)
        {
            float price = 100f / t.bidPercent;
            return (State.company.reputation + State.company.level * 2f + 20f) * price * price;
        }

        void TendersMorning()
        {
            for (int i = MK.tenders.Count - 1; i >= 0; i--)
            {
                var t = MK.tenders[i];
                if (t.status == TenderStatus.Open && State.Day >= t.closesDay) Award(t);
                else if (t.status == TenderStatus.Running) DeliverTender(t);
            }
            // Finished tenders stay visible for a day, then go.
            MK.tenders.RemoveAll(t => (t.status == TenderStatus.Lost && State.Day > t.closesDay + 1) ||
                                      ((t.status == TenderStatus.Done || t.status == TenderStatus.Cancelled) && State.Day > t.closesDay + t.days + 2));
            if (NextRange(0, 100) < Balance.TenderChancePercent) NewTender();
        }

        void Award(TenderState t)
        {
            float best = 0f;
            RivalState bestRival = null;
            foreach (var r in MK.rivals)
            {
                if (r.acquired) continue;
                var def = MarketCatalog.Rival(r.id);
                int pct = def.style == RivalStyle.Discount ? NextRange(82, 96) : def.style == RivalStyle.Quality ? NextRange(100, 116) : NextRange(92, 106);
                float price = 100f / pct;
                float score = (r.reputation + r.power * 0.25f) * price * price * (0.85f + NextFloat() * 0.3f);
                if (score > best) { best = score; bestRival = r; }
            }

            bool valid = t.bidPercent > 0 && TenderRequirementMet(t);
            if (valid && PlayerTenderScore(t) > best)
            {
                t.status = TenderStatus.Running;
                t.daysLeft = t.days;
                t.winner = State.company.name;
                MK.tendersWon++;
                foreach (var r in MK.rivals) if (!r.acquired) r.power = Math.Max(10f, r.power - 1f);
                Emit(SimEventType.WorldMarket, t.id, 1,
                    $"Zuschlag! {t.buyer} vergibt den Auftrag an dich: {t.days} Tage, {Money.Format(t.payPerDayCents * t.bidPercent / 100)} pro Tag. {TenderNeedText(t)} – jeden Tag.", Tone.Good);
                return;
            }

            t.status = TenderStatus.Lost;
            string who = bestRival != null ? MarketCatalog.Rival(bestRival.id).name : "ein anderer Anbieter";
            t.winner = who;
            if (bestRival != null) bestRival.power += 1.5f;
            if (t.bidPercent > 0)
            {
                MK.tendersLost++;
                string why = !valid ? " Deine Voraussetzung war am Stichtag nicht mehr erfüllt." : " Ein günstigeres Angebot oder mehr Ruf hätte geholfen.";
                Emit(SimEventType.WorldMarket, t.id, 0, $"Ausschreibung {t.buyer}: Der Zuschlag geht an {who}.{why}", Tone.Bad);
            }
        }

        void DeliverTender(TenderState t)
        {
            long pay = t.payPerDayCents * t.bidPercent / 100;
            if (TenderRequirementMet(t))
            {
                Earn(pay, $"Ausschreibung {t.buyer}");
                t.missedDays = 0;
            }
            else
            {
                t.missedDays++;
                AddReputation(-2);
                if (t.missedDays >= Balance.TenderMissedDaysCancel)
                {
                    t.status = TenderStatus.Cancelled;
                    long fine = t.bonusCents / 2;
                    if (fine > 0) Spend(fine, $"Vertragsstrafe {t.buyer}");
                    AddReputation(-6);
                    Emit(SimEventType.WorldMarket, t.id, 0,
                        $"{t.buyer} kündigt den Vertrag: {Balance.TenderMissedDaysCancel} Tage nicht geliefert. Vertragsstrafe {Money.Format(fine)}, der Ruf leidet.", Tone.Bad);
                    return;
                }
                Emit(SimEventType.WorldMarket, t.id, 0,
                    $"{t.buyer}: Heute nicht geliefert ({TenderNeedText(t)}). Keine Bezahlung, Ruf sinkt. Nach {Balance.TenderMissedDaysCancel} Tagen wird gekündigt.", Tone.Warning);
            }
            t.daysLeft--;
            if (t.daysLeft > 0) return;
            t.status = TenderStatus.Done;
            Earn(t.bonusCents, $"Abschlussbonus {t.buyer}");
            GainXp(150);
            AddReputation(3);
            Emit(SimEventType.WorldMarket, t.id, 0, $"Vertrag mit {t.buyer} erfüllt: Abschlussbonus {Money.Format(t.bonusCents)}.", Tone.Good);
        }

        // ------------------------------------------------------------------ branches

        public BranchState Branch(string cityId)
        {
            foreach (var b in MK.branches) if (b.cityId == cityId) return b;
            return null;
        }

        public bool RivalIn(string cityId)
        {
            foreach (var r in MK.rivals) if (!r.acquired && r.cities.Contains(cityId)) return true;
            return false;
        }

        /// <summary>Expected daily revenue before costs (without the daily random swing).</summary>
        public long BranchRevenue(CityDef c, int level)
        {
            float rep = 0.4f + State.company.reputation / 100f * 0.8f;
            float local = RivalIn(c.id) ? Balance.LocalRivalRevenuePercent / 100f : 1f;
            float baseRev = c.dailyCostCents * 1.5f + c.openCents / 20f;
            return (long)(baseRev * Balance.BranchLevelRevenue[Math.Max(0, Math.Min(level, Balance.BranchMaxLevel) - 1)] * rep * local) / 100 * 100;
        }

        public long BranchCost(CityDef c, int level) => c.dailyCostCents * level;

        public long BranchUpgradeCost(CityDef c, int level) => c.openCents * 6 / 10 * level;

        CommandResult OpenBranch(string cityId)
        {
            if (!MK.open) return CommandResult.Fail($"Standorte gibt es ab Level {Balance.MarketUnlockLevel}.");
            var c = MarketCatalog.CityById(cityId);
            if (c == null) return CommandResult.Fail("Unbekannte Stadt.");
            if (Branch(cityId) != null) return CommandResult.Fail($"In {c.name} gibt es schon einen Standort.");
            if (State.company.level < c.minLevel) return CommandResult.Fail($"{c.name} braucht Firmenlevel {c.minLevel}.");
            if (State.company.reputation < c.minReputation) return CommandResult.Fail($"{c.name} braucht Ruf {c.minReputation}.");
            if (State.company.moneyCents < c.openCents) return CommandResult.Fail($"Benötigt {Money.Format(c.openCents)}.");
            Spend(c.openCents, $"Standort {c.name} eröffnet");
            MK.branches.Add(new BranchState { cityId = cityId, openedDay = State.Day });
            GainXp(100);
            Emit(SimEventType.WorldMarket, 0, 2, $"Neuer Standort in {c.name} ({c.country})! Ab morgen früh wird abgerechnet.", Tone.Good);
            return CommandResult.Ok();
        }

        CommandResult UpgradeBranch(string cityId)
        {
            var b = Branch(cityId);
            var c = MarketCatalog.CityById(cityId);
            if (b == null || c == null) return CommandResult.Fail("Dort gibt es keinen Standort.");
            if (b.level >= Balance.BranchMaxLevel) return CommandResult.Fail($"{c.name} ist schon voll ausgebaut.");
            long cost = BranchUpgradeCost(c, b.level);
            if (State.company.moneyCents < cost) return CommandResult.Fail($"Benötigt {Money.Format(cost)}.");
            Spend(cost, $"Standort {c.name} ausgebaut");
            b.level++;
            GainXp(60);
            Emit(SimEventType.WorldMarket, 0, 0, $"Standort {c.name} ist jetzt Stufe {b.level}: mehr Mitarbeiter, mehr Kunden, höhere Kosten.", Tone.Good);
            return CommandResult.Ok();
        }

        CommandResult CloseBranch(string cityId)
        {
            var b = Branch(cityId);
            var c = MarketCatalog.CityById(cityId);
            if (b == null || c == null) return CommandResult.Fail("Dort gibt es keinen Standort.");
            MK.branches.Remove(b);
            Emit(SimEventType.WorldMarket, 0, 0, $"Standort {c.name} geschlossen. Die Einrichtung bringt nichts mehr zurück.", Tone.Neutral);
            return CommandResult.Ok();
        }

        void BranchesMorning()
        {
            foreach (var b in MK.branches)
            {
                if (b.openedDay >= State.Day) continue;
                var c = MarketCatalog.CityById(b.cityId);
                if (c == null) continue;
                long revenue = (long)(BranchRevenue(c, b.level) * (0.85f + NextFloat() * 0.3f));
                long net = (revenue - BranchCost(c, b.level)) / 50 * 50;
                b.lastNetCents = net;
                b.totalNetCents += net;
                if (net >= 0) Earn(net, $"Standort {c.name}");
                else Spend(-net, $"Verlust Standort {c.name}");
            }
        }

        // ------------------------------------------------------------------ takeovers

        void RefreshFirmOffers()
        {
            MK.firmOffersDay = State.Day;
            MK.firmOffers.Clear();
            for (int i = 0; i < 2; i++)
            {
                string name = MarketCatalog.LocalFirms[NextRange(0, MarketCatalog.LocalFirms.Length)];
                bool taken = false;
                foreach (var s in MK.subsidiaries) if (s.name == name) taken = true;
                foreach (var s in MK.firmOffers) if (s.name == name) taken = true;
                if (taken) continue;
                long profit = NextRange(8, 31) * 10_00L;
                MK.firmOffers.Add(new SubsidiaryState { id = State.nextId++, name = name, dailyProfitCents = profit, priceCents = profit * Balance.FirmPriceDays });
            }
        }

        CommandResult BuyFirm(int id)
        {
            SubsidiaryState o = null;
            foreach (var x in MK.firmOffers) if (x.id == id) o = x;
            if (o == null) return CommandResult.Fail("Diese Firma ist nicht mehr zu haben.");
            if (State.company.moneyCents < o.priceCents) return CommandResult.Fail($"Benötigt {Money.Format(o.priceCents)}.");
            Spend(o.priceCents, $"Übernahme {o.name}");
            MK.firmOffers.Remove(o);
            MK.subsidiaries.Add(o);
            AddReputation(2);
            GainXp(120);
            Emit(SimEventType.WorldMarket, o.id, 3, $"{o.name} gehört jetzt zu {State.company.name}: etwa {Money.Format(o.dailyProfitCents)} Gewinn pro Tag.", Tone.Good);
            return CommandResult.Ok();
        }

        public bool RivalForSale(RivalState r) => !r.acquired && r.power < PlayerPower * Balance.RivalAcquireRatio;

        public long RivalPrice(RivalState r) => (long)(r.power * Balance.RivalPricePerPower) / 100_00 * 100_00;

        CommandResult AcquireRival(string rivalId)
        {
            var r = Rival(rivalId);
            var def = MarketCatalog.Rival(rivalId);
            if (r == null || def == null || r.acquired) return CommandResult.Fail("Diesen Konkurrenten gibt es nicht (mehr).");
            if (!RivalForSale(r)) return CommandResult.Fail($"{def.name} ist zu stark und verkauft nicht. Werde größer (Standorte, Übernahmen, Ruf).");
            long price = RivalPrice(r);
            if (State.company.moneyCents < price) return CommandResult.Fail($"Benötigt {Money.Format(price)}.");
            Spend(price, $"Übernahme {def.name}");
            r.acquired = true;
            r.priceWarDays = 0;
            MK.subsidiaries.Add(new SubsidiaryState
            {
                id = State.nextId++, name = def.name, rivalId = def.id,
                dailyProfitCents = (long)(r.power * Balance.RivalProfitPerPower) / 50 * 50,
            });
            AddReputation(5);
            GainXp(400);
            Emit(SimEventType.WorldMarket, 0, 3, $"Übernahme: {def.name} gehört jetzt dir! Ein Konkurrent weniger – und seine Kunden zahlen jetzt an dich.", Tone.Good);
            return CommandResult.Ok();
        }

        void SubsidiariesMorning()
        {
            foreach (var s in MK.subsidiaries)
            {
                long profit = (long)(s.dailyProfitCents * (0.8f + NextFloat() * 0.4f)) / 50 * 50;
                s.earnedCents += profit;
                Earn(profit, $"Gewinn {s.name}");
            }
        }
    }
}
