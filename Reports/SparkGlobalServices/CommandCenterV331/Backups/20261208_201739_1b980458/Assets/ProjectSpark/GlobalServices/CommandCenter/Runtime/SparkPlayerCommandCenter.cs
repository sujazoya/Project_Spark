using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ProjectSpark.GlobalServices.NativeProgression;
using ProjectSpark.GlobalServices.PlayerUniverse;
using ProjectSpark.GlobalServices.Identity;
using ProjectSpark.GlobalServices.CloudVault;

namespace ProjectSpark.GlobalServices.CommandCenter
{
    // Read-only presentation. Never starts authentication or network operations automatically.
    [DisallowMultipleComponent]
    public sealed class SparkPlayerCommandCenter : MonoBehaviour
    {
        [Header("Explicit native bindings")]
        [SerializeField] SparkNativeProgressionBridge bridge;
        [SerializeField] SparkIdentityManager identity;
        [SerializeField] SparkCloudVault vault;
        [SerializeField] SparkNativeCampaignMap approvedMap;
        [SerializeField] SparkUniverseSettings universe;
        [Header("Presentation")]
        [SerializeField] bool generateInterface = true;
        [SerializeField] TMP_FontAsset font;
        [Header("Optional manual UI labels")]
        [SerializeField] TMP_Text manualProgress, manualAwards, manualRank, manualIdentity, manualVault, manualSecurity;
        static readonly Color Ink=new Color32(9,21,31,255), Panel=new Color32(18,42,56,255), Panel2=new Color32(28,58,74,255), Cyan=new Color32(105,222,255,255), Muted=new Color32(160,189,205,255), White=new Color32(235,246,252,255), Amber=new Color32(232,190,119,255), Mint=new Color32(117,226,179,255);
        static readonly string[] Tabs={"PROFILE","CAMPAIGN","AWARDS","RANKS","VAULT","SYSTEM"};
        static readonly string[] Boards={"Global Engineer / verified campaign score","Circuit Master / circuit accuracy","Speed Engineer / validated time","Precision Expert / measurement precision","Motherboard Expert / verified performance","Independent Engineer / independent performance","Weekly Challenge / verified event score"};
        List<UniverseAchievement> catalog;
        HashSet<string> unlocked=new HashSet<string>(StringComparer.Ordinal);
        HashSet<int> levels=new HashSet<int>();
        Dictionary<int,string> names=new Dictionary<int,string>();
        RectTransform shell, body, filterBar;
        ScrollRect scroll;
        TMP_Text headline, footer;
        TMP_InputField search;
        Button[] nav;
        Coroutine ticker;
        string key, query="", notice="No external operations initiated.", archiveSummary="Select Inspect local snapshots to read backup summaries.";
        int tab,page;
        bool ready, built;
        int lastW=-1,lastH=-1;
        Rect lastSafe;
        public bool NativeReady => bridge && bridge.Ready;
        public int CompletedCount => NativeReady ? bridge.CompletedCount : -1;
        public int LocalAwardCount => NativeReady ? bridge.AchievementCount : -1;
        public int ActiveTab => tab;
        public int VisibleRows { get; private set; }
        public bool InterfaceBuilt => built;
        public void Bind(SparkNativeProgressionBridge native, SparkIdentityManager account, SparkCloudVault localVault, SparkNativeCampaignMap map, SparkUniverseSettings settings)
        { bridge=native;identity=account;vault=localVault;approvedMap=map;universe=settings;archiveSummary="Select Inspect local snapshots to read backup summaries."; key=null; if(isActiveAndEnabled && Application.isPlaying) Refresh(); }
        void OnEnable(){ if(Application.isPlaying){ if(catalog==null)catalog=UniverseRules.Catalog(); if(generateInterface&&!built)Build(); key=null;Refresh();ticker=StartCoroutine(Poll()); } }
        void OnDisable(){if(ticker!=null)StopCoroutine(ticker);ticker=null;}
        IEnumerator Poll(){var wait=new WaitForSecondsRealtime(.75f);while(true){yield return wait;Refresh();}}
        string IdentityText(){var id=identity?identity:SparkIdentityManager.Instance; if(!id)return "Identity service not started"; if(id.Busy)return "Account operation in progress"; if(!string.IsNullOrEmpty(id.CloudUid))return id.IsAnonymous?"Cloud guest session":"Cloud account session"; return "Offline guest / no cloud account";}
        string PlatformText(){var id=identity?identity:SparkIdentityManager.Instance;return id&&id.PlatformSignedIn?"Play Games signed in":"Play Games not signed in";}
        string VaultText()=>vault?vault.Status:"Vault component not assigned";
        bool BrowseReady()=>universe&&SparkUniversePlayGames.CanBrowse(universe);
        void Refresh(){
            ready=NativeReady; var id=IdentityText();var platform=PlatformText();var vaultState=VaultText();
            var done=ready?bridge.CopyCompleted():Array.Empty<int>();var awards=ready?bridge.CopyAchievementIds():Array.Empty<string>();
            var next=ready+"|"+string.Join(",",done)+"|"+string.Join(",",awards)+"|"+id+"|"+platform+"|"+vaultState+"|"+BrowseReady()+"|"+(bridge?bridge.Status:"");
            ApplySafeArea();if(next==key)return;key=next;levels=new HashSet<int>(done);unlocked=new HashSet<string>(awards,StringComparer.Ordinal);
            names.Clear();if(ready&&approvedMap&&approvedMap.entries!=null&&approvedMap.approvedFingerprint==NativeProjectionRules.Fingerprint(approvedMap.campaignId,approvedMap.entries))foreach(var row in approvedMap.entries)if(row!=null)names[row.catalogLevel]=row.displayName;
            if(manualProgress)manualProgress.text=ready?levels.Count+" / 130":"Unavailable";
            if(manualAwards)manualAwards.text=ready?unlocked.Count+" / 139 (138 locally eligible)":"Unavailable";
            if(manualRank)manualRank.text=SparkCommandRules.Rank(ready?levels.Count:-1);
            if(manualIdentity)manualIdentity.text=id;if(manualVault)manualVault.text=vaultState;if(manualSecurity)manualSecurity.text="Native upload, restore and competitive submission: BLOCKED";
            if(built)Render(false);
        }
        public void RefreshView(){key=null;Refresh();}
        public void SelectTab(int value){if(value<0||value>=Tabs.Length)return;tab=value;page=0;query="";if(search)search.SetTextWithoutNotify("");if(built)Render(true);}
        public void SetSearch(string value){query=(value??"").Trim();page=0;if(built)Render(true);}
        public void NextPage(){page++;if(built)Render(true);}
        public void PreviousPage(){page=Math.Max(0,page-1);if(built)Render(true);}
        public void InspectLocalSnapshots(){
            if(!Application.isPlaying||!approvedMap||!ready){archiveSummary="Inspection blocked: assign the approved map and a ready native bridge.";}
            else try {var root=SparkCloudVault.ArchiveRoot;var files=Directory.Exists(root)?Directory.GetFiles(root,"native_*.json"):Array.Empty<string>();Array.Sort(files,(a,b)=>File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));var lines=new List<string>();for(int i=0;i<Math.Min(20,files.Length);i++){try{var v=VaultRules.Preview(files[i],approvedMap);lines.Add(v.capturedUtc+" | "+v.completed.Length+" completed | device-only");}catch(Exception){lines.Add("Snapshot "+(i+1)+" | invalid or incompatible");}}archiveSummary=files.Length==0?"No local snapshots found.":files.Length+" local snapshots (showing up to 20)\n"+string.Join("\n",lines);}
            catch(Exception){archiveSummary="Snapshot inspection failed. No files changed.";}if(built)Render(false);
        }
        public void OpenPlatformAwards(){try{notice=BrowseReady()&&SparkUniversePlayGames.ShowAchievements(universe)?"Platform achievements requested.":"Platform browsing blocked by existing staging gates.";}catch(Exception){notice="Platform browsing failed; no score or achievement submitted.";}if(built)Render(false);}
        public void OpenPlatformRanks(){try{notice=BrowseReady()&&SparkUniversePlayGames.ShowLeaderboards(universe)?"Platform leaderboards requested.":"Platform browsing blocked by existing staging gates.";}catch(Exception){notice="Platform browsing failed; no score or achievement submitted.";}if(built)Render(false);}
        string LevelName(int n)=>names.TryGetValue(n,out string value)&&!string.IsNullOrWhiteSpace(value)?value:"Level "+n.ToString("D3");
        void ApplySafeArea(){if(!shell)return;var canvas=GetComponent<Canvas>();if(!canvas||canvas.renderMode!=RenderMode.ScreenSpaceOverlay)return;var safe=Screen.safeArea;if(Screen.width<=0||Screen.height<=0)return;if(lastW==Screen.width&&lastH==Screen.height&&lastSafe==safe)return;lastW=Screen.width;lastH=Screen.height;lastSafe=safe;shell.anchorMin=new Vector2(safe.xMin/Screen.width,safe.yMin/Screen.height);shell.anchorMax=new Vector2(safe.xMax/Screen.width,safe.yMax/Screen.height);shell.offsetMin=Vector2.zero;shell.offsetMax=Vector2.zero;}
        RectTransform Node(string title,Transform parent){var g=new GameObject(title,typeof(RectTransform));g.transform.SetParent(parent,false);return (RectTransform)g.transform;}
        void Stretch(RectTransform r,float inset=0){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=new Vector2(inset,inset);r.offsetMax=new Vector2(-inset,-inset);}
        Image Background(RectTransform r,Color color){var i=r.gameObject.AddComponent<Image>();i.color=color;return i;}
        void Height(RectTransform r,float height){r.gameObject.AddComponent<LayoutElement>().preferredHeight=height;}
        VerticalLayoutGroup Stack(RectTransform r,int spacing=8,int pad=0){var l=r.gameObject.AddComponent<VerticalLayoutGroup>();l.padding=new RectOffset(pad,pad,pad,pad);l.spacing=spacing;l.childControlHeight=true;l.childControlWidth=true;l.childForceExpandHeight=false;l.childForceExpandWidth=true;return l;}
        HorizontalLayoutGroup Row(RectTransform r,int spacing=6){var l=r.gameObject.AddComponent<HorizontalLayoutGroup>();l.spacing=spacing;l.childControlWidth=true;l.childControlHeight=true;l.childForceExpandWidth=true;l.childForceExpandHeight=true;return l;}
        TMP_Text Text(RectTransform parent,string value,float size,Color color,float height=0){var r=Node("Label",parent);var t=r.gameObject.AddComponent<TextMeshProUGUI>();if(font)t.font=font;t.text=value;t.fontSize=size;t.color=color;t.richText=false;t.raycastTarget=false;t.alignment=TextAlignmentOptions.MidlineLeft;t.enableWordWrapping=true;if(height>0)Height(r,height);return t;}
        Button MakeButton(RectTransform parent,string label,Action action){var r=Node(label,parent);var image=Background(r,Panel2);var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;var colors=b.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(.78f,.94f,1);colors.pressedColor=new Color(.65f,.8f,.85f);b.colors=colors;b.onClick.AddListener(()=>action());var t=Text(r,label,21,White);Stretch(t.rectTransform,5);t.alignment=TextAlignmentOptions.Center;t.enableAutoSizing=true;t.fontSizeMin=13;t.fontSizeMax=21;return b;}
        void Card(string title,string value,Color color){var r=Node(title,body);Background(r,Panel);Stack(r,4,12);var edge=Node("Accent",r);edge.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;edge.anchorMin=Vector2.zero;edge.anchorMax=new Vector2(0,1);edge.pivot=new Vector2(0,.5f);edge.anchoredPosition=Vector2.zero;edge.sizeDelta=new Vector2(3,0);Background(edge,color).raycastTarget=false;Text(r,title,19,Muted,27);var t=Text(r,value,26,color);t.alignment=TextAlignmentOptions.TopLeft;}
        void ProgressGauge(){var track=Node("Campaign gauge",body);Height(track,12);Background(track,Panel2);var fill=Node("Completed fill",track);fill.anchorMin=Vector2.zero;fill.anchorMax=new Vector2(ready?levels.Count/130f:0,1);fill.offsetMin=Vector2.zero;fill.offsetMax=Vector2.zero;Background(fill,Cyan).raycastTarget=false;}
        void ActionRow(string label,Action action,bool enabled=true){var b=MakeButton(body,label,action);Height((RectTransform)b.transform,52);b.interactable=enabled;}
        void Build(){
            if(!(transform is RectTransform)) {Debug.LogWarning("Spark Command Center: use a RectTransform with Canvas or disable generated interface.",this);return;}
            shell=Node("Spark Generated UI",transform);Stretch(shell);Background(shell,Ink);Stack(shell,8,14);
            headline=Text(shell,"SPARK // PLAYER COMMAND CENTER",30,Cyan,48);
            var brand=Text(shell,"SARABIX INTERACTIVE  /  BEYOND THE CIRCUIT  /  V3.3",16,Muted,25);brand.enableAutoSizing=true;brand.fontSizeMin=12;brand.fontSizeMax=16;
            var line=Node("Header accent",shell);Height(line,3);Background(line,Cyan).raycastTarget=false;var navRow=Node("Navigation",shell);Height(navRow,52);Row(navRow);nav=new Button[Tabs.Length];for(int i=0;i<Tabs.Length;i++){int captured=i;nav[i]=MakeButton(navRow,Tabs[i],()=>SelectTab(captured));}
            filterBar=Node("Search and paging",shell);Height(filterBar,52);Row(filterBar);var inputRect=Node("Search",filterBar);inputRect.gameObject.AddComponent<LayoutElement>().flexibleWidth=3;var inputImage=Background(inputRect,Panel);search=inputRect.gameObject.AddComponent<TMP_InputField>();search.targetGraphic=inputImage;search.characterLimit=80;search.lineType=TMP_InputField.LineType.SingleLine;var view=Node("Text viewport",inputRect);Stretch(view,10);view.gameObject.AddComponent<RectMask2D>();var entry=Text(view,"",21,White);Stretch(entry.rectTransform);var hint=Text(view,"Search levels / awards",20,Muted);Stretch(hint.rectTransform);search.textViewport=view;search.textComponent=(TextMeshProUGUI)entry;search.placeholder=hint;search.onValueChanged.AddListener(SetSearch);MakeButton(filterBar,"PREV",PreviousPage);MakeButton(filterBar,"NEXT",NextPage);
            var frame=Node("Scroll frame",shell);frame.gameObject.AddComponent<LayoutElement>().flexibleHeight=1;Background(frame,Panel);scroll=frame.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;var viewport=Node("Viewport",frame);Stretch(viewport,4);viewport.gameObject.AddComponent<RectMask2D>();body=Node("Content",viewport);body.anchorMin=new Vector2(0,1);body.anchorMax=new Vector2(1,1);body.pivot=new Vector2(.5f,1);body.anchoredPosition=Vector2.zero;body.sizeDelta=Vector2.zero;Stack(body,8,8);body.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;scroll.viewport=viewport;scroll.content=body;
            footer=Text(shell,"DEVICE-LOCAL / NO COMPETITIVE SUBMISSION",17,Muted,42);footer.enableAutoSizing=true;footer.fontSizeMin=12;footer.fontSizeMax=17;built=true;ApplySafeArea();
        }
        void Render(bool resetScroll){
            if(!body)return;float old=scroll.verticalNormalizedPosition;for(int i=body.childCount-1;i>=0;i--){var child=body.GetChild(i);child.gameObject.SetActive(false);child.SetParent(null,false);Destroy(child.gameObject);}VisibleRows=0;
            for(int i=0;i<nav.Length;i++)((Image)nav[i].targetGraphic).color=i==tab?new Color32(41,99,120,255):Panel2;
            filterBar.gameObject.SetActive(tab==1||tab==2);headline.text="SPARK // "+Tabs[tab];footer.text="DEVICE-LOCAL / NATIVE UPLOAD, RESTORE & SCORES BLOCKED";
            if(tab==0){Card("ENGINEERING RANK / LOCAL DISPLAY ONLY",SparkCommandRules.Rank(ready?levels.Count:-1),Cyan);Card("CAMPAIGN",ready?levels.Count+" / 130 completed":"Native bridge unavailable",ready?Mint:Amber);ProgressGauge();Card("ACHIEVEMENTS",ready?unlocked.Count+" / 139 (138 locally eligible)":"Awaiting native evidence",Cyan);Card("ACCOUNT",IdentityText()+"\nNative progress is device-local and not account-verified.",White);Card("CERTIFICATION","Level 120 official certification: evidence required",Amber);ActionRow("Refresh display",RefreshView);}
            else if(tab==1){var matches=new List<int>();for(int i=1;i<=130;i++)if(SparkCommandRules.Matches(query,i.ToString(),LevelName(i),"level "+i.ToString("D3")))matches.Add(i);page=SparkCommandRules.ClampPage(page,matches.Count);Card("CAMPAIGN INDEX",matches.Count+" matches  /  page "+(page+1)+" of "+SparkCommandRules.Pages(matches.Count),Cyan);for(int i=page*SparkCommandRules.PageSize;i<Math.Min(matches.Count,(page+1)*SparkCommandRules.PageSize);i++){int n=matches[i];Card(n.ToString("D3")+"  /  "+LevelName(n),!ready?"UNKNOWN":levels.Contains(n)?"LOCAL COMPLETED":"NOT COMPLETED",ready&&levels.Contains(n)?Mint:Muted);VisibleRows++;}}
            else if(tab==2){var matches=new List<UniverseAchievement>();foreach(var a in catalog)if(SparkCommandRules.Matches(query,a.Id,a.Name,SparkCommandRules.AwardDescription(a)))matches.Add(a);page=SparkCommandRules.ClampPage(page,matches.Count);Card("AWARD CATALOG",matches.Count+" matches  /  page "+(page+1)+" of "+SparkCommandRules.Pages(matches.Count),Cyan);for(int i=page*SparkCommandRules.PageSize;i<Math.Min(matches.Count,(page+1)*SparkCommandRules.PageSize);i++){var a=matches[i];string state=SparkCommandRules.AwardState(ready,a.Id,unlocked);Card(a.Name,state+"\n"+SparkCommandRules.AwardDescription(a),state=="LOCAL UNLOCKED"?Mint:Muted);VisibleRows++;}ActionRow("Open Play Games achievements",OpenPlatformAwards,BrowseReady());}
            else if(tab==3){Card("COMPETITIVE RANKING","LOCKED / server verification required",Amber);foreach(var b in Boards)Card(b,"No verified score or ranking available",Muted);ActionRow("Browse platform leaderboards",OpenPlatformRanks,BrowseReady());}
            else if(tab==4){Card("VAULT STATUS",VaultText(),White);Card("LOCAL SNAPSHOTS / READ ONLY",archiveSummary,Muted);ActionRow("Inspect local snapshots",InspectLocalSnapshots,ready&&approvedMap);Card("CLOUD ACCESS","Native upload and restoration blocked. Staging adapter is not production cloud sync.",Amber);}
            else{Card("IDENTITY",IdentityText()+"\n"+PlatformText(),White);var core=SparkGlobalServicesManager.Instance;Card("GLOBAL SERVICES V1",core&&core.IsRunning?"Editor sandbox running / not live service proof":"Service manager not running",Muted);Card("NATIVE BRIDGE",bridge?bridge.Status:"Not assigned",ready?Mint:Amber);Card("CLOUD VAULT",VaultText(),White);Card("NOTIFICATIONS",notice,Muted);Card("PROTECTION","No login, purchases, ads, native save writes or competitive submissions initiated by this panel.",Amber);ActionRow("Refresh display",RefreshView);}
            Canvas.ForceUpdateCanvases();scroll.verticalNormalizedPosition=resetScroll?1:Mathf.Clamp01(old);
        }
    }
}
