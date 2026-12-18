using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices;
using ProjectSpark.GlobalServices.Advertising;
using ProjectSpark.GlobalServices.Identity;
using ProjectSpark.GlobalServices.NativeIdentity;
using ProjectSpark.AbsoluteV13;
using ProjectSpark.UIManagement;
using ProjectSpark.SparkV5.Pro;

namespace ProjectSpark.Bootstrap
{
    public sealed partial class Bootstrap
    {
        static void Legal(string route) => Application.OpenURL(SparkPrivacyConsent.Website+route);
        void Account()
        {
            Begin(Page.Account); Title("IDENTITY    /    "+(Offline?"OFFLINE":"THIS DEVICE"),AccountLabel);
            string detail;
            bool productionLogin = SparkProductionLogin.AllowedNow();
            if (!identityAllowed)
                detail = Application.isEditor
                    ? "Google Play Games sign-in and cloud save are disabled in the Unity Editor. Campaign progress is saved locally."
                    : "This build uses a local profile. Google Play Games sign-in is disabled. Campaign progress is saved on this device.";
            else if (productionLogin && string.IsNullOrEmpty(identity.CloudUid) && !identity.Busy)
                detail = "Connect with Google Play Games. Your campaign remains on this device. " +
                    (identity.Status == "Offline identity" ? "" : identity.Status);
            else if (productionLogin && !identity.Busy)
                detail = "Game account connected. Cloud sync and score uploads are not enabled.";
            else if (!identity.Busy && identity.CloudReady && identity.CloudUid.Length == 0 && !identity.PlayGamesAvailable)
                detail = "Account services are ready, but Play Games sign-in is not configured for this build. Campaign progress stays on this device.";
            else
                detail = identity.Status;
            TextAt(sheet,detail,34,219,726,123,25,Soft);
            TextAt(sheet,"Need help recovering an account? Contact support. Never send a password.",34,369,637,95,20,Snow);
            if (identityAllowed)
            {
                bool signed=identity.CloudUid.Length!=0;
                if (signed)
                {
                    string original=identity.CloudUid;
                    Key(sheet,"Sign out",791,229,365,62,identity.Busy?null:()=>Confirm("Sign out?",
                        identity.IsAnonymous?"You may lose access to this cloud guest. Local progress will stay here.":"Your local campaign will stay on this device.",
                        "Sign out",()=>{
                            if (!identity.Busy && SparkNativeIdentityPolicy.SameAccount(original,identity.CloudUid))
                                _=identity.SignOutAsync(identity.IsAnonymous);
                            Account();
                        },Account));
                }
                else if(productionLogin)
                    Key(sheet,"Sign in with Play Games",791,229,365,62,identity.Busy||Offline?null:()=>{_=identity.SignInProductionAsync();},true);
                else if(!identity.CloudReady)
                    Key(sheet,"Connect account services",791,229,365,62,identity.Busy||Offline?null:()=>{_=identity.InitializeCloudAsync();},true);
                else if(identity.PlayGamesAvailable && SparkNativeIdentityPanel.PlayAdapterCompiled)
                    Key(sheet,"Sign in with Play Games",791,229,365,62,identity.Busy||Offline?null:()=>{_=identity.SignInWithPlayGamesAsync();},true);
                if (identity.CanBrowseAchievements)
                    Key(sheet,"Google Play achievements",791,309,365,62,identity.Busy||Offline?null:()=>{_=identity.BrowseAchievementsAsync();});
            }
            Key(sheet,"Privacy",34,508,250,64,Privacy);
            Key(sheet,"Support",304,508,250,64,()=>Legal("support"));
            Key(sheet,"Request account deletion",574,508,370,64,()=>Confirm("Open deletion instructions?",
                "Continue to the official request page. Opening the page does not delete any account or save. Follow up with support for request status.",
                "Open instructions",()=>{Account();Legal("account-deletion");},Account));
            Key(sheet,"Back",964,508,198,64,Return);
        }
        void Privacy()
        {
            Begin(Page.Privacy); Title("YOUR DATA    /    SARABIX INTERACTIVE","Privacy and support");
            TextAt(sheet,"Your campaign is stored on this device. Review the data policy before connecting services. Account deletion requests are handled through support.",34,220,724,137,23,Soft);
            Key(sheet,"Privacy policy",34,410,256,63,()=>Legal("privacy-policy"));
            Key(sheet,"Terms of service",309,410,256,63,()=>Legal("terms-of-service"));
            Key(sheet,"Account",584,410,256,63,Account);
            Key(sheet,"Help & support",859,410,273,63,()=>Legal("support"));
            Key(sheet,"Back",34,570,220,60,Return,true);
#if UNITY_ANDROID && !UNITY_EDITOR
            var consent=SparkPrivacyConsent.Active;
            if (consent)
            {
                TextAt(sheet,consent.Status,784,199,365,107,18,Soft);
                Key(sheet,consent.Adult?"Use under-18 protection":"I am 18 or older",784,318,365,55,
                    consent.Busy?null:()=>Confirm("Confirm age preference?", "This changes your advertising privacy choices. It does not enable real advertising.",
                    "Confirm",()=>{consent.SetAdult(!consent.Adult);Privacy();},Privacy));
                if(consent.State==SparkPrivacyConsent.Phase.Error)
                    Key(sheet,"Retry privacy check",792,570,340,60,consent.Busy?null:consent.Refresh);
                else if(consent.HasPrivacyOptions)
                    Key(sheet,"Ad privacy options",792,570,340,60,consent.Busy?null:consent.OpenPrivacyOptions);
            }
#endif
        }
    }
}
