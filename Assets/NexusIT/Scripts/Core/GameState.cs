using System;
using System.Collections.Generic;

namespace NexusIT.Core
{
    // All persistent state lives in these plain [Serializable] classes (lists only, no dictionaries),
    // so the same data can be written by Unity's JsonUtility, sent over the network and validated by a server.

    public enum ItemKind { Part, Tool, Device }

    [Serializable]
    public class InventoryItem
    {
        public int uid;
        public string defId;
        public ItemKind kind;
        public bool defective;
        public bool used;           // bought used: its condition is unknown until it is tested in a PC

        /// <summary>Defects the player knows about (a used part's hidden defect only shows in a PC).</summary>
        public bool KnownDefective => defective && !used;
    }

    [Serializable]
    public class InstalledPart
    {
        public PartType slot;
        public string partId;      // empty = slot is empty
        public bool defective;
        public bool diagnosed;     // the player has seen this part's real condition

        public bool IsEmpty => string.IsNullOrEmpty(partId);
    }

    /// <summary>Where a computer physically is. Spots are numbered per area.</summary>
    public enum SpotArea { Intake, Workbench, Pickup, Carried }

    [Serializable]
    public class ComputerState
    {
        public int id;
        public string modelId;
        public int jobId;
        public List<InstalledPart> parts = new List<InstalledPart>();
        public OsState os;
        public bool osDiagnosed;
        public bool caseOpen;
        public bool passedTest;
        public string lastTestResult = "";
        public SpotArea area;
        public int spot;
        public int carriedBy = -1;

        public InstalledPart Slot(PartType t)
        {
            foreach (var p in parts) if (p.slot == t) return p;
            return null;
        }
    }

    public enum JobStatus { Offered, Accepted, Repaired, Delivered, Failed, Expired }

    [Serializable]
    public class JobState
    {
        public int id;
        public string customer;
        public string modelId;
        public string symptom;
        public int difficulty;          // 1..3
        public long budgetCents;
        public int xpReward;
        public JobStatus status;
        public long offeredUntilMinute;
        public long acceptedAtMinute;
        public long deadlineMinute;
        public int computerId;
        public long paidCents;
        // The faults are fixed when the job is offered, so the customer's description matches the machine that arrives.
        public List<PartType> faultyParts = new List<PartType>();
        public List<PartType> fixedParts = new List<PartType>();   // faults already rewarded with XP
        public bool introductory;       // optional starter job using tools already in the inventory
        public bool regular;            // a regular customer: pays a bit more, expects good work
        public int rating;              // 1..5 stars after delivery
        public OsState faultOs = OsState.Ok;
        public bool remote;             // phase 6: far-away customer, the drone brings and returns the device
    }

    [Serializable]
    public class CompanyState
    {
        public string name = "Garagen-IT";
        public long moneyCents;
        public int xp;
        public int level = 1;
        public int reputation;          // 0..100
        public int garageLevel = 1;

        public long rentCents;
        public long nextRentMinute;
        public long debtCents;
        public int dunningStage;        // 0 ok, 1 Zahlungserinnerung, 2 Mahnung, 3 Inkasso, 4 Insolvenz
        public long lastDunningDay;     // missed rent and loan rate on the same morning escalate only once
        public bool bankrupt;

        public long loanBalanceCents;   // still owed to the bank, interest included
        public long loanInstallmentCents;
        public int loansTaken;
        public int seizures;

        public bool dronePad;           // phase 6: delivery drone pad in front of the garage
        public int xpSpent;             // XP spent in the career shop; the level counts all XP ever earned
        public List<string> perks = new List<string>();
    }

    /// <summary>A piece of furniture the player placed on the annex grid (phase 3).</summary>
    [Serializable]
    public class PlacedFurniture
    {
        public int uid;
        public string defId;
        public int x, z;        // grid cell of the footprint's minimum corner
        public int rot;         // 0..3, quarter turns; rot 0 = front faces the garage
        public int spot = -1;   // workbench spot index for placed workbenches
    }

    /// <summary>A switch or server mounted in a rack slot.</summary>
    [Serializable]
    public class RackDevice
    {
        public int uid;
        public string defId;
        public int rackUid;
        public int slot;
        public bool online;         // last computed network state (for change events)
        public int onlineMinutes;   // online minutes in the current billing hour
        public float health = 100f; // phase 6: wear; below 70 the device can fail
        public bool failed;         // hardware failure: offline until repaired
    }

