using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// Writes a website project as real files (persistentDataPath/websites/…), so it can be opened in any browser.
    /// The in-game preview renders the same file contents with the studio's own small engine.
    /// </summary>
    public static class WebExport
    {
        public static string Folder(WebJob job)
        {
            var sb = new StringBuilder();
            foreach (char ch in (job.customer ?? "website").ToLowerInvariant())
            {
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9')) sb.Append(ch);
                else if (ch == 'ä') sb.Append("ae");
                else if (ch == 'ö') sb.Append("oe");
                else if (ch == 'ü') sb.Append("ue");
                else if (ch == 'ß') sb.Append("ss");
                else if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
            }
            return Path.Combine(Application.persistentDataPath, "websites", $"{sb.ToString().Trim('-')}-{job.id}");
        }

        /// <summary>Writes the given files and removes files of the project that no longer exist. Returns the folder or null.</summary>
        public static string Write(WebJob job, IEnumerable<WebFile> files, out string error)
        {
            error = null;
            try
            {
                string dir = Folder(job);
                Directory.CreateDirectory(dir);
                var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var f in files)
                {
                    if (!WebFiles.ValidName(f.name)) continue; // never anything outside the project folder
                    keep.Add(f.name);
                    File.WriteAllText(Path.Combine(dir, f.name), f.content ?? "", new UTF8Encoding(false));
                }
                foreach (var path in Directory.GetFiles(dir))
                {
                    string name = Path.GetFileName(path);
                    if (WebFiles.ValidName(name) && !keep.Contains(name)) File.Delete(path);
                }
                return dir;
            }
            catch (Exception e)
            {
                error = e.Message;
                return null;
            }
        }

        // Preserve an independent copy without deleting or overwriting another version of the website.
        static string RecoveryPrefix(WebJob job, int seed) => Folder(job) + "-firma-" + seed + "-entwurf-";

        public static string WriteRecovery(WebJob job, int seed, IEnumerable<WebFile> files, out string error)
        {
            error = null;
            try
            {
                string dir = RecoveryPrefix(job, seed) + DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff") + "-" +
                    Guid.NewGuid().ToString("N").Substring(0, 8);
                Directory.CreateDirectory(dir);
                foreach (var f in files)
                {
                    if (!WebFiles.ValidName(f.name)) continue;
                    File.WriteAllText(Path.Combine(dir, f.name), f.content ?? "", new UTF8Encoding(false));
                }
                File.WriteAllText(Path.Combine(dir, ".complete"), "");
                return dir;
            }
            catch (Exception e) { error = e.Message; return null; }
        }

        // Failed jobs can reopen the most recent complete local draft, even after a game restart.
        public static List<WebFile> ReadLatestRecovery(WebJob job, int seed, out string directory)
        {
            directory = null;
            try
            {
                string prefix = RecoveryPrefix(job, seed);
                string parent = Path.GetDirectoryName(prefix);
                if (!Directory.Exists(parent)) return null;
                var folders = Directory.GetDirectories(parent, Path.GetFileName(prefix) + "*");
                Array.Sort(folders, StringComparer.Ordinal);
                for (int i = folders.Length - 1; i >= 0; i--)
                {
                    if (!File.Exists(Path.Combine(folders[i], ".complete"))) continue;
                    var files = new List<WebFile>();
                    foreach (var path in Directory.GetFiles(folders[i]))
                    {
                        string name = Path.GetFileName(path);
                        if (!WebFiles.ValidName(name)) continue;
                        string content = File.ReadAllText(path);
                        if (content.Length > WebFiles.MaxChars) { files.Clear(); break; }
                        files.Add(new WebFile { name = name, content = content });
                    }
                    if (files.Count > WebFiles.MaxFiles || WebFiles.Find(files, "index.html") == null) continue;
                    directory = folders[i];
                    return files;
                }
            }
            catch (Exception) { } // saved game files remain available if a local folder is unreadable
            return null;
        }

        public static string FileUrl(string dir, string page) => new Uri(Path.Combine(dir, page)).AbsoluteUri;
    }
}
