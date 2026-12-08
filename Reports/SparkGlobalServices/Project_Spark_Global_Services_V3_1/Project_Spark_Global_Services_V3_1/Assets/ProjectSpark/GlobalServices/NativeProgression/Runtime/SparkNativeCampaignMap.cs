using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices.PlayerUniverse;
using UnityEngine;

namespace ProjectSpark.GlobalServices.NativeProgression
{
    [Serializable] public sealed class NativeLevelBinding
    {
        public int catalogLevel;
        public int nativeIndex;
        public string stableId;
        public string displayName;
    }
    public sealed class SparkNativeCampaignMap : ScriptableObject
    {
        public string campaignId;
        public NativeLevelBinding[] entries = Array.Empty<NativeLevelBinding>();
        [HideInInspector] public string approvedFingerprint;
    }
    public static class NativeProjectionRules
    {
        public static string Fingerprint(string campaign, NativeLevelBinding[] rows)
        {
            var b = new StringBuilder();
            Append(b, campaign);
            if (rows != null) foreach (var r in rows)
            {
                if (r == null) { Append(b, null); continue; }
                Append(b, r.catalogLevel.ToString(CultureInfo.InvariantCulture));
                Append(b, r.nativeIndex.ToString(CultureInfo.InvariantCulture));
                Append(b, r.stableId);
            }
            return UniverseRules.Hash(b.ToString());
        }
        static void Append(StringBuilder b, string s)
        {
            if (s == null) { b.Append("-1:"); return; }
            b.Append(s.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(s);
        }
        public static bool Validate(string campaign, NativeLevelBinding[] proposed, string actualCampaign, NativeLevelBinding[] actual, out string reason)
        {
            reason = "Invalid or incomplete campaign mapping";
            if (string.IsNullOrWhiteSpace(campaign) || campaign != actualCampaign || proposed == null || actual == null || proposed.Length != UniverseRules.MaxLevel || actual.Length != UniverseRules.MaxLevel) return false;
            var ids = new Dictionary<string,int>(StringComparer.Ordinal);
            var slots = new HashSet<int>();
            foreach (var r in actual)
                if (r == null || string.IsNullOrWhiteSpace(r.stableId) || r.nativeIndex < 0 || ids.ContainsKey(r.stableId) || !slots.Add(r.nativeIndex)) { reason = "Duplicate/invalid native ID or slot"; return false; }
                else ids.Add(r.stableId,r.nativeIndex);
            var numbers = new HashSet<int>(); var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var r in proposed)
                if (r == null || r.catalogLevel < 1 || r.catalogLevel > UniverseRules.MaxLevel || !numbers.Add(r.catalogLevel) || string.IsNullOrWhiteSpace(r.stableId) || !used.Add(r.stableId) || !ids.TryGetValue(r.stableId,out int index) || index != r.nativeIndex)
                { reason = "Duplicate, invalid or changed level binding"; return false; }
            reason = "Mapping matches current native IDs and slots"; return true;
        }
        public static string[] LocalAchievements(IEnumerable<int> completed)
        {
            var set = new HashSet<int>();
            if (completed != null) foreach (int n in completed) if (n >= 1 && n <= UniverseRules.MaxLevel) set.Add(n);
            var result = new List<string>();
            foreach (var a in UniverseRules.Catalog())
            {
                // A completed slot alone does not establish the official master certification.
                if (a.Id == "motherboard_master_120") continue;
                if (a.Level == 0 ? set.Count >= a.Count : set.Contains(a.Level)) result.Add(a.Id);
            }
            return result.ToArray();
        }
        public static NativeLevelBinding[] Capture(LevelGamePlayManager manager, out string campaign)
        {
            if (!manager || !manager.Campaign) throw new InvalidOperationException("Explicit campaign asset required");
            campaign = manager.Campaign.CampaignId;
            var rows = new List<NativeLevelBinding>();
            foreach (int index in manager.GetCampaignLevelIndices())
            {
                var level = manager.GetLevel(index);
                if (!level || !manager.IsCampaignLevel(index)) throw new InvalidOperationException("Noncanonical campaign entry");
                rows.Add(new NativeLevelBinding { catalogLevel = rows.Count+1, nativeIndex=index, stableId=level.LevelId, displayName=level.DisplayName });
            }
            return rows.ToArray();
        }
    }
}
