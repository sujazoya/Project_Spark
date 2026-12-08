using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;
using UnityEngine;

namespace ProjectSpark.GlobalServices.PlatformPreparation
{
    internal static class SparkAndroidPreparationRules
    {
        internal const int PolicyTarget = 36;
        internal static bool ValidPackage(string value) => !string.IsNullOrEmpty(value) && value.Length <= 150 && Regex.IsMatch(value, @"\A[a-zA-Z][a-zA-Z0-9_]*(\.[a-zA-Z][a-zA-Z0-9_]*)+\z");
        internal static bool IsTemplate(string value) => !string.IsNullOrEmpty(value) && (value.IndexOf("com.unity.template", StringComparison.OrdinalIgnoreCase) >= 0 || value.IndexOf("com.UnityTechnologies", StringComparison.OrdinalIgnoreCase) == 0);
        internal static bool ValidTarget(int target, int min) => target >= PolicyTarget && target >= min;
        internal static bool SameIdentity(string a, int at, string b, int bt) => string.Equals(a,b,StringComparison.Ordinal) && at == bt;
        [Serializable] private sealed class GoogleConfig { public Client[] client; }
        [Serializable] private sealed class Client { public ClientInfo client_info; }
        [Serializable] private sealed class ClientInfo { public AndroidInfo android_client_info; }
        [Serializable] private sealed class AndroidInfo { public string package_name; }
        internal static string FirebaseMatch(string json, string package)
        {
            try {
                var data = JsonUtility.FromJson<GoogleConfig>(json);
                if (data == null || data.client == null || data.client.Length == 0) return "INVALID_OR_NO_CLIENTS";
                foreach(var c in data.client) if(c?.client_info?.android_client_info?.package_name == package) return "MATCH";
                return "MISMATCH";
            } catch (Exception) { return "INVALID_JSON"; }
        }
        internal static XmlDocument ReadManifest(TextReader reader)
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 4000000 };
            using(var xml = XmlReader.Create(reader, settings)) { var doc = new XmlDocument { XmlResolver = null }; doc.Load(xml); return doc; }
        }
    }
}
