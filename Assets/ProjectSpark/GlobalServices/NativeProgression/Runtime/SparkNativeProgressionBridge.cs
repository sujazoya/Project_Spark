using System;
using System.Collections.Generic;
using ProjectSpark.Gameplay;
using TMPro;
using UnityEngine;

namespace ProjectSpark.GlobalServices.NativeProgression
{
    // Explicit scene opt-in; device-local projection only. No account association or writes.
    [DisallowMultipleComponent]
    public sealed class SparkNativeProgressionBridge : MonoBehaviour
    {
        [SerializeField] LevelGamePlayManager manager;
        [SerializeField] SparkLevelProgression progression;
        [SerializeField] SparkNativeCampaignMap mapping;
        [SerializeField] TMP_Text optionalStatus;
        SparkLevelProgression subscribed;
        bool started;
        int[] completed = Array.Empty<int>();
        string[] achievements = Array.Empty<string>();
        public bool Ready { get; private set; }
        public string Status { get; private set; } = "Not initialized";
        public int CompletedCount => completed.Length;
        public int AchievementCount => achievements.Length;
        public int[] CopyCompleted() => (int[])completed.Clone();
        public string[] CopyAchievementIds() => (string[])achievements.Clone();
        public event Action Changed;
        void OnEnable() { if (started) { Subscribe(); RefreshLocalView(); } }
        void Start() { started=true; Subscribe(); RefreshLocalView(); }
        void OnDisable() { Unsubscribe(); Ready=false; completed=Array.Empty<int>(); achievements=Array.Empty<string>(); Status="Disabled"; Publish(); }
        void OnDestroy() { Unsubscribe(); }
        void Subscribe()
        {
            Unsubscribe();
            if (progression) { subscribed=progression; subscribed.ProgressChanged += RefreshLocalView; subscribed.ProgressReset += RefreshLocalView; }
        }
        void Unsubscribe()
        {
            if (!ReferenceEquals(subscribed,null)) { subscribed.ProgressChanged -= RefreshLocalView; subscribed.ProgressReset -= RefreshLocalView; }
            subscribed=null;
        }
        public void RefreshLocalView()
        {
            if (!isActiveAndEnabled || !started) return;
            Ready=false; completed=Array.Empty<int>(); achievements=Array.Empty<string>();
            try
            {
                if (!manager || !progression || !mapping || progression.LevelManager != manager || manager.LevelProgression != progression) throw new InvalidOperationException("Assign matching native manager and progression");
                if (progression.LevelCount != manager.LevelCount) throw new InvalidOperationException("Native progress not initialized or slot count changed");
                var actual = NativeProjectionRules.Capture(manager,out string campaign);
                if (string.IsNullOrEmpty(mapping.approvedFingerprint) || mapping.approvedFingerprint != NativeProjectionRules.Fingerprint(mapping.campaignId,mapping.entries)) throw new InvalidOperationException("Mapping not approved or changed");
                if (!NativeProjectionRules.Validate(mapping.campaignId,mapping.entries,campaign,actual,out string reason)) throw new InvalidOperationException(reason);
                var result=new List<int>();
                foreach (var row in mapping.entries) if (progression.IsCompleted(row.nativeIndex)) result.Add(row.catalogLevel);
                result.Sort(); completed=result.ToArray(); achievements=NativeProjectionRules.LocalAchievements(completed);
                Ready=true; Status="DEVICE-LOCAL PROGRESSION / NOT ACCOUNT-VERIFIED";
            }
            catch (Exception ex) { Status="BLOCKED: "+ex.Message; }
            Publish();
        }
        void Publish()
        {
            if (optionalStatus) optionalStatus.text=Status+"\nLevels: "+CompletedCount+" / 130\nLocal achievements: "+AchievementCount+" / 138\nMaster certification: pending evidence";
            if (Changed != null) foreach (Action listener in Changed.GetInvocationList()) try { listener(); } catch (Exception ex) { Debug.LogException(ex,this); }
        }
    }
}
