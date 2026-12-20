using System;
using System.Collections.Generic;

namespace NexusIT.Core
{
    /// <summary>Hardware slot / part category inside a computer.</summary>
    public enum PartType { Psu, Cpu, Ram, Cooler, Gpu, Storage }

    public enum OsState { Ok, Corrupted, Infected, Missing }

    public enum ToolKind { Screwdriver, DiagnosticStick, InstallUsb, AntivirusUsb }

    /// <summary>A purchasable hardware part. Tier = hardware generation (CPU and RAM must match the board's tier).</summary>
    [Serializable]
    public class PartDef
    {
        public string id;
        public string name;
        public PartType type;
        public int tier;
        public long priceCents;
        public long scrapCents;
    }

    [Serializable]
    public class ToolDef
    {
        public string id;
        public string name;
        public ToolKind kind;
        public long priceCents;
        public string description;
    }

    public enum FurnitureKind { Workbench, ServerRack, Cooling, RobotDock, DevDesk, GpuCluster }

    /// <summary>Furniture for the annex grid. Size in grid cells (1 m) before rotation.</summary>
    [Serializable]
    public class FurnitureDef
    {
        public string id;
        public string name;
        public FurnitureKind kind;
        public int sizeX = 1, sizeZ = 1;
        public long priceCents;
        public int minLevel;
        public string description;
        public int watts;           // electrical load on the annex circuit (phase 6)
        public int coolingWatts;    // heat this unit removes from the server room (phase 6)
    }

    public enum DeviceKind { Switch, Server }

    /// <summary>Rack-mounted network hardware. Servers earn hosting money per hour while they are online.</summary>
    [Serializable]
    public class DeviceDef
    {
        public string id;
        public string name;
        public DeviceKind kind;
        public int ports;
        public int watts;
        public long priceCents;
        public long incomeCentsPerHour;
        public int minLevel;
        public string description;
    }

    /// <summary>A customer computer model: which part sits in which slot when it is healthy.</summary>
    [Serializable]
    public class ComputerModel
    {
        public string id;
        public string name;
        public int boardTier;
        public int minCompanyLevel;
        public List<string> partIds = new List<string>();
    }

    /// <summary>
    /// All static game content. Plain C# so the simulation can run without Unity (tests, dedicated server);
    /// in Unity it is wrapped by a ScriptableObject (ContentDatabaseAsset) so designers can edit it.
    /// </summary>
    [Serializable]
    public class ContentDatabase
    {
        public List<PartDef> parts = new List<PartDef>();
        public List<ToolDef> tools = new List<ToolDef>();
        public List<ComputerModel> models = new List<ComputerModel>();
        public List<string> customerNames = new List<string>();
        public List<FurnitureDef> furniture = new List<FurnitureDef>();
        public List<DeviceDef> devices = new List<DeviceDef>();

        [NonSerialized] Dictionary<string, PartDef> _parts;
        [NonSerialized] Dictionary<string, ToolDef> _tools;
        [NonSerialized] Dictionary<string, ComputerModel> _models;

        void Index()
        {
            if (_parts != null) return;
            _parts = new Dictionary<string, PartDef>();
            foreach (var p in parts) _parts[p.id] = p;
            _tools = new Dictionary<string, ToolDef>();
            foreach (var t in tools) _tools[t.id] = t;
            _models = new Dictionary<string, ComputerModel>();
            foreach (var m in models) _models[m.id] = m;
        }

        /// <summary>Call after editing the lists at runtime.</summary>
        public void Reindex() { _parts = null; Index(); }

        public PartDef Part(string id) { Index(); return id != null && _parts.TryGetValue(id, out var p) ? p : null; }
        public ToolDef Tool(string id) { Index(); return id != null && _tools.TryGetValue(id, out var t) ? t : null; }
        public ComputerModel Model(string id) { Index(); return id != null && _models.TryGetValue(id, out var m) ? m : null; }

        public FurnitureDef Furniture(string id)
        {
            if (furniture != null) foreach (var f in furniture) if (f.id == id) return f;
            return null;
        }

        public DeviceDef Device(string id)
        {
            if (devices != null) foreach (var d in devices) if (d.id == id) return d;
            return null;
        }

        public ToolDef ToolOfKind(ToolKind kind)
        {
            foreach (var t in tools) if (t.kind == kind) return t;
            return null;
        }

        public string ItemName(string defId)
        {
            var p = Part(defId);
            if (p != null) return p.name;
            var t = Tool(defId);
            if (t != null) return t.name;
            var d = Device(defId);
            if (d != null) return d.name;
            var f = Furniture(defId);
            return f != null ? f.name : defId;
        }
    }

    public static class PartTypeNames
    {
        public static string German(PartType t)
        {
            switch (t)
            {
                case PartType.Psu: return "Netzteil";
                case PartType.Cpu: return "Prozessor";
                case PartType.Ram: return "Arbeitsspeicher";
                case PartType.Cooler: return "CPU-Kühler";
                case PartType.Gpu: return "Grafikkarte";
                case PartType.Storage: return "Festplatte";
                default: return t.ToString();
            }
        }

        public static string German(OsState s)
        {
            switch (s)
            {
                case OsState.Ok: return "Betriebssystem OK";
                case OsState.Corrupted: return "Betriebssystem beschädigt";
                case OsState.Infected: return "Schadsoftware gefunden";
                case OsState.Missing: return "Kein Betriebssystem";
                default: return s.ToString();
            }
        }
    }
}
