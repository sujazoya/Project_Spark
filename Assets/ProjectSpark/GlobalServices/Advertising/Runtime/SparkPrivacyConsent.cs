using System;
using System.Collections.Concurrent;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using ProjectSpark.Gameplay;
using UnityEngine.SceneManagement;
#if DEVELOPMENT_BUILD
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
#endif
#endif

namespace ProjectSpark.GlobalServices.Advertising
{
    // One UMP session per app launch. Both sample-ad surfaces read the same decision.
    public sealed class SparkPrivacyConsent : MonoBehaviour
    {
        public const string Website = "https://project-spark-legal.web.app/";
        public const string AccountDeletionUrl = Website + "account-deletion";
        public static SparkPrivacyConsent Active { get; private set; }
        public enum Phase { Idle, Updating, WaitingForMenu, ShowingForm, Ready, Restricted, Error }
        public Phase State { get; private set; }
        public bool Adult { get; private set; }
        public string Status { get; private set; } = "Privacy choices unavailable on this device.";

        public static bool AllowsSampleRequests(bool adult, Phase phase, bool umpAllows) =>
            adult && phase == Phase.Ready && umpAllows;

#if UNITY_ANDROID && !UNITY_EDITOR
        public event Action Changed;
        const string AgePreference = "Spark.Privacy.Adult";
        readonly ConcurrentQueue<Action> callbacks = new ConcurrentQueue<Action>();
        int generation;
        bool busy;
        bool refreshPending;
        bool refreshed;
        bool activeRequestAdult;
        bool automaticFormPending;
        bool sampleSdkStarting;
        float nextFormCheck;
        string consentStatus = "Unknown";
        string optionsStatus = "Unknown";

        public bool CanLoadSample => Debug.isDebugBuild && Active == this && !busy &&
            Application.internetReachability != NetworkReachability.NotReachable &&
            (Application.identifier == ProjectSpark.AbsoluteV13.SparkV13RemoteClient.StagingPackage ||
             Application.identifier == ProjectSpark.GlobalServices.AbsoluteV11.SparkV11DeviceLab.LabPackage) &&
            AllowsSampleRequests(Adult, State, ConsentInformation.CanRequestAds());
        public bool HasPrivacyOptions => Adult && optionsStatus == "Required";
        public bool Busy => busy;
        public int DecisionVersion => generation;
        public bool SampleSdkReady { get; private set; }

