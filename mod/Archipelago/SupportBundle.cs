using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using Newtonsoft.Json;
using TheLongingDecrypted.Patches;
using UnityEngine;

namespace TheLongingDecrypted.Archipelago
{
    /// <summary>Exports a password-redacted ZIP bundle for troubleshooting.</summary>
    internal static class SupportBundle
    {
        private const int MaxLogBytes = 512 * 1024;
        private static readonly Regex PasswordLineRegex = new Regex(
            @"(?im)^(\s*Password\s*=\s*).*$",
            RegexOptions.Compiled
        );

        public static string Export()
        {
            string dir = Path.Combine(Application.persistentDataPath, "Archipelago", "support_bundles");
            Directory.CreateDirectory(dir);
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
            string zipPath = Path.Combine(dir, $"thelonging-support-{stamp}Z.zip");

            var entries = new List<ZipEntry>();
            entries.Add(new ZipEntry("diagnostics.json", Encoding.UTF8.GetBytes(BuildDiagnosticsJson())));

            string logPath = Path.Combine(Paths.BepInExRootPath, "LogOutput.log");
            if (File.Exists(logPath))
            {
                entries.Add(new ZipEntry("LogOutput.log", ReadTailUtf8(logPath, MaxLogBytes)));
            }

            string cfgPath = Path.Combine(Paths.ConfigPath, $"{Plugin.PluginGuid}.cfg");
            if (File.Exists(cfgPath))
            {
                string raw = ReadAllTextShared(cfgPath);
                string redacted = PasswordLineRegex.Replace(raw, "$1<redacted>");
                entries.Add(new ZipEntry($"{Plugin.PluginGuid}.cfg", Encoding.UTF8.GetBytes(redacted)));
            }

            WriteStoreZip(zipPath, entries);
            Plugin.Log.LogInfo($"Exported support bundle to {zipPath}");
            return zipPath;
        }

        private static string BuildDiagnosticsJson()
        {
            var session = Plugin.Session;
            var delivery = Plugin.Delivery;
            var payload = new Dictionary<string, object>
            {
                ["exported_utc"] = DateTime.UtcNow.ToString("o"),
                ["mod_version"] = Plugin.PluginVersion,
                ["unity_version"] = Application.unityVersion,
                ["os"] = SystemInfo.operatingSystem,
                ["isolated_save_dir"] = SaveIsolationPatches.IsolatedDirectory ?? string.Empty,
                ["update_latest"] = UpdateChecker.LatestVersion ?? string.Empty,
                ["config"] = new Dictionary<string, object>
                {
                    ["isolate_saves"] = Plugin.IsolateSavesConfig.Value,
                    ["host"] = Plugin.DefaultHostConfig.Value,
                    ["port"] = Plugin.DefaultPortConfig.Value,
                    ["slot"] = Plugin.DefaultSlotConfig.Value,
                    ["has_password"] = !string.IsNullOrEmpty(Plugin.DefaultPasswordConfig.Value),
                    ["offline_time_rate"] = Plugin.FallbackTimeRateConfig.Value,
                    ["notices"] = Plugin.NoticesConfig.Value.ToString(),
                    ["check_for_updates"] = Plugin.CheckForUpdatesConfig.Value,
                },
                ["session"] = session == null ? null : new Dictionary<string, object>
                {
                    ["state"] = session.State.ToString(),
                    ["is_connected"] = session.IsConnected,
                    ["has_slot"] = session.HasSlot,
                    ["problem"] = session.Problem ?? string.Empty,
                    ["host"] = session.ConnectedHost ?? string.Empty,
                    ["slot"] = session.ConnectedSlot ?? string.Empty,
                    ["seed"] = session.SeedName ?? string.Empty,
                    ["goal"] = session.ActiveConfig?.Goal ?? string.Empty,
                    ["world_version"] = session.ActiveConfig?.WorldVersion ?? string.Empty,
                    ["checked_count"] = session.CheckedCount,
                    ["total_locations"] = session.TotalLocations,
                    ["unsent_count"] = session.UnsentCount,
                    ["goal_sent"] = session.GoalSent,
                    ["run_summary"] = session.FormatRunSummary(),
                },
                ["delivery"] = delivery == null ? null : new Dictionary<string, object>
                {
                    ["received_crystals"] = delivery.ReceivedCrystals,
                    ["received_books"] = delivery.ReceivedBooks,
                    ["bonus_time_rate"] = delivery.BonusTimeRate,
                    ["latest_notes"] = delivery.LatestNotes(10).ToArray(),
                },
                ["recent_journal"] = session == null
                    ? Array.Empty<string>()
                    : session.Journal.Entries.Skip(Math.Max(0, session.Journal.Entries.Count - 40))
                        .Select(e => e.Text).ToArray(),
            };
            return JsonConvert.SerializeObject(payload, Formatting.Indented);
        }

