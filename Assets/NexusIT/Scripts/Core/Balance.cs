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
    }
}