    /// <summary>A patch cable between two ports. Device 0 is the building's fiber router.</summary>
    [Serializable]
    public class CableLink
    {
        public int uid;
        public int deviceA, portA;
        public int deviceB, portB;
    }

    [Serializable]
    public class FacilityState
    {
        public List<PlacedFurniture> furniture = new List<PlacedFurniture>();
        public List<RackDevice> devices = new List<RackDevice>();
        public List<CableLink> cables = new List<CableLink>();
        public int circuitLevel;            // index into Balance.CircuitWatts
        public bool breakerTripped;
        public long energyWattMinutes;      // since the last electricity bill
        public long hostingEarnedCents;
        public long hostingTodayCents;
        public bool firstServerOnline;

        // Phase 6: server room climate and the maintenance robot.
        public float roomTempC = Balance.AmbientTempC;
        public bool throttled, overheated;
        public RobotStatus robotStatus;
        public int robotTarget;             // device uid
        public long robotPhaseEnd;
        public bool robotNoMoneyWarned;
    }

    public enum RobotStatus { Docked, Moving, Working, Returning }

    public enum EmployeeRole { Technician, ServerAdmin, Developer }
    public enum EmployeeStatus { OffDuty, Idle, Working, Resting, Training, Blocked }

    /// <summary>An applicant or an employee (phase 4). Same data: hiring moves the record from one list to the other.</summary>
    [Serializable]
    public class EmployeeState
    {
        public int id;
        public string name;
        public EmployeeRole role;
        public int skill;               // 1..5: fewer mistakes, shorter repairs
        public int speedPercent;        // personal work pace, 80..130
        public long salaryCents;        // per day, paid at 08:00
        public float motivation;        // 0..100; at 0 they quit
        public float fatigue;           // 0..100; rises while working, falls at night and on breaks
        public int xp;
        public int rank;                // index into Balance.Ranks
        public int bench = -1;          // workbench spot of a technician
        public int computerId;          // PC being repaired (0 = none)
        public float workDone, workTotal;
        public EmployeeStatus status;
        public long busyUntilMinute;    // end of break or training
        public string note = "";        // why work is blocked, shown in the terminal
        public int jobsDone;
        public long hiredMinute;
    }

    /// <summary>A company renting server capacity for a few days (phase 5). Paid each morning by availability.</summary>
    [Serializable]
    public class HostingContract
    {
        public int id;
        public string customer;
        public int servers;
        public long payPerDayCents;
        public int days, daysLeft;
        public long startedMinute;
        public int hoursUp, hoursDown;          // since the last morning
        public int uptimeHoursTotal, hoursTotal;
        public bool down;
        public int slaPercent;                  // phase 6: 0 = none, else guaranteed availability
        public long penaltyPerHourCents;        // SLA penalty per hour of outage
    }

    public enum DevTaskKind { Product, Update, Signatures, Heuristics }

    /// <summary>What the development team is working on (phase 7). One task at a time.</summary>
    [Serializable]
    public class DevTask
    {
        public DevTaskKind kind;
        public string defId;
        public float progress, required;
        public float skillWork;         // Σ skill × work, for the release quality
    }

    [Serializable]
    public class SoftwareProduct
    {
        public string defId;
        public int version = 1;
        public int quality;             // 30..100
        public long lastUpdateDay;      // sales decay from here
        public long earnedCents;
    }

    [Serializable]
    public class GuardClient
    {
        public int id;
        public string studio;
        public int players;
        public long feePerDayCents;
        public int satisfaction = 70;
    }

    [Serializable]
    public class SoftwareState
    {
        public bool hasTask;
        public DevTask task = new DevTask();
        public List<SoftwareProduct> products = new List<SoftwareProduct>();

        // NEXUS Guard
        public float detection;
        public int heuristicLevel;
        public int strictness = 1;
        public List<GuardClient> clients = new List<GuardClient>();
        public List<GuardClient> offers = new List<GuardClient>();
        public int falsePositives;

        // AI lab
        public int researchIndex;       // next step in SoftwareCatalog.Research
        public bool researching;
        public float researchPoints;
    }

    public enum TenderKind { Service, Hosting, Software }
    public enum TenderStatus { Open, Running, Done, Lost, Cancelled }

