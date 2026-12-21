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

        public static string FileUrl(string dir, string page) => new Uri(Path.Combine(dir, page)).AbsoluteUri;
    }
}
