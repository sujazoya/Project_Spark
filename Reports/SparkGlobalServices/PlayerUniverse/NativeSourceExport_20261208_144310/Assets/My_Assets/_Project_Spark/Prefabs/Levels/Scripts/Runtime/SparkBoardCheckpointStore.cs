using UnityEngine;
#if UNITY_EDITOR
using System;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
#endif

namespace ProjectSpark.Gameplay
{
    internal static class SparkBoardCheckpointStore
    {
        internal static bool Exists(string key)
        {
#if UNITY_EDITOR
            string scope = Scope(key);
            if (SessionState.GetBool(scope, false))
                return SessionState.GetBool(scope + ".present", false);
#endif
            return PlayerPrefs.HasKey(key);
        }

        internal static string Read(string key)
        {
#if UNITY_EDITOR
            string scope = Scope(key);
            if (SessionState.GetBool(scope, false))
                return SessionState.GetString(scope + ".data", "");
#endif
            return PlayerPrefs.GetString(key, "");
        }

        internal static void Write(string key, string checkpoint)
        {
#if UNITY_EDITOR
            string scope = Scope(key);
            if (SessionState.GetBool(scope, false))
            {
                SessionState.SetString(scope + ".data", checkpoint);
                SessionState.SetBool(scope + ".present", true);
                return;
            }
#endif
            PlayerPrefs.SetString(key, checkpoint);
            PlayerPrefs.Save();
        }

#if UNITY_EDITOR
        private static string Scope(string key) => "ProjectSpark.BoardCheckpointFixture." + key;

        private static string PlayerDigest(string key)
        {
            if (!PlayerPrefs.HasKey(key)) return "absent";
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(PlayerPrefs.GetString(key, ""))));
        }

        internal static void BeginFixture(string key)
        {
            string scope = Scope(key);
            if (SessionState.GetBool(scope, false))
                throw new InvalidOperationException("A checkpoint fixture already owns " + key);
            SessionState.SetString(scope + ".playerDigest", PlayerDigest(key));
            SessionState.SetBool(scope + ".present", false);
            SessionState.EraseString(scope + ".data");
            SessionState.SetBool(scope, true);
        }

        internal static bool EndFixture(string key)
        {
            string scope = Scope(key);
            if (!SessionState.GetBool(scope, false)) return false;
            bool unchanged = SessionState.GetString(scope + ".playerDigest", "") == PlayerDigest(key);
            SessionState.EraseString(scope + ".playerDigest");
            SessionState.EraseString(scope + ".data");
            SessionState.EraseBool(scope + ".present");
            SessionState.EraseBool(scope);
            return unchanged;
        }
#endif
    }
}
