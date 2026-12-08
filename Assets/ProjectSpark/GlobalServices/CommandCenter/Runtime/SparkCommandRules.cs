using System;
using System.Collections.Generic;
using ProjectSpark.GlobalServices.PlayerUniverse;

namespace ProjectSpark.GlobalServices.CommandCenter
{
    public static class SparkCommandRules
    {
        public const int PageSize = 15;
        public const string MasterId = "motherboard_master_120";
        public static string Rank(int count) => count < 0 || count > 130 ? "UNAVAILABLE" : count == 130 ? "VETERAN" : count >= 100 ? "SPECIALIST" : count >= 50 ? "ENGINEER" : count >= 10 ? "TECHNICIAN" : "CADET";
        public static string AwardState(bool ready, string id, HashSet<string> unlocked)
        {
            if (id == MasterId) return "CERTIFICATION EVIDENCE REQUIRED";
            if (!ready) return "UNAVAILABLE";
            return unlocked != null && unlocked.Contains(id) ? "LOCAL UNLOCKED" : "LOCKED";
        }
        public static bool Matches(string query, string id, string name, string description)
        {
            query = (query ?? "").Trim();
            return query.Length == 0 || Contains(id,query) || Contains(name,query) || Contains(description,query);
        }
        static bool Contains(string value,string query) => (value ?? "").IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0;
        public static int Pages(int count) => Math.Max(1, (Math.Max(0,count)+PageSize-1)/PageSize);
        public static int ClampPage(int page,int count) => Math.Max(0, Math.Min(page,Pages(count)-1));
        public static string AwardDescription(UniverseAchievement a) => a.Id == MasterId ? "Official Level 120 certification evidence is required." : a.Level > 0 ? "Complete native campaign level " + a.Level + "." : "Complete " + a.Count + " distinct native campaign levels.";
    }
}
