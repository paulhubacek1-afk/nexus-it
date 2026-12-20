using System.IO;
using System.IO.Compression;
using System.Text;
using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>GameState snapshots for NEXUS CONNECT: the same JSON as the save files, gzip-compressed.</summary>
    public static class NetSerializer
    {
        public static byte[] Write(GameState state)
        {
            var json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(state));
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms, System.IO.Compression.CompressionLevel.Fastest, true)) gz.Write(json, 0, json.Length);
                return ms.ToArray();
            }
        }

        public static GameState Read(byte[] data)
        {
            using (var ms = new MemoryStream(data))
            using (var gz = new GZipStream(ms, CompressionMode.Decompress))
            using (var limited = new MemoryStream())
            {
                var buf = new byte[64 * 1024];
                int n;
                while ((n = gz.Read(buf, 0, buf.Length)) > 0)
                {
                    limited.Write(buf, 0, n);
                    if (limited.Length > 256L * 1024 * 1024) throw new InvalidDataException("Spielstand vom Host ist zu groß.");
                }
                return JsonUtility.FromJson<GameState>(Encoding.UTF8.GetString(limited.ToArray()));
            }
        }
    }
}
