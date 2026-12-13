#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V13_TELEMETRY_TEST
using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Analytics;
using Firebase.Crashlytics;
using UnityEngine;
using ProjectSpark.AbsoluteV13;

namespace ProjectSpark.GlobalServices.Advertising
{
    // Developer-only validation from Privacy Settings. SDK collection starts disabled in the Android manifest.
    sealed class SparkStagingTelemetry : MonoBehaviour
    {
        const string Project = "project-spark-v13-staging";
        const string ShutdownPending = "SparkV13.Staging.AnalyticsShutdownPending";
        bool analytics, crashChoice;
        float nextCheck;
        public string Status { get; private set; } = "Staging telemetry choices are off.";
        bool Gate
        {
            get
            {
                var feed = SparkV13RemoteClient.Active;
                var privacy = SparkPrivacyConsent.Active;
                return Debug.isDebugBuild && Application.identifier == SparkV13RemoteClient.StagingPackage &&
                    feed && feed.StagingAllowed && !feed.RestrictTelemetry && !feed.Maintenance &&
                    privacy && privacy.Adult && !privacy.Busy && SparkPrivacyConsent.SafeToShow();
            }
        }

        bool CanUseFirebase()
        {
            if (!Gate) { Status = "A current staging policy and the adult Privacy Settings choice are required."; return false; }
            try
            {
                if (FirebaseApp.DefaultInstance.Options.ProjectId == Project) return true;
            }
            catch (Exception) { }
            Status = "The staging Firebase project is unavailable.";
            return false;
        }

        static Dictionary<ConsentType, ConsentStatus> Consent(bool allowAnalytics) => new Dictionary<ConsentType, ConsentStatus>
        {
            { ConsentType.AnalyticsStorage, allowAnalytics ? ConsentStatus.Granted : ConsentStatus.Denied },
            { ConsentType.AdStorage, ConsentStatus.Denied },
            { ConsentType.AdUserData, ConsentStatus.Denied },
            { ConsentType.AdPersonalization, ConsentStatus.Denied }
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ClosePriorTestSession()
        {
            if (Application.identifier != SparkV13RemoteClient.StagingPackage || PlayerPrefs.GetInt(ShutdownPending) != 1) return;
            try
            {
                if (FirebaseApp.DefaultInstance.Options.ProjectId != Project) return;
                CloseAnalytics();
            }
            catch (Exception) { Debug.LogWarning("[Spark] Staging telemetry shutdown could not be confirmed."); }
        }

        static void CloseAnalytics()
        {
            FirebaseAnalytics.SetAnalyticsCollectionEnabled(false);
            FirebaseAnalytics.SetConsent(Consent(false));
            PlayerPrefs.DeleteKey(ShutdownPending);
            PlayerPrefs.Save();
        }

        public void SendStagingAnalyticsEvent()
        {
            if (!CanUseFirebase()) return;
            try
            {
                analytics = true;
                PlayerPrefs.SetInt(ShutdownPending,1);
                PlayerPrefs.Save();
                FirebaseAnalytics.SetConsent(Consent(true));
                FirebaseAnalytics.SetAnalyticsCollectionEnabled(true);
                FirebaseAnalytics.LogEvent("spark_staging_privacy_test");
                Status = "Staging test event queued. Verify it in Firebase DebugView.";
            }
            catch (Exception)
            {
                Withdraw();
                Status = "Staging Analytics could not send the test event.";
            }
        }

        public void RecordStagingCrashSample()
        {
            if (!CanUseFirebase()) return;
            try
            {
                // Leave automatic upload off. Record one anonymous nonfatal diagnostic.
                Crashlytics.IsCrashlyticsCollectionEnabled = false;
                Crashlytics.LogException(new InvalidOperationException("SPARK staging Crashlytics verification"));
                crashChoice = true;
                Status = "A staging diagnostic was recorded. Upload pending reports only on this disposable test profile.";
            }
            catch (Exception) { Status = "Crashlytics could not record the test diagnostic."; }
        }

        public void UploadPendingStagingCrashes()
        {
            if (!crashChoice || !CanUseFirebase()) return;
            crashChoice = false;
            try
            {
                using var sdk = new AndroidJavaClass("com.google.firebase.crashlytics.FirebaseCrashlytics");
                using var instance = sdk.CallStatic<AndroidJavaObject>("getInstance");
                instance.Call("sendUnsentReports");
                Status = "One-time upload requested. Verify delivery in the staging Crashlytics console.";
            }
            catch (Exception) { Status = "Crashlytics could not request upload."; }
        }

        public void Withdraw()
        {
            crashChoice = false;
            if (!analytics) { Status = "Staging telemetry choices are off."; return; }
            try
            {
                CloseAnalytics();
                analytics = false;
                Status = "Staging telemetry choices are off.";
            }
            catch (Exception) { Status = "Telemetry shutdown could not be confirmed."; }
        }

        void Update()
        {
            if ((!analytics && !crashChoice) || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + .25f;
            if (!Gate) Withdraw();
        }
        void OnApplicationPause(bool paused) { if (paused) Withdraw(); }
        void OnDisable() => Withdraw();
    }
}
#endif