        public void InitializeSampleSdk()
        {
            if (!CanLoadSample || sampleSdkStarting || SampleSdkReady) return;
            sampleSdkStarting = true;
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            try
            {
                MobileAds.Initialize(status => callbacks.Enqueue(() =>
                {
                    if (Active != this) return;
                    sampleSdkStarting = false;
                    SampleSdkReady = status != null;
                }));
            }
            catch (Exception) { sampleSdkStarting = false; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartSession()
        {
            if (Active || (Application.identifier != "com.sarabix.spark" &&
                Application.identifier != ProjectSpark.AbsoluteV13.SparkV13RemoteClient.StagingPackage &&
                Application.identifier != "com.sarabix.spark.v11lab")) return;
            var root = new GameObject("Spark Privacy Settings");
            DontDestroyOnLoad(root);
            Active = root.AddComponent<SparkPrivacyConsent>();
            root.AddComponent<SparkPrivacyMenu>();
        }

        void Start()
        {
            Adult = PlayerPrefs.GetInt(AgePreference, 0) == 1;
            Refresh();
        }

        void OnDestroy()
        {
            generation++;
            if (Active == this) Active = null;
        }

        void Update()
        {
            while (callbacks.TryDequeue(out var callback)) callback();
            if (!automaticFormPending || Time.unscaledTime < nextFormCheck) return;
            nextFormCheck = Time.unscaledTime + .25f;
            if (SafeToShow()) ShowRequired();
        }

        // Only the age band is retained. Never ask for a date of birth or assume a 13+ audience is adult.
        public void SetAdult(bool adult)
        {
            if (Adult == adult) return;
            Adult = adult;
            PlayerPrefs.SetInt(AgePreference, adult ? 1 : 0);
            PlayerPrefs.Save();
            automaticFormPending = false;
            if (busy)
            {
                refreshPending = true;
                Set(Phase.Updating, "Updating privacy choices…");
            }
            else Refresh();
        }

        public void Refresh()
        {
            if (busy || Active != this) return;
            automaticFormPending = false;
            refreshed = false;
            busy = true;
            activeRequestAdult = Adult;
            int operation = ++generation;
            Set(Phase.Updating, "Checking privacy choices…");
            try
            {
                ConsentInformation.Update(RequestParameters(), error => Post(operation, () => OnUpdated(error == null)));
            }
            catch (Exception) { FinishError(); }
        }

        ConsentRequestParameters RequestParameters()
        {
            var parameters = new ConsentRequestParameters { TagForUnderAgeOfConsent = !Adult };
#if DEVELOPMENT_BUILD
            // A physical tester may opt in locally. Release builds and the production package ignore it.
            if (Application.identifier == ProjectSpark.AbsoluteV13.SparkV13RemoteClient.StagingPackage)
            {
                var file = new FileInfo(Path.Combine(Application.persistentDataPath, "SparkUmpTestDevice.json"));
                if (file.Exists && file.Length <= 512)
                {
                    var test = JsonUtility.FromJson<TestDevice>(File.ReadAllText(file.FullName));
                    if (test != null && Regex.IsMatch(test.hashedId ?? "", "^[A-Fa-f0-9]{32}$") &&
                        (test.region == "EEA" || test.region == "US"))
                        parameters.ConsentDebugSettings = new ConsentDebugSettings
                        {
                            DebugGeography = test.region == "EEA" ? DebugGeography.EEA : DebugGeography.RegulatedUSState,
                            TestDeviceHashedIds = new List<string> { test.hashedId }
                        };
                }
            }
#endif
            return parameters;
        }

#if DEVELOPMENT_BUILD
        [Serializable] sealed class TestDevice
        {
            public string region = "";
            public string hashedId = "";
        }
#endif

        void OnUpdated(bool success)
        {
            if (RestartIfNeeded()) return;
            if (!success) { FinishError(); return; }
            refreshed = true;
            ReadStatus();
            if (!Adult)
            {
                busy = false;
                Set(Phase.Restricted, "Advertising unavailable for this age setting.");
                return;
            }
            automaticFormPending = true;
            Set(Phase.WaitingForMenu, "Privacy choices are ready to check in the main menu.");
        }

        void ShowRequired()
        {
            // Keep busy across update and form presentation so the prior consent cannot open an ad.
            automaticFormPending = false;
            Set(Phase.ShowingForm, "Checking whether a privacy form is required…");
            int operation = generation;
            try
            {
                ConsentForm.LoadAndShowConsentFormIfRequired(error => Post(operation, () => OnFormComplete(error == null)));
            }
            catch (Exception) { FinishError(); }
        }

        public void OpenPrivacyOptions()
        {
            if (busy || !SafeToShow() || !Adult) return;
            if (!refreshed) { Refresh(); return; }
            if (!HasPrivacyOptions) return;
            busy = true;
            activeRequestAdult = Adult;
            int operation = ++generation;
            Set(Phase.ShowingForm, "Opening advertising privacy choices…");
            try
            {
                ConsentForm.ShowPrivacyOptionsForm(error => Post(operation, () => OnFormComplete(error == null)));
            }
            catch (Exception) { FinishError(); }
        }

        void OnFormComplete(bool success)
        {
            if (RestartIfNeeded()) return;
            if (!success) { FinishError(); return; }
            busy = false;
            ReadStatus();
            Set(Phase.Ready, HasPrivacyOptions ? "Advertising privacy choices available." :
                "No advertising privacy form is required for your current region.");
        }

        bool RestartIfNeeded()
        {
            if (!refreshPending && activeRequestAdult == Adult) return false;
            refreshPending = false;
            busy = false;
            Refresh();
            return true;
        }

        void FinishError()
        {
            if (RestartIfNeeded()) return;
            busy = false;
            refreshed = false;
            automaticFormPending = false;
            consentStatus = optionsStatus = "Unknown";
            Set(Phase.Error, "Privacy service unavailable. Retry when connected.");
        }

        void Post(int operation, Action callback) => callbacks.Enqueue(() =>
        {
            if (Active == this && operation == generation) callback();
        });

        void ReadStatus()
        {
            consentStatus = ConsentInformation.ConsentStatus.ToString();
            optionsStatus = ConsentInformation.PrivacyOptionsRequirementStatus.ToString();
        }

        void Set(Phase state, string text)
        {
            State = state;
            Status = text;
            Changed?.Invoke();
        }

        internal static bool SafeToShow()
        {
            if (!Application.isFocused) return false;
            if (ProjectSpark.Bootstrap.Bootstrap.PrivacyVisible) return true;
            string scene = SceneManager.GetActiveScene().name;
            if (Debug.isDebugBuild && (scene == ProjectSpark.GlobalServices.AbsoluteV11.SparkV11DeviceLab.LabScene ||
                scene == "SparkAdPreview" || scene == "SparkAdsV107Test")) return true;
            if (scene != "MainMenu") return false;
            var level = FindFirstObjectByType<LevelGamePlayManager>();
            return !level || !level.IsPlaying;
        }

        [Serializable] sealed class Diagnostic
        {
            public int schema = 1;
            public string source = "android-development";
            public string phase, consent, privacyOptions, observedUtc;
            public bool canRequestSampleAds;
            public bool realAdsEnabled;
        }

        public void CopyDiagnostics()
        {
            if (!Debug.isDebugBuild) return;
            GUIUtility.systemCopyBuffer = JsonUtility.ToJson(new Diagnostic
            {
                phase = State.ToString(), consent = consentStatus, privacyOptions = optionsStatus,
                canRequestSampleAds = CanLoadSample, realAdsEnabled = false,
                observedUtc = DateTime.UtcNow.ToString("O")
            }, true);
        }
#endif
    }
}
