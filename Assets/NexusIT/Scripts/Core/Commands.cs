using System;

namespace NexusIT.Core
{
    public enum CommandType
    {
        AcceptJob,
        BuyItem,
        ToggleCase,
        Diagnose,
        RemovePart,
        InstallPart,
        InstallOs,
        RemoveVirus,
        PowerTest,
        PickUpComputer,
        PlaceComputer,
        SellScrap,
        PayDebt,
        UpgradeGarage,
        BuyUsed,
        TakeLoan,
        RepayLoan,
        PlaceFurniture,
        RemoveFurniture,
        InstallDevice,
        RemoveDevice,
        ConnectCable,
        DisconnectCable,
        ResetBreaker,
        UpgradeCircuit,
        HireApplicant,
        FireEmployee,
        TrainEmployee,
        PromoteEmployee,
        BuyPerk,
        AcceptContract,
        ServiceDevice,
        BuyDronePad,
        StartSoftware,      // defId: new product or an update of a released one
        StartGuardTask,     // spot: 0 signatures, 1 heuristics
        SetStrictness,      // spot: 0..2
        AcceptGuardClient,  // target: offer id
        StartResearch,
        BidTender,          // target: tender id, spot: 0..2 (günstig, normal, premium)
        OpenBranch,         // defId: city id
        UpgradeBranch,      // defId: city id
        CloseBranch,        // defId: city id
        BuyFirm,            // target: firm offer id
        AcquireRival,       // defId: rival id
        ReleaseCarried,     // host only: target = player id that left; its carried device goes back to a shelf
        AcceptWebJob,       // target: web job id
        SaveWebFile,        // target: web job id, defId: file name, text: content
        DeleteWebFile,      // target: web job id, defId: file name
        PublishWebJob,      // target: web job id
    }

    /// <summary>
    /// Every change a player makes is a Command. In singleplayer it runs straight on the local Simulation;
    /// in multiplayer the client only sends it and the host's Simulation validates and applies it
    /// (money, inventory, XP and jobs are never decided by the client).
    /// Flat struct on purpose: trivially serializable for saves, replays and network messages.
    /// </summary>
    [Serializable]
    public struct Command
    {
        public CommandType type;
        public int playerId;
        public int target;      // job id or computer id
        public int itemUid;
        public PartType slot;
        public SpotArea area;
        public int spot;
        public string defId;
        public int x, z, rot;           // grid placement
        public int deviceB, portB;      // second cable end (first end: target + spot)
        public string text;             // longer payload: a web file's content

