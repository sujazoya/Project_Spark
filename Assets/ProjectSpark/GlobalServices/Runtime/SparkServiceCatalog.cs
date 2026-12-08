using System;
using System.Collections.Generic;

namespace ProjectSpark.GlobalServices
{
    public enum ServiceId { LocalProfile, LocalSave, Identity, PlayGames, Achievements, Leaderboards, CloudSave, Integrity, Backend, Billing, Subscriptions, Entitlements, Consent, Advertising, Analytics, CrashReports, Performance, RemoteConfig, Notifications, Content, Updates, Reviews, Support, Administration }
    public enum ServiceMode { Disabled, Mock, Live }
    public enum ServiceState { Disabled, Waiting, Starting, MockReady, Ready, Blocked, Failed, Stopped }
    public enum SparkEnvironment { Development, Staging, Production }
    public sealed class ServiceDefinition
    {
        public readonly ServiceId Id;
        public readonly string Provider;
        public readonly ServiceId[] Dependencies;
        public readonly bool MockAllowed;
        public ServiceDefinition(ServiceId id, string provider, bool mockAllowed, params ServiceId[] dependencies)
        { Id = id; Provider = provider; MockAllowed = mockAllowed; Dependencies = dependencies; }
    }
    public static class SparkServiceCatalog
    {
        // Topological order is intentional. No service may infer authorization from readiness.
        public static readonly IReadOnlyList<ServiceDefinition> All = Array.AsReadOnly(new[] {
            new ServiceDefinition(ServiceId.LocalProfile,"Local sandbox",true),
            new ServiceDefinition(ServiceId.LocalSave,"Local sandbox",true,ServiceId.LocalProfile),
            new ServiceDefinition(ServiceId.Identity,"Firebase Authentication / game identity",true),
            new ServiceDefinition(ServiceId.PlayGames,"Google Play Games v2",true),
            new ServiceDefinition(ServiceId.Backend,"Cloud Functions / Cloud Run",false,ServiceId.Identity),
            new ServiceDefinition(ServiceId.Integrity,"Play Integrity + backend",false,ServiceId.Backend),
            new ServiceDefinition(ServiceId.Achievements,"Play Games",true,ServiceId.PlayGames),
            new ServiceDefinition(ServiceId.Leaderboards,"Play Games + verified scores",false,ServiceId.PlayGames,ServiceId.Integrity),
            new ServiceDefinition(ServiceId.CloudSave,"Firestore",true,ServiceId.Identity),
            new ServiceDefinition(ServiceId.Billing,"Unity IAP",false,ServiceId.Backend,ServiceId.Integrity),
            new ServiceDefinition(ServiceId.Subscriptions,"Google Play Billing",false,ServiceId.Billing),
            new ServiceDefinition(ServiceId.Entitlements,"Verified backend",false,ServiceId.Billing,ServiceId.Backend),
            new ServiceDefinition(ServiceId.Consent,"Google UMP / privacy policy",false),
            new ServiceDefinition(ServiceId.Advertising,"AdMob",false,ServiceId.Consent),
            new ServiceDefinition(ServiceId.Analytics,"Firebase Analytics",false,ServiceId.Consent),
            new ServiceDefinition(ServiceId.CrashReports,"Firebase Crashlytics",false,ServiceId.Consent),
            new ServiceDefinition(ServiceId.Performance,"Local Unity metrics",true),
            new ServiceDefinition(ServiceId.RemoteConfig,"Firebase Remote Config",false),
            new ServiceDefinition(ServiceId.Notifications,"FCM",false,ServiceId.Consent),
            new ServiceDefinition(ServiceId.Content,"Addressables / CDN",false),
            new ServiceDefinition(ServiceId.Updates,"Google Play In-App Updates",false),
            new ServiceDefinition(ServiceId.Reviews,"Google Play In-App Review",false),
            new ServiceDefinition(ServiceId.Support,"Support backend",false,ServiceId.Identity),
            new ServiceDefinition(ServiceId.Administration,"Master Handler gateway",false,ServiceId.Backend)
        });
        public static bool DependenciesReady(ServiceDefinition def, ServiceMode mode, Func<ServiceId,ServiceState> get)
        {
            foreach(var id in def.Dependencies) { var state=get(id); if(state!=ServiceState.Ready && !(mode==ServiceMode.Mock && state==ServiceState.MockReady)) return false; }
            return true;
        }
    }
}
