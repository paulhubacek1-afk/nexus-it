namespace NexusIT.Core
{
    /// <summary>Every tuning number of the garage phase in one place.</summary>
    public static class Balance
    {
        // Time: 1 real second = 2 game minutes -> one game day = 12 real minutes.
        public const float GameMinutesPerRealSecond = 2f;
        public const int DayStartHour = 8;

        public const long StartMoneyCents = 250_00;
        public const int StartReputation = 20;

        // Rent is debited every RentIntervalDays at 08:00.
        public const long RentCents = 300_00;
        public const int RentIntervalDays = 2;
        public const long ReminderFeeCents = 0;
        public const long DunningFeeCents = 30_00;
        public const long CollectionFeeCents = 90_00;

        // Job board
        public const int MaxOpenOffers = 3;
        public const int OfferLifetimeMinutes = 6 * 60;
        public const int MinOfferGapMinutes = 40;
        public const int MaxOfferGapMinutes = 100;
        public const int IntakeSpots = 3;
        public const int PickupSpots = 2;

        // Rewards
        public const int XpDiagnose = 5;
        public const int XpPartSwap = 5;
        public const int XpOsInstall = 10;
        public const int XpVirusRemoval = 10;
        public const int ReputationFailedJob = -8;

        // Garage renovation (visible expansion step 1 -> 2)
        public const long GarageUpgradeCostCents = 1_200_00;
        public const int GarageUpgradeMinLevel = 2;
        public const int GarageUpgradeMinReputation = 30;
        public const long RenovatedRentCents = 450_00;   // the landlord wants his share of the nicer garage

        // Bank loans (phase 2): one loan at a time, flat interest, paid back in daily installments at 08:00.
        public static readonly long[] LoanAmountsCents = { 500_00, 1_500_00, 4_000_00 };
        public static readonly int[] LoanMinLevel = { 1, 2, 3 };
        public static readonly int[] LoanMinReputation = { 0, 25, 40 };
        public const int LoanInterestPercent = 12;
        public const int LoanDays = 10;

        // Parts market: every morning each part type moves a few percent within a band.
        public const int MarketMinPercent = 75;
        public const int MarketMaxPercent = 130;
        public const int MarketMaxDailyStep = 9;
        public const int UsedPricePercent = 55;
        public const int UsedDefectChancePercent = 20;

        // Seizure (Pfändung) before insolvency: seized goods count at half their value. Work tools are protected.
        public const int SeizureValuePercent = 50;

        // Customers
        public const int RegularCustomerChancePercent = 30;
        public const int RegularBudgetBonusPercent = 15;
        public const int MaxRegularCustomers = 8;

        // Annex (garage level 3, phase 3): an office and server room behind the garage, furnished on a grid.
        public const long AnnexCostCents = 2_500_00;
        public const int AnnexMinLevel = 3;
        public const int AnnexMinReputation = 35;
        public const long AnnexRentCents = 700_00;
        public const int AnnexCellsX = 6;
        public const int AnnexCellsZ = 5;
        public const int FurnitureRefundPercent = 50;

        // Server corner: the building's fiber router has a few LAN ports, the circuit limits the load.
        public const int RouterPorts = 4;
        public const int RackSlots = 4;
        public const long CableCostCents = 5_00;
        public static readonly int[] CircuitWatts = { 600, 1_500, 4_000 };
        public static readonly long[] CircuitUpgradeCents = { 0, 900_00, 2_800_00 };
        public const long EnergyCentsPerKwh = 35;

        /// <summary>The walkway from the garage door into the annex stays free.</summary>
        public static bool AnnexCellBlocked(int x, int z) => z == 0 && (x == 3 || x == 4);   // door at world x 0.4..1.6

        public static int ReputationForRating(int stars) => stars >= 5 ? 4 : stars == 4 ? 3 : 1;

        /// <summary>Total XP needed to reach a level (level 1 = 0 XP).</summary>
        public static int XpForLevel(int level)
        {
            if (level <= 1) return 0;
            int n = level - 1;
            return 120 * n + 60 * n * (n - 1);   // 120, 360, 720, 1200, ...
        }

        public static int WorkbenchSpots(int garageLevel) => garageLevel >= 2 ? 2 : 1;

        // Staff (phase 4). Technicians need a workbench of their own; one bench always stays free for the player.
        public const int StaffMinLevel = 2;
        public const int AdminMinGarageLevel = 3;
        public const int ApplicantCount = 3;
        public const int WorkStartHour = 7;
        public const int WorkEndHour = 20;
        public static long Salary(EmployeeRole role, int skill) => role == EmployeeRole.ServerAdmin ? 70_00 + 20_00 * skill : 35_00 + 15_00 * skill;
        public const int MaxSkill = 5;
        public static long TrainingCost(int skill) => 120_00 * skill;
        public const int TrainingMinutes = 4 * 60;
        public static readonly string[] Ranks = { "Junior", "Fachkraft", "Senior", "Teamleitung" };
        public static readonly int[] RankXp = { 0, 60, 180, 400 };
        public const int PromotionSalaryPercent = 20;
        public const int RepairBaseMinutes = 90;
        public const int RepairMinutesPerFault = 60;
        public const float FatiguePerWorkMinute = 0.11f;
        public const int RestAtFatigue = 90;
        public const int RestMinutes = 45;
        public const int UnpaidMotivationLoss = 25;
        public const int StaffSeizureMotivationLoss = 30;
        public const int AdminHostingBonusPercent = 20;
        public const int AdminEnergySavingPercent = 10;

        // Career (phase 5)
        public const int XpPerContractServer = 20;
    }
}
