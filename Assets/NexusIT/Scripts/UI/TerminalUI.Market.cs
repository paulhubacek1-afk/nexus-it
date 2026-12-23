using NexusIT.Core;
using NexusIT.UI;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>Terminal tab "Markt" (phase 8): market shares, tenders, branches and takeovers.</summary>
    public partial class TerminalUI
    {
        /// <summary>Opens the terminal straight on the market tab (used by the world map on the wall).</summary>
        public void OpenMarket()
        {
            _tab = Tab.Market;
            Open();
        }

        void MarketAction(Command cmd)
        {
            var r = GameRoot.Instance.Execute(cmd);
            if (r.ok) Sfx.Play(SfxId.Confirm);
            Show(Tab.Market);
        }

        static string Dim(string t) => $"<color={Palette.Rich(Palette.TextDim)}>{t}</color>";
        static string Col(string t, Color c) => $"<color={Palette.Rich(c)}>{t}</color>";

        void BuildMarket(Simulation sim)
        {
            var s = sim.State;
            var mk = s.market;
            var c = s.company;
            if (!mk.open)
            {
                Section("Weltmarkt");
                Note($"Ab <b>Firmenlevel {Balance.MarketUnlockLevel}</b> spielt dein Unternehmen im großen Markt mit (du bist Level {c.level}): " +
                     "drei Konkurrenten, öffentliche Ausschreibungen, eigene Standorte in anderen Städten und Firmenübernahmen.");
                return;
            }

            // ------------------------------------------------ shares
            Section("Marktanteile");
            Note("Marktmacht wächst mit Level, Ruf, Produkten, Mitarbeitern, Standorten und Übernahmen. Die Konkurrenz wächst auch – bis an ihre Grenzen.");
            ShareRow($"<b>{c.name}</b>  {Col("DU", Palette.Accent)}", sim.PlayerShare, Palette.Accent,
                $"{mk.branches.Count} {(mk.branches.Count == 1 ? "Standort" : "Standorte")} · {mk.subsidiaries.Count} {(mk.subsidiaries.Count == 1 ? "Tochterfirma" : "Tochterfirmen")} · Ausschreibungen {mk.tendersWon} gewonnen / {mk.tendersLost} verloren");
            foreach (var r in mk.rivals)
            {
                var def = MarketCatalog.Rival(r.id);
                if (def == null) continue;
                ColorUtility.TryParseHtmlString(def.color, out var col);
                if (r.acquired)
                {
                    ShareRow($"<b>{def.name}</b>  {Col("ÜBERNOMMEN", Palette.Money)}", 0f, col, Dim("gehört jetzt zu deinem Unternehmen"));
                    continue;
                }
                var sw = SoftwareCatalog.Get(def.softwareId);
                string info = $"{def.tagline}\nRuf {r.reputation} · {r.cities.Count} Büros · Konkurrenz zu {sw?.name}: {r.softwareQuality} % Qualität" +
                              (r.priceWarDays > 0 ? "  " + Col($"PREISSCHLACHT noch {r.priceWarDays} Tage", Palette.Warning) : "");
                var row = ShareRow($"<b>{def.name}</b>", sim.RivalShare(r), col, info);
                if (sim.RivalForSale(r))
                {
                    long price = sim.RivalPrice(r);
                    string id = r.id;
                    var b = UiKit.Button(row, $"Kaufen {Money.Format(price)}", () => MarketAction(Command.AcquireRival(id)), 250, 52, accent: true);
                    b.interactable = c.moneyCents >= price;
                }
            }

            // ------------------------------------------------ tenders
            Section("Ausschreibungen");
            Note("Öffentliche Aufträge: Gib ein Angebot ab, solange die Voraussetzung erfüllt ist. Am Stichtag gewinnt die beste Mischung aus Preis und Ruf – " +
                 $"<b>Günstig</b> (85 % des Preises) gewinnt öfter, <b>Premium</b> (115 %) bringt mehr. Danach muss jeden Tag geliefert werden; nach {Balance.TenderMissedDaysCancel} Fehltagen wird gekündigt.");
            Note(HostingCapacityText(sim) + " Angebote reservieren noch keine Server; erst der Zuschlag bindet Kapazität.");
            int shown = 0;
            foreach (var t in mk.tenders)
            {
                shown++;
                bool met = sim.TenderRequirementMet(t);
                if (t.status == TenderStatus.Open)
                {
                    var row = Row(96);
                    string bid = t.bidPercent > 0 ? Col($"Dein Angebot: {t.bidPercent} %", Palette.Money) : Dim("noch kein Angebot");
                    Text(row, $"<b>{t.buyer}</b>  {Dim($"Stichtag Tag {t.closesDay}")}\n<size=16>{sim.TenderNeedText(t)} · " +
                              (met ? Col("erfüllt", Palette.Money) : Col("nicht erfüllt", Palette.Warning)) + $"</size>\n<size=16>{bid}</size>", 19, Palette.Text, -1, 1);
                    Text(row, $"{Col(Money.Format(t.payPerDayCents) + "/Tag", Palette.Money)}\n<size=16>{t.days} Tage · Bonus {Money.Format(t.bonusCents)}</size>", 19, Palette.Text, 200);
                    for (int i = 0; i < 3; i++)
                    {
                        int level = i, tid = t.id;
                        var b = UiKit.Button(row, MarketCatalog.BidNames[i], () => MarketAction(Command.BidTender(tid, level)), 150, 50,
                            accent: t.bidPercent == MarketCatalog.BidPercents[i]);
                        b.interactable = met;
                    }
                }
                else
                {
                    var row = Row(70);
                    string state = t.status == TenderStatus.Running
                        ? (met ? Col("läuft", Palette.Money) : Col($"LIEFERUNG FEHLT ({t.missedDays}/{Balance.TenderMissedDaysCancel})", Palette.Warning)) + $" · noch {t.daysLeft} Tage · {Money.Format(t.payPerDayCents * t.bidPercent / 100)}/Tag"
                        : t.status == TenderStatus.Done ? Col("erfüllt – Bonus ausgezahlt", Palette.Money)
                        : t.status == TenderStatus.Cancelled ? Col("gekündigt", Palette.Warning)
                        : Dim($"Zuschlag an {t.winner}");
                    Text(row, $"<b>{t.buyer}</b>  <size=16>{sim.TenderNeedText(t)}</size>\n<size=16>{state}</size>", 19, Palette.Text, -1, 1);
                }
            }
            if (shown == 0) Note("Gerade keine Ausschreibung. Neue kommen alle paar Tage.");

            // ------------------------------------------------ branches
            Section("Standorte");
            Note("Ein Standort ist ein Büro mit eigenem Team vor Ort: Er kostet jeden Tag Miete und Gehälter und bringt Kunden aus der Region. " +
                 "Wie viel, hängt vom Ruf ab – und davon, ob ein Konkurrent in derselben Stadt sitzt.");
            foreach (var city in MarketCatalog.Cities)
            {
                var b = sim.Branch(city.id);
                bool rival = sim.RivalIn(city.id);
                var row = Row(76);
                string rivalTag = rival ? "  " + Col("Konkurrenz vor Ort", new Color(1f, 0.75f, 0.3f)) : "";
                if (b != null)
                {
                    long net = sim.BranchRevenue(city, b.level) - sim.BranchCost(city, b.level);
                    Text(row, $"<b>{city.name}</b> {Dim(city.country)}  {Col($"Stufe {b.level}", Palette.Accent)}{rivalTag}\n" +
                              $"<size=16>gestern {Col(Money.Format(b.lastNetCents), b.lastNetCents >= 0 ? Palette.Money : Palette.Warning)} · erwartet etwa {Money.Format(net)}/Tag · seit Eröffnung {Money.Format(b.totalNetCents)}</size>",
                        19, Palette.Text, -1, 1);
                    string id = city.id;
                    if (b.level < Balance.BranchMaxLevel)
                    {
                        long cost = sim.BranchUpgradeCost(city, b.level);
                        var up = UiKit.Button(row, $"Ausbauen {Money.Format(cost)}", () => MarketAction(Command.UpgradeBranch(id)), 250, 48, accent: true);
                        up.interactable = c.moneyCents >= cost;
                    }
                    UiKit.Button(row, "Schließen", () => MarketAction(Command.CloseBranch(id)), 150, 48);
                }
                else
                {
                    long net = sim.BranchRevenue(city, 1) - sim.BranchCost(city, 1);
                    bool levelOk = c.level >= city.minLevel, repOk = c.reputation >= city.minReputation;
                    string req = (levelOk ? "" : Col($"ab Level {city.minLevel} ", Palette.Warning)) + (repOk ? "" : Col($"ab Ruf {city.minReputation}", Palette.Warning));
                    Text(row, $"<b>{city.name}</b> {Dim(city.country)}{rivalTag}\n<size=16>Kosten {Money.Format(sim.BranchCost(city, 1))}/Tag · erwarteter Gewinn etwa {Money.Format(net)}/Tag {req}</size>",
                        19, Palette.Text, -1, 1);
                    string id = city.id;
                    var open = UiKit.Button(row, $"Eröffnen {Money.Format(city.openCents)}", () => MarketAction(Command.OpenBranch(id)), 250, 48, accent: levelOk && repOk);
                    open.interactable = levelOk && repOk && c.moneyCents >= city.openCents;
                }
            }

            // ------------------------------------------------ takeovers
            Section("Übernahmen");
            Note("Kleine Firmen aus der Region stehen zum Verkauf. Sie zahlen ihren Gewinn jeden Morgen an dich. " +
                 $"Konkurrenten verkaufen erst, wenn sie deutlich kleiner sind als du (unter {Balance.RivalAcquireRatio * 100f:0} % deiner Marktmacht).");
            foreach (var o in mk.firmOffers)
            {
                var row = Row(64);
                Text(row, $"<b>{o.name}</b>  {Dim("zu verkaufen")}\n<size=16>etwa {Col(Money.Format(o.dailyProfitCents) + "/Tag", Palette.Money)} Gewinn</size>", 19, Palette.Text, -1, 1);
                int id = o.id;
                var b = UiKit.Button(row, $"Kaufen {Money.Format(o.priceCents)}", () => MarketAction(Command.BuyFirm(id)), 250, 48, accent: true);
                b.interactable = c.moneyCents >= o.priceCents;
            }
            if (mk.firmOffers.Count == 0) Note($"Gerade keine Firma zu verkaufen. Neue Angebote alle {Balance.FirmOfferIntervalDays} Tage.");
            foreach (var sub in mk.subsidiaries)
            {
                var row = Row(54);
                Text(row, $"<b>{sub.name}</b>  {Col("GEHÖRT DIR", Palette.Money)}  <size=16>etwa {Money.Format(sub.dailyProfitCents)}/Tag · bisher {Money.Format(sub.earnedCents)}</size>", 19, Palette.Text, -1, 1);
            }
        }

        RectTransform ShareRow(string name, float share, Color color, string info)
        {
            var row = Row(84);
            Text(row, name, 20, Palette.Text, 300);
            Text(row, $"<color={Palette.Rich(color)}>{Bar(share, 20)}</color> <b>{share:0} %</b>\n<size=15>{info}</size>", 19, Palette.Text, -1, 1);
            return row;
        }
    }
}