    /// <summary>A public call for bids (phase 8): the cheapest good offer wins, then it has to be delivered daily.</summary>
    [Serializable]
    public class TenderState
    {
        public int id;
        public string buyer;
        public TenderKind kind;
        public int need;                // technicians, servers or minimum software quality
        public string defId;            // software tenders: which product
        public int days, daysLeft, missedDays;
        public long payPerDayCents, bonusCents;
        public int closesDay;           // awarded on this morning
        public int bidPercent;          // 0 = no bid, else 85 / 100 / 115
        public TenderStatus status;
        public string winner = "";
    }

    [Serializable]
    public class RivalState
    {
        public string id;
        public float power;
        public int reputation;
        public int softwareQuality;
        public int priceWarDays;
        public bool acquired;
        public List<string> cities = new List<string>();
    }

    [Serializable]
    public class BranchState
    {
        public string cityId;
        public int level = 1;
        public int openedDay;
        public long lastNetCents;
        public long totalNetCents;
    }

    /// <summary>A bought company: a local firm or a former rival. Pays a daily profit.</summary>
    [Serializable]
    public class SubsidiaryState
    {
        public int id;
        public string name;
        public long dailyProfitCents;
        public long priceCents;         // offers only
        public string rivalId = "";     // set when this was a rival
        public long earnedCents;
    }

    [Serializable]
    public class MarketState
    {
        public bool open;               // unlocked at Balance.MarketUnlockLevel
        public List<RivalState> rivals = new List<RivalState>();
        public List<TenderState> tenders = new List<TenderState>();
        public List<BranchState> branches = new List<BranchState>();
        public List<SubsidiaryState> subsidiaries = new List<SubsidiaryState>();
        public List<SubsidiaryState> firmOffers = new List<SubsidiaryState>();
        public int firmOffersDay;
        public int tendersWon, tendersLost;
        public bool leader;             // the "market leader" moment was shown
    }

    [Serializable]
    public class GameStats
    {
        public int jobsDelivered;
        public int jobsFailed;
        public long earnedCents;
        public long spentCents;
        public int partsSwapped;
        public int ratingSum;
        public int ratingCount;
    }

    [Serializable]
    public class LogEntry
    {
        public long minute;
        public string text;
    }

    [Serializable]
    public class GameState
    {
        public int saveVersion = 9;
        public int seed;
        public uint rng;
        public long minute;             // game time in minutes since day 1, 00:00
        public float minuteFraction;
        public long nextOfferMinute;
        public int nextId = 1;

        public CompanyState company = new CompanyState();
        public List<InventoryItem> inventory = new List<InventoryItem>();
        public List<ComputerState> computers = new List<ComputerState>();
        public List<JobState> jobs = new List<JobState>();
        public List<LogEntry> log = new List<LogEntry>();
        public GameStats stats = new GameStats();
        public List<int> marketPercent = new List<int>();        // price level per PartType, 100 = list price
        public List<int> marketYesterday = new List<int>();
        public List<string> regulars = new List<string>();
        public FacilityState facility = new FacilityState();
        public List<EmployeeState> employees = new List<EmployeeState>();
        public List<EmployeeState> applicants = new List<EmployeeState>();
        public long applicantsDay;
        public List<HostingContract> contracts = new List<HostingContract>();
        public List<HostingContract> contractOffers = new List<HostingContract>();
        public SoftwareState software = new SoftwareState();
        public MarketState market = new MarketState();
        public WebState web = new WebState();

        public int Day => (int)(minute / (24 * 60)) + 1;
        public int HourOfDay => (int)(minute / 60 % 24);
        public int MinuteOfHour => (int)(minute % 60);

        public ComputerState Computer(int id)
        {
            foreach (var c in computers) if (c.id == id) return c;
            return null;
        }

        public JobState Job(int id)
        {
            foreach (var j in jobs) if (j.id == id) return j;
            return null;
        }

        public InventoryItem Item(int uid)
        {
            foreach (var i in inventory) if (i.uid == uid) return i;
            return null;
        }

        public EmployeeState Employee(int id)
        {
            foreach (var e in employees) if (e.id == id) return e;
            return null;
        }

        /// <summary>The technician whose own workbench this is, or null.</summary>
        public EmployeeState BenchOwner(int spot)
        {
            foreach (var e in employees) if (e.role == EmployeeRole.Technician && e.bench == spot) return e;
            return null;
        }

        public ComputerState ComputerAt(SpotArea area, int spot)
        {
            foreach (var c in computers) if (c.area == area && c.spot == spot) return c;
            return null;
        }
    }
}
