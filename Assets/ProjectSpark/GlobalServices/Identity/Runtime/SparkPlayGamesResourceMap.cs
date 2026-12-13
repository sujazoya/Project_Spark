using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ProjectSpark.GlobalServices.Identity
{
    internal sealed class SparkPlayGamesResourceMap
    {
        internal const string AppId = "477003972291";
        const string ProductionPackage = "com.sarabix.spark";
        static readonly int[] Milestones = { 1, 5, 10, 25, 50, 75, 100, 130 };
        static readonly string[] BoardKeys =
        {
            "campaign_verified", "circuit_accuracy", "verified_time", "measurement_precision",
            "motherboard", "independent_engineer", "weekly_challenge"
        };
        static readonly Regex GoogleId = new Regex(@"\ACgk[A-Za-z0-9_-]{9,90}\z");
        static SparkPlayGamesResourceMap cached;
        static bool attemptedLoad;
        readonly Dictionary<string, string> achievements, leaderboards;
        readonly HashSet<string> achievementTargets;

        SparkPlayGamesResourceMap(Dictionary<string, string> achievements, Dictionary<string, string> leaderboards)
        {
            this.achievements = achievements;
            this.leaderboards = leaderboards;
            achievementTargets = new HashSet<string>(achievements.Values, StringComparer.Ordinal);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { cached = null; attemptedLoad = false; }

        internal static SparkPlayGamesResourceMap Load()
        {
            if (attemptedLoad) return cached;
            attemptedLoad = true;
            var asset = Resources.Load<TextAsset>("SparkPlayGamesResources");
            if (asset) TryRead(asset.text, out cached);
            return cached;
        }

        internal int AchievementCount => achievements.Count;
        internal int LeaderboardCount => leaderboards.Count;
        internal bool IsAchievementTarget(string target) => achievementTargets.Contains(target);
        internal bool TryGetAchievement(string key, out string target) => achievements.TryGetValue(key, out target);
        internal bool TryGetLeaderboard(string key, out string target) => leaderboards.TryGetValue(key, out target);

        internal static bool TryRead(string json, out SparkPlayGamesResourceMap map)
        {
            map = null;
            if (string.IsNullOrEmpty(json) || json.Length > 32768) return false;
            try
            {
                var document = JObject.Parse(json, new JsonLoadSettings
                {
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                });
                if (document.Count != 4 || (string)document["appId"] != AppId ||
                    (string)document["productionPackage"] != ProductionPackage ||
                    !(document["achievements"] is JObject awardRows) || !(document["leaderboards"] is JObject boardRows))
                    return false;

                var expected = new HashSet<string>(StringComparer.Ordinal);
                for (int level = 1; level <= 130; level++)
                    expected.Add("level_" + level.ToString("D3", CultureInfo.InvariantCulture));
                foreach (int count in Milestones)
                    expected.Add("milestone_" + count.ToString("D3", CultureInfo.InvariantCulture));
                var usedIds = new HashSet<string>(StringComparer.Ordinal);
                var awards = ReadRows(awardRows, expected, usedIds);
                var boards = ReadRows(boardRows, new HashSet<string>(BoardKeys, StringComparer.Ordinal), usedIds);
                if (awards == null || awards.Count != expected.Count || boards == null || boards.Count != BoardKeys.Length)
                    return false;
                map = new SparkPlayGamesResourceMap(awards, boards);
                return true;
            }
            catch (Newtonsoft.Json.JsonException) { return false; }
            catch (ArgumentException) { return false; }
        }

        static Dictionary<string, string> ReadRows(JObject rows, HashSet<string> keys, HashSet<string> ids)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var row in rows.Properties())
            {
                if (row.Value.Type != JTokenType.String || !keys.Contains(row.Name)) return null;
                var id = (string)row.Value;
                if (!GoogleId.IsMatch(id) || !ids.Add(id)) return null;
                result.Add(row.Name, id);
            }
            return result;
        }
    }
}
