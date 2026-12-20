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
        public const int ReputationOnTimeDelivery = 3;
        public const int ReputationFastBonus = 1;
        public const int ReputationFailedJob = -8;

        // Garage renovation (visible expansion step 1 -> 2)
        public const long GarageUpgradeCostCents = 1_200_00;
        public const int GarageUpgradeMinLevel = 2;
        public const int GarageUpgradeMinReputation = 30;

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
