using System;
using System.IO;
using System.Globalization;

namespace NexusIT.Core
{
    /// <summary>Disk-only archive of prior companies, independent of Unity serialization.
    /// A snapshot is complete only after the final rename. Ordinary saves do not touch it.</summary>
    public static class CompanySaveArchive
    {
        static string Folder(string savesDir) => Path.Combine(savesDir, "previous-companies");

        public static string Latest(string savesDir)
        {
            string dir = Folder(savesDir);
            if (!Directory.Exists(dir)) return null;
            var files = Directory.GetFiles(dir, "company-*.json");
            Array.Sort(files, StringComparer.Ordinal);
            return files.Length > 0 ? files[files.Length - 1] : null;
        }

        public static void PreserveAutosave(string savesDir)
        {
            string source = Path.Combine(savesDir, "autosave.json");
            if (!File.Exists(source)) return;
            string dir = Folder(savesDir);
            Directory.CreateDirectory(dir);
            string stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmssfffffff", CultureInfo.InvariantCulture);
            string target = Path.Combine(dir, $"company-{stamp}-{Guid.NewGuid():N}.json");
            string tmp = target + ".tmp";
            File.Copy(source, tmp);
            File.Move(tmp, target);
        }
    }
}
