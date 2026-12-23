using System;
using System.IO;
using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// Save slots as JSON files in Application.persistentDataPath/saves. Slot 0 is the autosave.
    /// Files are written to a temp file first and then swapped in, so a crash never leaves a half-written save.
    /// In multiplayer only the host writes saves (critical data is never client-owned).
    /// </summary>
    public static class SaveSystem
    {
        public const int AutosaveSlot = 0;
        public const int SlotCount = 4; // 0 = autosave, 1..3 manual
        public const int PreviousCompanySlot = SlotCount; // read-only recovery entry
        public static bool HasAutosaveFile => File.Exists(PathFor(AutosaveSlot));

        [Serializable]
        class SaveFile
        {
            public string game = "NEXUS IT";
            public int format = 1;
            public string savedAtUtc;
            public GameState state;
        }

        public struct SlotInfo
        {
            public int slot;
            public bool exists;
            public string company;
            public int day;
            public long moneyCents;
            public int level;
            public DateTime savedAt;
        }

        static string Dir => Path.Combine(Application.persistentDataPath, "saves");
        static string PathFor(int slot) => slot == PreviousCompanySlot
            ? CompanySaveArchive.Latest(Dir)
            : Path.Combine(Dir, slot == AutosaveSlot ? "autosave.json" : $"slot{slot}.json");

        /// <summary>Archive the original bytes before replacing the autosave. Ordinary
        /// autosaves never touch these snapshots. Older snapshots remain in the archive folder.</summary>
        public static bool SaveNewCompany(GameState state, out string error)
        {
            try
            {
                CompanySaveArchive.PreserveAutosave(Dir);
            }
            catch (Exception e)
            {
                error = "Vorheriger Autosave konnte nicht gesichert werden: " + e.Message;
                return false;
            }
            return Save(AutosaveSlot, state, out error);
        }

        public static bool Save(int slot, GameState state, out string error)
        {
            error = null;
            if (slot < 0 || slot >= SlotCount) { error = "Dieser Spielstand ist schreibgeschützt."; return false; }
            try
            {
                Directory.CreateDirectory(Dir);
                var file = new SaveFile { savedAtUtc = DateTime.UtcNow.ToString("o"), state = state };
                string json = JsonUtility.ToJson(file, true);
                string target = PathFor(slot);
                string tmp = target + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(target)) File.Replace(tmp, target, null);
                else File.Move(tmp, target);
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                Debug.LogWarning($"[NEXUS IT] Speichern in Slot {slot} fehlgeschlagen: {e.Message}");
                return false;
            }
        }

        public static GameState Load(int slot, out string error)
        {
            error = null;
            try
            {
                string path = PathFor(slot);
                if (!File.Exists(path)) { error = "Kein Spielstand in diesem Slot."; return null; }
                var file = JsonUtility.FromJson<SaveFile>(File.ReadAllText(path));
                if (file?.state == null || file.game != "NEXUS IT") { error = "Spielstand ist beschädigt."; return null; }
                return file.state;
            }
            catch (Exception e)
            {
                error = "Spielstand konnte nicht gelesen werden: " + e.Message;
                return null;
            }
        }

        public static SlotInfo Info(int slot)
        {
            var info = new SlotInfo { slot = slot };
            try
            {
                string path = PathFor(slot);
                if (!File.Exists(path)) return info;
                var file = JsonUtility.FromJson<SaveFile>(File.ReadAllText(path));
                if (file?.state == null || file.game != "NEXUS IT") return info;
                info.exists = true;
                info.company = file.state.company.name;
                info.day = file.state.Day;
                info.moneyCents = file.state.company.moneyCents;
                info.level = file.state.company.level;
                DateTime.TryParse(file.savedAtUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out info.savedAt);
            }
            catch (Exception) { info.exists = false; }
            return info;
        }

        public static bool AnyExists()
        {
            for (int i = 0; i < SlotCount; i++) if (Info(i).exists) return true;
            return Info(PreviousCompanySlot).exists;
        }

        public static int MostRecentSlot()
        {
            int best = -1;
            DateTime bestTime = DateTime.MinValue;
            for (int i = 0; i < SlotCount; i++)
            {
                var info = Info(i);
                if (info.exists && info.savedAt >= bestTime) { best = i; bestTime = info.savedAt; }
            }
            return best < 0 && Info(PreviousCompanySlot).exists ? PreviousCompanySlot : best;
        }
    }
}
