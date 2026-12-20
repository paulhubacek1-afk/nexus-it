using System;
using System.Collections.Generic;

namespace NexusIT.Core
{
    public enum PerkBranch { Technik, Unternehmen, Netzwerk }

    /// <summary>
    /// A permanent unlock from the career shop (phase 5). Paid with earned XP (the company level does not drop),
    /// sometimes plus money. Tier 3 of each branch is a master perk: only one branch can be mastered.
    /// </summary>
    [Serializable]
    public class PerkDef
    {
        public string id;
        public string name;
        public PerkBranch branch;
        public int tier;              // 1..3
        public int xpCost;
        public long moneyCents;
        public int minLevel;
        public bool needsAnnex;
        public string effect;         // what it does, shown in the shop
    }

    public static class Perks
    {
        public const string UsedPartsExpert = "tech_parts";
        public const string ExpressService = "tech_express";
        public const string MasterWorkshop = "tech_master";
        public const string WordOfMouth = "biz_word";
        public const string StaffDevelopment = "biz_people";
        public const string BuyingGroup = "biz_master";
        public const string EfficientPsus = "net_psu";
        public const string HostingContracts = "net_contracts";
        public const string DataCenterKnowHow = "net_master";

        public static readonly List<PerkDef> All = new List<PerkDef>
        {
            new PerkDef { id = UsedPartsExpert, name = "Teilekenner", branch = PerkBranch.Technik, tier = 1, xpCost = 60, minLevel = 2,
                effect = "Du erkennst kaputte Gebrauchtteile schon beim Händler: nur noch 8 % statt 20 % sind defekt." },
            new PerkDef { id = ExpressService, name = "Expressservice", branch = PerkBranch.Technik, tier = 2, xpCost = 150, moneyCents = 300_00, minLevel = 3,
                effect = "Expressbonus schon bei 60 % der Frist statt 50 %, und er beträgt 20 % statt 10 %." },
            new PerkDef { id = MasterWorkshop, name = "Meisterbetrieb", branch = PerkBranch.Technik, tier = 3, xpCost = 300, moneyCents = 1_500_00, minLevel = 5,
                effect = "Meisterbrief an der Wand: Kunden zahlen 20 % mehr, Aufträge bringen 25 % mehr XP." },

            new PerkDef { id = WordOfMouth, name = "Mundpropaganda", branch = PerkBranch.Unternehmen, tier = 1, xpCost = 60, minLevel = 2,
                effect = "Kunden melden sich 25 % öfter, ein Auftrag mehr steht gleichzeitig zur Auswahl." },
            new PerkDef { id = StaffDevelopment, name = "Personalentwicklung", branch = PerkBranch.Unternehmen, tier = 2, xpCost = 150, moneyCents = 300_00, minLevel = 3,
                effect = "Mitarbeiter arbeiten 10 % schneller, Schulungen kosten 30 % weniger." },
            new PerkDef { id = BuyingGroup, name = "Einkaufsverbund", branch = PerkBranch.Unternehmen, tier = 3, xpCost = 300, moneyCents = 1_500_00, minLevel = 5,
                effect = "Mitglied im Händlerverbund: alle Ersatzteile (neu und gebraucht) 15 % günstiger." },

            new PerkDef { id = EfficientPsus, name = "Effiziente Netzteile", branch = PerkBranch.Netzwerk, tier = 1, xpCost = 80, minLevel = 3, needsAnnex = true,
                effect = "Server und Switches ziehen 20 % weniger Strom: mehr Geräte pro Stromkreis, kleinere Stromrechnung." },
            new PerkDef { id = HostingContracts, name = "Hosting-Verträge", branch = PerkBranch.Netzwerk, tier = 2, xpCost = 150, moneyCents = 500_00, minLevel = 4, needsAnnex = true,
                effect = "Neuer Auftragstyp: Firmen mieten Serverkapazität für mehrere Tage und zahlen nach Verfügbarkeit (Terminal: Aufträge)." },
            new PerkDef { id = DataCenterKnowHow, name = "Rechenzentrums-Know-how", branch = PerkBranch.Netzwerk, tier = 3, xpCost = 300, moneyCents = 1_500_00, minLevel = 5, needsAnnex = true,
                effect = "Hosting bringt 25 % mehr, Hosting-Verträge zahlen 20 % mehr." },
        };

        public static PerkDef Get(string id)
        {
            foreach (var p in All) if (p.id == id) return p;
            return null;
        }

        public static string BranchName(PerkBranch b) =>
            b == PerkBranch.Technik ? "Technik" : b == PerkBranch.Unternehmen ? "Unternehmen" : "Netzwerk & Server";

        public static PerkDef Previous(PerkDef p)
        {
            foreach (var x in All) if (x.branch == p.branch && x.tier == p.tier - 1) return x;
            return null;
        }
    }
}
