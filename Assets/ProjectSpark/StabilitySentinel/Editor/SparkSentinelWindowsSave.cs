#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
using UnityEngine;

namespace ProjectSpark.Stability.Sentinel.Editor
{
    internal static class SparkSentinelWindowsSave
    {
        internal const string Company = "Project Spark Sentinel QA";
        const string ProductionCompany = "SARABIX Interactive";

        internal static void ValidateSaveNamespaces(string product, out bool persistentPathIsolated, out bool playerPrefsIsolated)
        {
            var data = new DirectoryInfo(Application.persistentDataPath);
            var expectedParent = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "AppData", "LocalLow", Company);
            Require(data.Name == product && string.Equals(data.Parent?.FullName, expectedParent, StringComparison.OrdinalIgnoreCase) &&
                (!data.Exists || (data.Attributes & FileAttributes.ReparsePoint) == 0) &&
                (!data.Parent.Exists || (data.Parent.Attributes & FileAttributes.ReparsePoint) == 0), "Unexpected persistent data directory");
            data.Create();
            string token = Guid.NewGuid().ToString("N");
            string path = Path.Combine(data.FullName, "sentinel-profile-canary.txt");
            File.WriteAllText(path, token);
            persistentPathIsolated = File.ReadAllText(path) == token;
            string key = "SparkSentinel.ProfileProbe." + token;
            PlayerPrefs.SetString(key, token);
            PlayerPrefs.Save();
            using var registry = Registry.CurrentUser.OpenSubKey(@"Software\Unity\UnityEditor\" + Company + "\\" + product);
            playerPrefsIsolated = registry != null && registry.GetValueNames()
                .Any(n => n.StartsWith(key + "_h", StringComparison.Ordinal) &&
                    MatchesRegistryString(registry.GetValue(n), token));
            Require(persistentPathIsolated && playerPrefsIsolated, "Native save namespace canary was not verified");
        }

        internal static bool MatchesRegistryString(object value, string expected) =>
            Equals(value, expected) || value is byte[] binary &&
            binary.SequenceEqual(Encoding.UTF8.GetBytes(expected + "\0"));

        internal static string HashOriginalProfile()
        {
            var entries = new List<string>();
            foreach (string registryPath in new[]
            {
                @"Software\Unity\UnityEditor\" + ProductionCompany,
                @"Software\" + ProductionCompany
            })
            {
                using var key = Registry.CurrentUser.OpenSubKey(registryPath);
                DigestRegistry(entries, registryPath, key);
            }
            var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "AppData", "LocalLow", ProductionCompany);
            if (Directory.Exists(directory)) DigestDirectory(entries, directory, directory);
            else entries.Add("LocalLow:absent");
            return HashBytes(Encoding.UTF8.GetBytes(string.Join("\n", entries)));
        }

        static void DigestDirectory(List<string> entries, string root, string directory)
        {
            Require((File.GetAttributes(directory) & FileAttributes.ReparsePoint) == 0, "Linked production save directory");
            foreach (var path in Directory.GetFiles(directory).OrderBy(p => p, StringComparer.Ordinal))
            {
                Require((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0, "Linked production save file");
                entries.Add(Path.GetRelativePath(root, path) + ":" + HashFile(path));
            }
            foreach (var child in Directory.GetDirectories(directory).OrderBy(p => p, StringComparer.Ordinal))
                DigestDirectory(entries, root, child);
        }

        static void DigestRegistry(List<string> entries, string path, RegistryKey key)
        {
            entries.Add(path + (key == null ? ":absent" : ":present"));
            if (key == null) return;
            foreach (var name in key.GetValueNames().OrderBy(n => n, StringComparer.Ordinal))
            {
                object value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                byte[] bytes = value is byte[] binary ? binary : Encoding.UTF8.GetBytes(value is string[] strings
                    ? string.Join("\0", strings) : Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");
                entries.Add(path + "|" + name + "|" + key.GetValueKind(name) + ":" + HashBytes(bytes));
            }
            foreach (var name in key.GetSubKeyNames().OrderBy(n => n, StringComparer.Ordinal))
            {
                using var child = key.OpenSubKey(name);
                DigestRegistry(entries, path + "\\" + name, child);
            }
        }

        internal static string HashFile(string path)
        {
            using var file = File.OpenRead(path);
            using var hash = SHA256.Create();
            return Convert.ToBase64String(hash.ComputeHash(file));
        }

        static string HashBytes(byte[] data)
        {
            using var hash = SHA256.Create();
            return Convert.ToBase64String(hash.ComputeHash(data));
        }

        internal static void Require(bool result, string message)
        {
            if (!result) throw new InvalidOperationException(message);
        }

    }
}
#endif
