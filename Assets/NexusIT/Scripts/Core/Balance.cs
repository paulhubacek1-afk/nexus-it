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

        // Data center (phase 6): heat, cooling, wear, failures, maintenance robot, delivery drone, SLA.
        public const float AmbientTempC = 22f;
        public const float TempPerExcessWatt = 0.012f;     // °C above ambient per watt of uncooled heat
        public const float TempResponseMinutes = 45f;      // how fast the room follows its target temperature
        public const float ThrottleTempC = 35f;            // servers throttle: hosting income halved
        public const float ShutdownTempC = 45f;            // thermal emergency shutdown
        public const float RestartTempC = 40f;             // servers restart below this
        public const int ThrottleIncomePercent = 50;
        public const float WearPerHour = 0.35f;            // health lost per online hour
        public const float WearPerDegreeAbove30 = 0.12f;
        public const float FailureBelowHealth = 70f;
        public const float FailurePerMilleFactor = 1.5f;   // per-hour failure chance in ‰ per health point below 70
        public const int RepairPercentOfPrice = 15;        // manual repair of a failed device
        public const int ServicePermillePerHealth = 1;     // maintenance: 0.1 % of the price per missing health point
        public const long MinServiceCents = 5_00;
        public const int RobotTravelMinutes = 8;
        public const int RobotRepairMinutes = 45;
        public const int RobotServiceMinutes = 20;
        public const float RobotServiceBelowHealth = 85f;
        public const long DronePadCostCents = 2_200_00;
        public const int DronePadMinLevel = 5;
        public const int RemoteJobChancePercent = 35;
        public const int RemoteBudgetBonusPercent = 35;
        public const int SlaChancePercent = 40;
        public const int SlaPayBonusPercent = 50;
        public const int SlaPercent = 99;

        // Software, anti-cheat and AI lab (phase 7).
        public const int DevPointsBase = 4, DevPointsPerSkill = 2;   // per developer and work hour
        public const int UpdatePercentOfDev = 35;
        public const int UpdateCostPercent = 25;
        public const float SalesDecayPerDay = 0.92f;
        public const float SalesFloor = 0.15f;
        public const float AiSalesFloor = 0.6f;
        public const int GuardStartDetection = 62;
        public static readonly int[] GuardCaps = { 72, 82, 90 };       // per heuristics level
        public const int GuardAiCapBonus = 6;
        public const int GuardSignatureGain = 12;
        public const int GuardSignaturePoints = 90;
        public static readonly int[] GuardHeuristicPoints = { 300, 500 };
        public static readonly int[] FalsePositivePerMille = { 10, 40, 120 };  // per client and day, by strictness
        public const int StrictnessDetectionBonus = 5;
        public const int GpuPointsPerHour = 12;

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
        public static long Salary(EmployeeRole role, int skill) =>
            role == EmployeeRole.ServerAdmin ? 70_00 + 20_00 * skill : role == EmployeeRole.Developer ? 80_00 + 25_00 * skill : 35_00 + 15_00 * skill;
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

        // Phase 8: competition and world market
        public const int MarketUnlockLevel = 8;

        // ---------------------------------------------------------------- phase 10: web studio
        public const int WebUnlockLevel = 3;
        public const int WebMaxOffers = 2;
        public const int WebMaxActive = 2;
        public const int WebOfferChancePercent = 70;
        public const int WebOfferDays = 2;
        public const int WebDeadlineDays = 3;
        public const long WebBasePayCents = 120_00;
        public const long WebPayPerReqCents = 70_00;
        public const int WebPayPercentPerLevel = 6;
        public const int WebMinScore = 60;
        public const int WebXpBase = 40;
        public const int WebXpPerReq = 15;
        public const int WebLateReputation = 3;
        public const int WebKeepFinished = 6;
        public const int MaxOpenTenders = 2;
        public const int TenderChancePercent = 60;
        public const int TenderBidDays = 2;              // awarded on the second morning
        public const int TenderMissedDaysCancel = 3;
        public const int PriceWarBudgetPercent = 90;     // job budgets while a rival undercuts
        public const int PriceWarDays = 3;
        public const int RivalEventPerMille = 120;       // per rival and morning
        public const float RivalAcquireRatio = 0.4f;     // a rival is for sale below this share of the player's power
        public const long RivalPricePerPower = 800_00;
        public const long RivalProfitPerPower = 10_00;
        public const int FirmPriceDays = 20;             // local firms cost 20 days of their profit
        public const int FirmOfferIntervalDays = 5;
        public const int LocalRivalRevenuePercent = 80;  // a branch earns less where a rival has an office
        public static readonly float[] BranchLevelRevenue = { 1f, 1.6f, 2.2f };
        public const int BranchMaxLevel = 3;
        public const int SoftwareCompetitionFloorPercent = 60;
    }
}