        private static string ReadAllTextShared(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(fs, Encoding.UTF8, true))
            {
                return reader.ReadToEnd();
            }
        }

        private static byte[] ReadTailUtf8(string path, int maxBytes)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                long len = fs.Length;
                long offset = Math.Max(0, len - maxBytes);
                fs.Seek(offset, SeekOrigin.Begin);
                int toRead = (int)(len - offset);
                byte[] buf = new byte[toRead];
                int read = 0;
                while (read < toRead)
                {
                    int n = fs.Read(buf, read, toRead - read);
                    if (n <= 0) break;
                    read += n;
                }
                if (read != buf.Length)
                {
                    Array.Resize(ref buf, read);
                }
                return buf;
            }
        }

        private struct ZipEntry
        {
            public readonly string Name;
            public readonly byte[] Data;

            public ZipEntry(string name, byte[] data)
            {
                Name = name;
                Data = data ?? Array.Empty<byte>();
            }
        }

        /// <summary>Minimal uncompressed ZIP writer with zero external assembly dependencies.</summary>
        private static void WriteStoreZip(string path, List<ZipEntry> entries)
        {
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var bw = new BinaryWriter(fs))
            {
                var offsets = new uint[entries.Count];
                var crcs = new uint[entries.Count];
                var names = new byte[entries.Count][];

                for (int i = 0; i < entries.Count; i++)
                {
                    offsets[i] = (uint)fs.Position;
                    names[i] = Encoding.UTF8.GetBytes(entries[i].Name);
                    crcs[i] = ComputeCrc32(entries[i].Data);

                    bw.Write(0x04034b50u); // local file header
                    bw.Write((ushort)20);  // version needed
                    bw.Write((ushort)0x0800); // UTF-8 flag
                    bw.Write((ushort)0);   // store
                    bw.Write((ushort)0);   // mod time
                    bw.Write((ushort)0);   // mod date
                    bw.Write(crcs[i]);
                    bw.Write((uint)entries[i].Data.Length);
                    bw.Write((uint)entries[i].Data.Length);
                    bw.Write((ushort)names[i].Length);
                    bw.Write((ushort)0);   // extra length
                    bw.Write(names[i]);
                    bw.Write(entries[i].Data);
                }

                uint cdStart = (uint)fs.Position;
                for (int i = 0; i < entries.Count; i++)
                {
                    bw.Write(0x02014b50u); // central directory header
                    bw.Write((ushort)20);  // version made by
                    bw.Write((ushort)20);  // version needed
                    bw.Write((ushort)0x0800); // UTF-8 flag
                    bw.Write((ushort)0);   // store
                    bw.Write((ushort)0);   // mod time
                    bw.Write((ushort)0);   // mod date
                    bw.Write(crcs[i]);
                    bw.Write((uint)entries[i].Data.Length);
                    bw.Write((uint)entries[i].Data.Length);
                    bw.Write((ushort)names[i].Length);
                    bw.Write((ushort)0);   // extra
                    bw.Write((ushort)0);   // comment
                    bw.Write((ushort)0);   // disk start
                    bw.Write((ushort)0);   // internal attrs
                    bw.Write(0u);          // external attrs
                    bw.Write(offsets[i]);
                    bw.Write(names[i]);
                }

                uint cdSize = (uint)fs.Position - cdStart;
                bw.Write(0x06054b50u); // end of central directory
                bw.Write((ushort)0);
                bw.Write((ushort)0);
                bw.Write((ushort)entries.Count);
                bw.Write((ushort)entries.Count);
                bw.Write(cdSize);
                bw.Write(cdStart);
                bw.Write((ushort)0);
            }
        }

        private static uint ComputeCrc32(byte[] data)
        {
            uint crc = 0xFFFFFFFFu;
            for (int i = 0; i < data.Length; i++)
            {
                crc ^= data[i];
                for (int j = 0; j < 8; j++)
                {
                    crc = (crc & 1u) != 0 ? (crc >> 1) ^ 0xEDB88320u : (crc >> 1);
                }
            }
            return ~crc;
        }
    }
}
