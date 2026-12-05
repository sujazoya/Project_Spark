using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
namespace ProjectSpark.FinalCharacter.Editor
{
    public static class SparkFinalReleaseGate
    {
        private const string ProductionScene = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
        internal static bool IsFinalCharacterInstalled() => File.Exists(ProductionScene) &&
            File.ReadLines(ProductionScene).Any(line => line.Trim() ==
                "m_EditorClassIdentifier: Assembly-CSharp::ProjectSpark.FinalCharacter.SparkFinalRig");

        internal static void RequireLegacyVisualBuilder()
        {
            if (IsFinalCharacterInstalled())
                throw new InvalidOperationException("The final Spark character is installed. Legacy visual generation is retired for this project.");
        }

        const string Report="Reports/Spark_Final_Character/R3_ReleaseApproval.txt";
        static readonly string[] Required={"rig and material appearance","both hands and fingers","segment deployment without popping","native wiring and removal","native object pickup rotate and placement","dual hand interactions","face and speech","cancellation and recovery","existing AI regression","Android-oriented Editor performance"};
        static string Fingerprint(){var files=Directory.GetFiles("Assets/ProjectSpark/FinalCharacter","*",SearchOption.AllDirectories).Where(p=>!p.Replace('\\','/').Contains("/Generated/")).OrderBy(p=>p,StringComparer.Ordinal);using(var sha=SHA256.Create()){var b=new StringBuilder();foreach(var p in files)b.Append(p.Replace('\\','/')).Append(':').Append(Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(p)))).Append('\n');var native="Assets/ProjectSpark/SparkV5/Pro/Integration/SparkNativeWireCinematic.cs";if(File.Exists(native))b.Append(Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(native))));return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(b.ToString())));}}
        internal static bool BatchAuthorized;
        public static void Require(){if(BatchAuthorized)return;if(!File.Exists(Report))throw new InvalidOperationException("Production migration locked. Complete R3 certification review in Unity first.");var lines=File.ReadAllLines(Report);if(lines.Length<3||lines[0]!=Fingerprint()||!File.Exists(lines[1])||AssetDatabase.GetAssetDependencyHash(lines[1]).ToString()!=lines[2])throw new InvalidOperationException("R3 approval is stale; package or reviewed pilot changed.");}
        [MenuItem("Project Spark/Final Character/12 Record production review (manual evidence)")]
        static void Approve(){if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first");var p=AssetDatabase.GetAssetPath(Selection.activeObject);if(string.IsNullOrEmpty(p)||!p.EndsWith(".prefab")||!p.Replace('\\','/').StartsWith("Assets/ProjectSpark/FinalCharacter/Generated/"))throw new InvalidOperationException("Select the reviewed pilot prefab asset");var go=AssetDatabase.LoadAssetAtPath<GameObject>(p);var rig=go?go.GetComponentInChildren<SparkFinalRig>(true):null;if(!rig||!SparkFinalValidation.Check(rig,true))throw new InvalidOperationException("Structural validation failed");foreach(var test in Required)if(!EditorUtility.DisplayDialog("Human acceptance review", "Have you actually verified and retained evidence for: "+test+"? This is a manual attestation, not an automated test.","Verified","Not yet"))return;
            Directory.CreateDirectory(Path.GetDirectoryName(Report));File.WriteAllLines(Report,new[]{Fingerprint(),p,AssetDatabase.GetAssetDependencyHash(p).ToString(),DateTime.UtcNow.ToString("O"),"Human attestation only; see retained gameplay and video evidence."}.Concat(Required));Debug.Log("[Spark Final] Manual production review recorded. No automated AAA certification is implied.");}
        [MenuItem("Project Spark/Final Character/13 Revoke production review")]
        static void Revoke(){if(File.Exists(Report))File.Delete(Report);Debug.Log("[Spark Final] Production gate locked.");}
    }
}
