using System;
using System.Collections.Generic;
using ProjectSpark.Gameplay;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace ProjectSpark.AbsoluteV13
{
    // Bind existing approved uGUI panel. Keep this presenter on an always-active parent.
    public sealed class SparkV13NoticePanel : MonoBehaviour
    {
        [SerializeField] SparkV13RemoteClient source;
        [SerializeField] GameObject panel;
        [SerializeField] TMP_Text title,message,firstLabel,secondLabel;
        [SerializeField] Button first,second,close;
        [SerializeField] GameObject menuSurface;
        [SerializeField] LevelGamePlayManager gameplay;
        [SerializeField] bool menuSafe;
        SparkV13RemoteClient.Campaign current;
        int currentRevision;
        float next;
        int renderedPolicyRevision, seenPolicyRevision;
        long renderedUntil;
        readonly HashSet<string> seenPolicyItems = new HashSet<string>(StringComparer.Ordinal);
        bool offersUpdate;
        double nextCampaignAllowed;
        void OnEnable(){if(source!=null)source.Changed+=Evaluate;if(close!=null)close.onClick.AddListener(Dismiss);if(first!=null)first.onClick.AddListener(First);if(second!=null)second.onClick.AddListener(Second);Evaluate();}
        void OnDisable(){if(source!=null)source.Changed-=Evaluate;if(close!=null)close.onClick.RemoveListener(Dismiss);if(first!=null)first.onClick.RemoveListener(First);if(second!=null)second.onClick.RemoveListener(Second);Hide();}
        void Update(){if(Time.unscaledTime>=next){next=Time.unscaledTime+1f;Evaluate();}}
        public void SetMenuSafe(bool safe){menuSafe=safe;Evaluate();}
        bool SafeMenu => menuSafe && menuSurface && menuSurface.activeInHierarchy &&
            SceneManager.GetActiveScene().name == "MainMenu" &&
            (!gameplay || gameplay.RuntimeState != LevelGamePlayManager.LevelRuntimeState.Playing);
        bool Bound=>source!=null&&panel!=null&&panel!=gameObject&&title!=null&&message!=null&&firstLabel!=null&&secondLabel!=null&&first!=null&&second!=null&&close!=null;
        void Evaluate()
        {
            if (!Bound || !SafeMenu) { Hide(); return; }
            var feed = source.CurrentNotifications;
            if (current != null)
            {
                var replacement = feed == null ? null : Array.Find(feed.campaigns, item => item.id == current.id);
                if (replacement == null || !source.Eligible(replacement) || replacement.delivery == "PUSH") { Hide(); return; }
                if (currentRevision != feed.revision)
                {
                    if (!source.TryClaimInApp(replacement)) { Hide(); return; }
                    current = replacement;
                    currentRevision = feed.revision;
                    Render();
                }
                return;
            }

            var policy = source.CurrentPolicy;
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (renderedPolicyRevision != 0)
            {
                if (policy == null || renderedPolicyRevision != policy.revision || now >= renderedUntil) Hide();
                else return;
            }
            if (feed != null && feed.enabled && Time.realtimeSinceStartupAsDouble >= nextCampaignAllowed)
            {
                foreach (var campaign in feed.campaigns)
                {
                    if (AlreadySeen(campaign) || !source.TryClaimInApp(campaign)) continue;
                    current = campaign;
                    nextCampaignAllowed = Time.realtimeSinceStartupAsDouble + 60;
                    currentRevision = feed.revision;
                    PlayerPrefs.SetInt("SparkV13.Staging.Seen." + campaign.id, 1);
                    PlayerPrefs.Save();
                    Render();
                    return;
                }
            }
            if (policy == null || policy.expiresUtc <= now) return;
            if (seenPolicyRevision != policy.revision)
            {
                seenPolicyRevision = policy.revision;
                seenPolicyItems.Clear();
            }
            var notice = Array.Find(policy.notices, item => now >= item.startUtc && now < item.endUtc && !seenPolicyItems.Contains(item.id));
            bool showMaintenance = notice == null && source.Maintenance && !seenPolicyItems.Contains("@maintenance");
            bool showUpdate = notice == null && !showMaintenance && source.UpdateRecommended && !seenPolicyItems.Contains("@update");
            if (notice == null && !showMaintenance && !showUpdate) return;

            seenPolicyItems.Add(notice != null ? notice.id : showMaintenance ? "@maintenance" : "@update");
            renderedPolicyRevision = policy.revision;
            renderedUntil = notice?.endUtc ?? policy.expiresUtc;
            offersUpdate = source.UpdateRecommended;
            title.richText = message.richText = firstLabel.richText = false;
            title.text = notice == null ? showMaintenance ? "Maintenance" : "Update available" : notice.title;
            message.text = notice == null
                ? showMaintenance ? "Online services are undergoing maintenance." : "A newer Project Spark version is available."
                : notice.body;
            firstLabel.text = "Update Now";
            first.gameObject.SetActive(offersUpdate);
            second.gameObject.SetActive(false);
            panel.SetActive(true);
        }
        void Render(){title.richText=false;message.richText=false;firstLabel.richText=false;secondLabel.richText=false;title.text=current.title;message.text=current.message;first.gameObject.SetActive(current.buttons.Length>0);second.gameObject.SetActive(current.buttons.Length>1);if(current.buttons.Length>0)firstLabel.text=current.buttons[0].text;if(current.buttons.Length>1)secondLabel.text=current.buttons[1].text;panel.SetActive(true);}
        void Hide(){current=null;renderedPolicyRevision=0;offersUpdate=false;if(panel!=null&&panel!=gameObject)panel.SetActive(false);}
        bool AlreadySeen(SparkV13RemoteClient.Campaign campaign)
        {
            string key = "SparkV13.Staging.Later." + campaign.id;
            if (long.TryParse(PlayerPrefs.GetString(key, ""), out long wake))
            {
                if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() < wake) return true;
                PlayerPrefs.DeleteKey(key);
                return false;
            }
            return PlayerPrefs.GetInt("SparkV13.Staging.Seen." + campaign.id, 0) != 0;
        }
        void Dismiss()=>Hide();
        void First()=>Execute(0);
        void Second()=>Execute(1);
        void Execute(int index)
        {
            if (SafeMenu && current == null && renderedPolicyRevision != 0 && offersUpdate && index == 0 && source.UpdateRecommended)
            {
                Hide();
                Application.OpenURL(SparkV13RemoteClient.StoreUrl);
                return;
            }
            if (!SafeMenu || current == null || !source.Eligible(current) || index >= current.buttons.Length)
            {
                Hide();
                return;
            }

            string id = current.id;
            string action = current.buttons[index].action;
            if (action == "OPEN_EVENT" || action == "VIEW_ANNOUNCEMENT")
            {
                var policy = source.CurrentPolicy;
                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                if (policy == null || policy.expiresUtc <= now) { Hide(); return; }
                if (action == "OPEN_EVENT")
                {
                    var item = Array.Find(policy.events, entry => entry.id == id && now >= entry.startUtc && now < entry.endUtc);
                    if (item == null) { Hide(); return; }
                    title.text = item.title;
                    message.text = "This event is available in the current signed schedule.";
                }
                else
                {
                    var item = Array.Find(policy.notices, entry => entry.id == id && now >= entry.startUtc && now < entry.endUtc);
                    if (item == null) { Hide(); return; }
                    title.text = item.title;
                    message.text = item.body;
                }
                first.gameObject.SetActive(false);
                second.gameObject.SetActive(false);
                return;
            }

            Hide();
            if (action == "UPDATE_APP" || action == "RATE_APP") Application.OpenURL(SparkV13RemoteClient.StoreUrl);
            else if (action == "YES" || action == "NO")
            {
                PlayerPrefs.SetString("SparkV13.Staging.Choice." + id, action);
                PlayerPrefs.Save();
            }
            else if (action == "LATER")
            {
                PlayerPrefs.SetString("SparkV13.Staging.Later." + id, DateTimeOffset.UtcNow.AddMinutes(15).ToUnixTimeSeconds().ToString());
                PlayerPrefs.Save();
            }
        }
    }
}