        public static Command AcceptJob(int jobId) => new Command { type = CommandType.AcceptJob, target = jobId };
        public static Command Buy(string defId) => new Command { type = CommandType.BuyItem, defId = defId };
        public static Command ToggleCase(int pc) => new Command { type = CommandType.ToggleCase, target = pc };
        public static Command Diagnose(int pc) => new Command { type = CommandType.Diagnose, target = pc };
        public static Command RemovePart(int pc, PartType slot) => new Command { type = CommandType.RemovePart, target = pc, slot = slot };
        public static Command InstallPart(int pc, PartType slot, int itemUid) => new Command { type = CommandType.InstallPart, target = pc, slot = slot, itemUid = itemUid };
        public static Command InstallOs(int pc) => new Command { type = CommandType.InstallOs, target = pc };
        public static Command RemoveVirus(int pc) => new Command { type = CommandType.RemoveVirus, target = pc };
        public static Command PowerTest(int pc) => new Command { type = CommandType.PowerTest, target = pc };
        public static Command PickUp(int pc) => new Command { type = CommandType.PickUpComputer, target = pc };
        public static Command Place(int pc, SpotArea area, int spot) => new Command { type = CommandType.PlaceComputer, target = pc, area = area, spot = spot };
        public static Command SellScrap() => new Command { type = CommandType.SellScrap };
        public static Command PayDebt() => new Command { type = CommandType.PayDebt };
        public static Command UpgradeGarage() => new Command { type = CommandType.UpgradeGarage };
        public static Command BuyUsed(string defId) => new Command { type = CommandType.BuyUsed, defId = defId };
        public static Command TakeLoan(int offerIndex) => new Command { type = CommandType.TakeLoan, target = offerIndex };
        public static Command RepayLoan() => new Command { type = CommandType.RepayLoan };
        public static Command PlaceFurniture(string defId, int x, int z, int rot) => new Command { type = CommandType.PlaceFurniture, defId = defId, x = x, z = z, rot = rot };
        public static Command RemoveFurniture(int uid) => new Command { type = CommandType.RemoveFurniture, target = uid };
        public static Command InstallDevice(int rackUid, int slot, int itemUid) => new Command { type = CommandType.InstallDevice, target = rackUid, spot = slot, itemUid = itemUid };
        public static Command RemoveDevice(int deviceUid) => new Command { type = CommandType.RemoveDevice, target = deviceUid };
        public static Command ConnectCable(int deviceA, int portA, int deviceB, int portB) =>
            new Command { type = CommandType.ConnectCable, target = deviceA, spot = portA, deviceB = deviceB, portB = portB };
        public static Command DisconnectCable(int device, int port) => new Command { type = CommandType.DisconnectCable, target = device, spot = port };
        public static Command ResetBreaker() => new Command { type = CommandType.ResetBreaker };
        public static Command UpgradeCircuit() => new Command { type = CommandType.UpgradeCircuit };
        public static Command Hire(int applicantId) => new Command { type = CommandType.HireApplicant, target = applicantId };
        public static Command Fire(int employeeId) => new Command { type = CommandType.FireEmployee, target = employeeId };
        public static Command Train(int employeeId) => new Command { type = CommandType.TrainEmployee, target = employeeId };
        public static Command BuyPerk(string perkId) => new Command { type = CommandType.BuyPerk, defId = perkId };
        public static Command AcceptContract(int contractId) => new Command { type = CommandType.AcceptContract, target = contractId };
        public static Command ServiceDevice(int deviceUid) => new Command { type = CommandType.ServiceDevice, target = deviceUid };
        public static Command StartSoftware(string defId) => new Command { type = CommandType.StartSoftware, defId = defId };
        public static Command StartGuardTask(int kind) => new Command { type = CommandType.StartGuardTask, spot = kind };
        public static Command SetStrictness(int level) => new Command { type = CommandType.SetStrictness, spot = level };
        public static Command AcceptGuardClient(int offerId) => new Command { type = CommandType.AcceptGuardClient, target = offerId };
        public static Command StartResearch() => new Command { type = CommandType.StartResearch };
        public static Command BidTender(int tenderId, int level) => new Command { type = CommandType.BidTender, target = tenderId, spot = level };
        public static Command OpenBranch(string cityId) => new Command { type = CommandType.OpenBranch, defId = cityId };
        public static Command UpgradeBranch(string cityId) => new Command { type = CommandType.UpgradeBranch, defId = cityId };
        public static Command CloseBranch(string cityId) => new Command { type = CommandType.CloseBranch, defId = cityId };
        public static Command BuyFirm(int offerId) => new Command { type = CommandType.BuyFirm, target = offerId };
        public static Command AcquireRival(string rivalId) => new Command { type = CommandType.AcquireRival, defId = rivalId };
        public static Command AcceptWebJob(int jobId) => new Command { type = CommandType.AcceptWebJob, target = jobId };
        public static Command SaveWebFile(int jobId, string file, string content) => new Command { type = CommandType.SaveWebFile, target = jobId, defId = file, text = content };
        public static Command DeleteWebFile(int jobId, string file) => new Command { type = CommandType.DeleteWebFile, target = jobId, defId = file };
        public static Command PublishWebJob(int jobId, string expectedFiles = null) => new Command { type = CommandType.PublishWebJob, target = jobId, text = expectedFiles };
        public static Command ReleaseCarried(int playerId) => new Command { type = CommandType.ReleaseCarried, target = playerId };
        public static Command BuyDronePad() => new Command { type = CommandType.BuyDronePad };
        public static Command Promote(int employeeId) => new Command { type = CommandType.PromoteEmployee, target = employeeId };
    }

    public readonly struct CommandResult
    {
        public readonly bool ok;
        public readonly string message;

        CommandResult(bool ok, string message) { this.ok = ok; this.message = message; }

        public static CommandResult Ok(string msg = "") => new CommandResult(true, msg);
        public static CommandResult Fail(string msg) => new CommandResult(false, msg);
    }

    public enum SimEventType
    {
        Notice,
        MoneyChanged,
        JobOffered,
        JobAccepted,
        JobFinished,
        ComputerSpawned,
        ComputerChanged,
        ComputerMoved,
        ComputerRemoved,
        InventoryChanged,
        TestResult,
        XpGained,
        LevelUp,
        RentPaid,
        RentMissed,
        Bankrupt,
        GarageUpgraded,
        MarketChanged,
        LoanChanged,
        Seizure,
        FurnitureChanged,
        DevicesChanged,
        CablesChanged,
        PowerChanged,
        ServerStatus,
        StaffChanged,
        PerkUnlocked,
        ContractsChanged,
        DataCenter,         // temperature, failures, repairs (id = device uid or 0)
        RobotChanged,       // id = target device, amount = RobotStatus
        SoftwareChanged,    // team task, products, guard, research (amount 9 = NEXUS AI released)
        DroneFlight,        // id = job id, amount 1 = bringing a device, 0 = taking it back, 2 = pad built
        WorldMarket,        // phase 8: amount 0 info, 1 tender won, 2 branch opened, 3 takeover, 4 rival news, 5 market opened, 9 market leader
        WebStudio,          // phase 10: id = web job; amount 0 offer/info, 1 accepted, 2 files changed, 3 published
    }

    public enum Tone { Neutral, Good, Bad, Warning }

    public struct SimEvent
    {
        public SimEventType type;
        public int id;
        public long amount;
        public string text;
        public Tone tone;
    }
}
