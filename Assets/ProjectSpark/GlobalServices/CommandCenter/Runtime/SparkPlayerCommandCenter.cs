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
        [SerializeField] SparkCommandTheme theme=SparkCommandTheme.Blue;
        [SerializeField] bool reducedMotion=false;
        [SerializeField] Material optionalArtworkMaterial;
        static readonly Color Ink=new Color32(7,16,24,255), Panel=new Color32(13,29,40,255), Panel2=new Color32(21,43,56,255), Muted=new Color32(160,189,205,255), White=new Color32(235,246,252,255), Amber=new Color32(232,190,119,255), Mint=new Color32(117,226,179,255);
        Color Cyan=>SparkCommandVisualRules.Accent(theme);
        static readonly string[] Tabs={"PROFILE","CAMPAIGN","AWARDS","RANKS","VAULT","SYSTEM"};
        static readonly string[] Boards={"Global Engineer / verified campaign score","Circuit Master / circuit accuracy","Speed Engineer / validated time","Precision Expert / measurement precision","Motherboard Expert / verified performance","Independent Engineer / independent performance","Weekly Challenge / verified event score"};
        List<UniverseAchievement> catalog;
        HashSet<string> unlocked=new HashSet<string>(StringComparer.Ordinal);
        HashSet<int> levels=new HashSet<int>();
        Dictionary<int,string> names=new Dictionary<int,string>();
        RectTransform shell, body, filterBar, navRow, scrollFrame;
        LayoutElement navSize;
        SparkCommandArt[] navArt;
        TMP_Text[] navLabels;
        Coroutine transition;
        CanvasGroup contentFade;
        int navColumns;
        float layoutWidth=-1;
        public float NavigationHeight => navRow ? navRow.rect.height : 0;
        public float ContentHeight => scrollFrame ? scrollFrame.rect.height : 0;
        public float ShellHeight => shell ? shell.rect.height : 0;
        public int NavigationColumns => navColumns;
        public string VisualTheme => theme.ToString();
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
        private const int MaxRetainedCards=32;
        private sealed class CardView
        {
            internal RectTransform Root;
            internal Image Edge;
            internal SparkCommandArt Frame,Icon;
            internal TMP_Text Title,Value;
        }
        private readonly List<CardView> cardPool=new List<CardView>(MaxRetainedCards);
        private readonly HashSet<Transform> pooledRoots=new HashSet<Transform>();
        private int usedCards;
#if UNITY_EDITOR
        [UnityEditor.MenuItem("Project Spark/Adaptive Runtime/V4 - Check Open Command Center Pool")]
        private static void CheckCommandPool()
        {
            var panel=FindFirstObjectByType<SparkPlayerCommandCenter>();
            if(!Application.isPlaying || !panel || !panel.isActiveAndEnabled || !panel.built)
            {Debug.LogWarning("[Spark Adaptive V4] Open the native Player Command Center first.");return;}
            panel.Render(false);
            int created=panel.CardCreationCount,reused=panel.CardReuseCount;
            panel.Render(false);
            bool ok=panel.cardPool.Count<=MaxRetainedCards && panel.CardCreationCount==created &&
                panel.CardReuseCount>reused;
            if(ok)Debug.Log("[Spark Adaptive V4] PASS: native card pool reused; no new cards on repeated render.");
            else Debug.LogWarning("[Spark Adaptive V4] REVIEW: current page exceeded pool or no cards were visible.");
        }
#endif
        public int RetainedCardCount=>cardPool.Count;
        public int CardReuseCount{get;private set;}
        public int CardCreationCount{get;private set;}
        public void Bind(SparkNativeProgressionBridge native, SparkIdentityManager account, SparkCloudVault localVault, SparkNativeCampaignMap map, SparkUniverseSettings settings)
        { bridge=native;identity=account;vault=localVault;approvedMap=map;universe=settings;archiveSummary="Select Inspect local snapshots to read backup summaries."; key=null; if(isActiveAndEnabled && Application.isPlaying) Refresh(); }
        void OnEnable(){ if(Application.isPlaying){ if(catalog==null)catalog=UniverseRules.Catalog(); if(generateInterface&&!built)Build(); key=null;Refresh();ticker=StartCoroutine(Poll()); } }
        void OnDisable(){if(ticker!=null)StopCoroutine(ticker);ticker=null;if(transition!=null)StopCoroutine(transition);transition=null;if(contentFade)contentFade.alpha=1;}
        IEnumerator Poll(){var wait=new WaitForSecondsRealtime(.75f);while(true){yield return wait;Refresh();}}
        string IdentityText(){var id=identity?identity:SparkIdentityManager.Instance; if(!id)return "Identity service not started"; if(id.Busy)return "Account operation in progress"; if(!string.IsNullOrEmpty(id.CloudUid))return id.IsAnonymous?"Cloud guest session":"Cloud account session"; return "Offline guest / no cloud account";}
        string PlatformText(){var id=identity?identity:SparkIdentityManager.Instance;return id&&id.PlatformSignedIn?"Play Games signed in":"Play Games not signed in";}
        string VaultText()=>vault?vault.Status:"Vault component not assigned";
        bool BrowseReady()=>universe&&SparkUniversePlayGames.CanBrowse(universe);
        void Refresh(){
            ready=NativeReady; var id=IdentityText();var platform=PlatformText();var vaultState=VaultText();
            var done=ready?bridge.CopyCompleted():Array.Empty<int>();var awards=ready?bridge.CopyAchievementIds():Array.Empty<string>();
            var next=ready+"|"+string.Join(",",done)+"|"+string.Join(",",awards)+"|"+id+"|"+platform+"|"+vaultState+"|"+BrowseReady()+"|"+(bridge?bridge.Status:"");
            ApplySafeArea();LayoutNavigation();if(next==key)return;key=next;levels=new HashSet<int>(done);unlocked=new HashSet<string>(awards,StringComparer.Ordinal);
            names.Clear();if(ready&&approvedMap&&approvedMap.entries!=null&&approvedMap.approvedFingerprint==NativeProjectionRules.Fingerprint(approvedMap.campaignId,approvedMap.entries))foreach(var row in approvedMap.entries)if(row!=null)names[row.catalogLevel]=row.displayName;
            if(manualProgress)manualProgress.text=ready?levels.Count+" / 130":"Unavailable";
            if(manualAwards)manualAwards.text=ready?unlocked.Count+" / 139 (138 locally eligible)":"Unavailable";
            if(manualRank)manualRank.text=SparkCommandRules.Rank(ready?levels.Count:-1);
            if(manualIdentity)manualIdentity.text=id;if(manualVault)manualVault.text=vaultState;if(manualSecurity)manualSecurity.text="Native upload, restore and competitive submission: BLOCKED";
            if(built)Render(false);
        }
        public void RefreshView(){key=null;Refresh();}
        public void SelectTab(int value){if(value<0||value>=Tabs.Length)return;tab=value;page=0;query="";if(search)search.SetTextWithoutNotify("");if(built){Render(true);AnimateContent();}}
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
        LayoutElement Height(RectTransform r,float height){var e=r.gameObject.AddComponent<LayoutElement>();e.layoutPriority=10;e.minHeight=height;e.preferredHeight=height;e.flexibleHeight=0;return e;}
        SparkCommandArt Art(RectTransform parent,SparkCommandArtKind kind,Color color,int glyph=0){var r=Node("Holographic artwork",parent);Stretch(r);var a=r.gameObject.AddComponent<SparkCommandArt>();a.raycastTarget=false;a.Configure(kind,color,glyph);if(optionalArtworkMaterial)a.material=optionalArtworkMaterial;return a;}
        void AccentFrame(RectTransform parent,Color color){var a=Art(parent,SparkCommandArtKind.Frame,color);a.rectTransform.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;}
        void LayoutNavigation(){
            if(!navRow||nav==null||!shell)return;
            float width=shell.rect.width;if(width<=0)return;
            int columns=SparkCommandVisualRules.Columns(width);
            if(columns==navColumns&&Mathf.Abs(width-layoutWidth)<1f)return;
            navColumns=columns;layoutWidth=width;
            float h=SparkCommandVisualRules.NavigationHeight(columns);navSize.minHeight=h;navSize.preferredHeight=h;
            int rows=(Tabs.Length+columns-1)/columns;
            for(int i=0;i<nav.Length;i++){var r=(RectTransform)nav[i].transform;int col=i%columns,row=i/columns;r.anchorMin=new Vector2(col/(float)columns,1-(row+1)/(float)rows);r.anchorMax=new Vector2((col+1)/(float)columns,1-row/(float)rows);r.offsetMin=new Vector2(3,3);r.offsetMax=new Vector2(-3,-3);}
            LayoutRebuilder.MarkLayoutForRebuild(shell);
        }
        void AnimateContent(){if(!contentFade)return;if(transition!=null)StopCoroutine(transition);transition=null;contentFade.alpha=1;if(!reducedMotion&&isActiveAndEnabled)transition=StartCoroutine(FadeContent());}
        IEnumerator FadeContent(){float elapsed=0;contentFade.alpha=.58f;while(elapsed<.16f){elapsed+=Time.unscaledDeltaTime;contentFade.alpha=Mathf.Lerp(.58f,1,Mathf.Clamp01(elapsed/.16f));yield return null;}contentFade.alpha=1;transition=null;}
        public void SetTheme(SparkCommandTheme value){if(!Enum.IsDefined(typeof(SparkCommandTheme),value))return;theme=value;if(!built)return;foreach(var art in shell.GetComponentsInChildren<SparkCommandArt>(true))art.SetAccent(new Color(Cyan.r,Cyan.g,Cyan.b,art.color.a));headline.color=Cyan;var header=shell.Find("Header accent");if(header)header.GetComponent<Image>().color=Cyan;Render(false);}
        public void ToggleReducedMotion(){reducedMotion=!reducedMotion;if(transition!=null){StopCoroutine(transition);transition=null;}if(contentFade)contentFade.alpha=1;if(built)Render(false);}
        VerticalLayoutGroup Stack(RectTransform r,int spacing=8,int pad=0){var l=r.gameObject.AddComponent<VerticalLayoutGroup>();l.padding=new RectOffset(pad,pad,pad,pad);l.spacing=spacing;l.childControlHeight=true;l.childControlWidth=true;l.childForceExpandHeight=false;l.childForceExpandWidth=true;return l;}
        HorizontalLayoutGroup Row(RectTransform r,int spacing=6){var l=r.gameObject.AddComponent<HorizontalLayoutGroup>();l.spacing=spacing;l.childControlWidth=true;l.childControlHeight=true;l.childForceExpandWidth=true;l.childForceExpandHeight=true;return l;}
        TMP_Text Text(RectTransform parent,string value,float size,Color color,float height=0){var r=Node("Label",parent);var t=r.gameObject.AddComponent<TextMeshProUGUI>();if(font)t.font=font;t.text=value;t.fontSize=size;t.color=color;t.richText=false;t.raycastTarget=false;t.alignment=TextAlignmentOptions.MidlineLeft;t.enableWordWrapping=true;if(height>0)Height(r,height);return t;}
        Button MakeButton(RectTransform parent,string label,Action action){var r=Node(label,parent);var image=Background(r,Panel2);var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;var colors=b.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(.78f,.94f,1);colors.pressedColor=new Color(.65f,.8f,.85f);colors.selectedColor=Color.white;colors.disabledColor=new Color(.52f,.59f,.64f,.65f);colors.fadeDuration=.10f;b.colors=colors;b.onClick.AddListener(()=>action());var t=Text(r,label,21,White);Stretch(t.rectTransform,5);t.alignment=TextAlignmentOptions.Center;t.enableAutoSizing=true;t.fontSizeMin=13;t.fontSizeMax=21;return b;}
        CardView CreateCard(string title,Color color)
        {
            var r=Node(title,body);Background(r,Panel);Stack(r,5,12);
            var frame=Art(r,SparkCommandArtKind.Frame,new Color(Cyan.r,Cyan.g,Cyan.b,.44f));
            frame.rectTransform.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
            var edge=Node("Accent",r);edge.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;edge.anchorMin=Vector2.zero;edge.anchorMax=new Vector2(0,1);edge.pivot=new Vector2(0,.5f);edge.anchoredPosition=Vector2.zero;edge.sizeDelta=new Vector2(3,0);
            var edgeImage=Background(edge,color);edgeImage.raycastTarget=false;
            var heading=Node("Card heading",r);Height(heading,27);var symbol=Art(heading,SparkCommandArtKind.Icon,color,tab);symbol.rectTransform.anchorMin=new Vector2(0,0);symbol.rectTransform.anchorMax=new Vector2(0,1);symbol.rectTransform.pivot=new Vector2(0,.5f);symbol.rectTransform.anchoredPosition=Vector2.zero;symbol.rectTransform.sizeDelta=new Vector2(26,0);
            var label=Text(heading,"",17,Muted);Stretch(label.rectTransform);label.rectTransform.offsetMin=new Vector2(34,0);label.enableAutoSizing=true;label.fontSizeMin=12;label.fontSizeMax=17;label.enableWordWrapping=false;label.overflowMode=TextOverflowModes.Ellipsis;
            var t=Text(r,"",23,color);t.alignment=TextAlignmentOptions.TopLeft;
            CardCreationCount++;
            return new CardView{Root=r,Frame=frame,Icon=symbol,Edge=edgeImage,Title=label,Value=t};
        }
        void Card(string title,string value,Color color)
        {
            CardView view;
            int slot=usedCards++;
            if(slot<cardPool.Count && cardPool[slot].Root)
            {
                view=cardPool[slot];CardReuseCount++;
            }
            else
            {
                view=CreateCard(title,color);
                if(slot<MaxRetainedCards)
                {
                    if(slot<cardPool.Count){pooledRoots.Remove(cardPool[slot].Root);cardPool[slot]=view;}
                    else cardPool.Add(view);
                    pooledRoots.Add(view.Root);
                }
            }
            view.Root.name=title;view.Root.SetAsLastSibling();
            view.Frame.SetAccent(new Color(Cyan.r,Cyan.g,Cyan.b,.44f));
            view.Icon.Configure(SparkCommandArtKind.Icon,color,tab);
            if(optionalArtworkMaterial){view.Frame.material=optionalArtworkMaterial;view.Icon.material=optionalArtworkMaterial;}
            view.Edge.color=color;
            if(view.Title.text!=title)view.Title.text=title;
            if(view.Value.text!=value)view.Value.text=value;
            view.Value.color=color;
            if(!view.Root.gameObject.activeSelf)view.Root.gameObject.SetActive(true);
        }
        void ReleaseRenderedRows()
        {
            usedCards=0;
            for(int i=body.childCount-1;i>=0;i--)
            {
                var child=body.GetChild(i);
                child.gameObject.SetActive(false);
                // Only typed read-only cards are retained. Action controls are
                // destroyed normally so no stale click closure survives.
                if(pooledRoots.Contains(child))continue;
                child.SetParent(null,false);
                Destroy(child.gameObject);
            }
        }
        void ClearDormantCardText()
        {
            for(int i=usedCards;i<cardPool.Count;i++)
            {
                var view=cardPool[i];
                if(!view.Root)continue;
                view.Title.text="";view.Value.text="";
                view.Root.name="Pooled Command Card";
            }
        }
        void ProgressGauge(){var track=Node("Campaign gauge",body);Height(track,18);Background(track,Panel2);var fill=Node("Completed fill",track);fill.anchorMin=Vector2.zero;fill.anchorMax=new Vector2(ready?levels.Count/130f:0,1);fill.offsetMin=Vector2.zero;fill.offsetMax=Vector2.zero;Background(fill,Cyan).raycastTarget=false;AccentFrame(track,Cyan);}
        void Instrument(string title,string value,int glyph){var r=Node("Instrument",body);Height(r,142);Background(r,Panel);AccentFrame(r,Cyan);var art=Art(r,SparkCommandArtKind.Instrument,Cyan,glyph);art.rectTransform.anchorMin=new Vector2(0,0);art.rectTransform.anchorMax=new Vector2(.30f,1);art.rectTransform.offsetMin=new Vector2(6,4);art.rectTransform.offsetMax=new Vector2(-4,-4);var label=Text(r,title,17,Muted);label.rectTransform.anchorMin=new Vector2(.31f,.57f);label.rectTransform.anchorMax=new Vector2(1,.91f);label.rectTransform.offsetMin=Vector2.zero;label.rectTransform.offsetMax=new Vector2(-12,0);var status=Text(r,value,30,Cyan);status.rectTransform.anchorMin=new Vector2(.31f,.10f);status.rectTransform.anchorMax=new Vector2(1,.58f);status.rectTransform.offsetMin=Vector2.zero;status.rectTransform.offsetMax=new Vector2(-12,0);status.enableAutoSizing=true;status.fontSizeMin=16;status.fontSizeMax=30;}
        void ThemeControls(){Card("DISPLAY PREFERENCES","Session-only accent and motion settings. No player saves changed.",Muted);var r=Node("Theme choices",body);Height(r,42);Row(r,4);foreach(SparkCommandTheme value in Enum.GetValues(typeof(SparkCommandTheme))){var selected=value;var b=MakeButton(r,value.ToString(),()=>SetTheme(selected));((Image)b.targetGraphic).color=Color.Lerp(Panel2,SparkCommandVisualRules.Accent(value),.28f);b.interactable=value!=theme;}ActionRow(reducedMotion?"Motion: reduced (enable transitions)":"Motion: standard (reduce transitions)",ToggleReducedMotion);}
        void ActionRow(string label,Action action,bool enabled=true){var b=MakeButton(body,label,action);Height((RectTransform)b.transform,48);AccentFrame((RectTransform)b.transform,new Color(Cyan.r,Cyan.g,Cyan.b,.6f));b.interactable=enabled;}
        void Build(){
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var __sparkUiOmegaStart = System.Diagnostics.Stopwatch.GetTimestamp();
            UnityEngine.Debug.Log("[SparkUIOmega] BEGIN SparkUIOmega/SparkPlayerCommandCenter/Build");
            UnityEngine.Profiling.Profiler.BeginSample("SparkUIOmega/SparkPlayerCommandCenter/Build");
            try
            {
#endif

            if(!(transform is RectTransform)) {Debug.LogWarning("Spark Command Center: use a RectTransform with Canvas or disable generated interface.",this);return;}
            shell=Node("Spark Generated UI",transform);Stretch(shell);Background(shell,Ink);Stack(shell,7,12);
            var backdrop=Art(shell,SparkCommandArtKind.Grid,new Color(Cyan.r,Cyan.g,Cyan.b,.13f));backdrop.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
            headline=Text(shell,"SPARK // PLAYER COMMAND CENTER",30,Cyan,40);
            var brand=Text(shell,"SARABIX INTERACTIVE  /  BEYOND THE CIRCUIT  /  V3.3.1",15,Muted,22);brand.enableAutoSizing=true;brand.fontSizeMin=12;brand.fontSizeMax=16;
            var line=Node("Header accent",shell);Height(line,3);Background(line,Cyan).raycastTarget=false;navRow=Node("Navigation",shell);navSize=Height(navRow,72);nav=new Button[Tabs.Length];navArt=new SparkCommandArt[Tabs.Length];navLabels=new TMP_Text[Tabs.Length];for(int i=0;i<Tabs.Length;i++){int captured=i;nav[i]=MakeButton(navRow,Tabs[i],()=>SelectTab(captured));var r=(RectTransform)nav[i].transform;AccentFrame(r,new Color(Cyan.r,Cyan.g,Cyan.b,.42f));navLabels[i]=r.GetComponentInChildren<TMP_Text>();var label=navLabels[i];label.rectTransform.anchorMin=new Vector2(0,0);label.rectTransform.anchorMax=new Vector2(1,.43f);label.rectTransform.offsetMin=new Vector2(2,2);label.rectTransform.offsetMax=new Vector2(-2,0);label.fontSizeMin=10;label.fontSizeMax=16;label.enableWordWrapping=false;navArt[i]=Art(r,SparkCommandArtKind.Icon,Cyan,i);var icon=navArt[i].rectTransform;icon.anchorMin=new Vector2(.35f,.44f);icon.anchorMax=new Vector2(.65f,.94f);icon.offsetMin=Vector2.zero;icon.offsetMax=Vector2.zero;}
            filterBar=Node("Search and paging",shell);Height(filterBar,44);Row(filterBar);var inputRect=Node("Search",filterBar);inputRect.gameObject.AddComponent<LayoutElement>().flexibleWidth=3;var inputImage=Background(inputRect,Panel);search=inputRect.gameObject.AddComponent<TMP_InputField>();search.targetGraphic=inputImage;search.characterLimit=80;search.lineType=TMP_InputField.LineType.SingleLine;var view=Node("Text viewport",inputRect);Stretch(view,10);view.gameObject.AddComponent<RectMask2D>();var entry=Text(view,"",21,White);Stretch(entry.rectTransform);var hint=Text(view,"Search levels / awards",20,Muted);Stretch(hint.rectTransform);search.textViewport=view;search.textComponent=(TextMeshProUGUI)entry;search.placeholder=hint;search.onValueChanged.AddListener(SetSearch);MakeButton(filterBar,"PREV",PreviousPage);MakeButton(filterBar,"NEXT",NextPage);
            var frame=Node("Scroll frame",shell);scrollFrame=frame;var flex=frame.gameObject.AddComponent<LayoutElement>();flex.layoutPriority=10;flex.minHeight=0;flex.preferredHeight=0;flex.flexibleHeight=1;Background(frame,new Color32(9,22,31,230));AccentFrame(frame,new Color(Cyan.r,Cyan.g,Cyan.b,.36f));scroll=frame.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;var viewport=Node("Viewport",frame);Stretch(viewport,4);viewport.gameObject.AddComponent<RectMask2D>();body=Node("Content",viewport);body.anchorMin=new Vector2(0,1);body.anchorMax=new Vector2(1,1);body.pivot=new Vector2(.5f,1);body.anchoredPosition=Vector2.zero;body.sizeDelta=Vector2.zero;Stack(body,8,8);body.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;scroll.viewport=viewport;scroll.content=body;contentFade=body.gameObject.AddComponent<CanvasGroup>();
            footer=Text(shell,"DEVICE-LOCAL / NO COMPETITIVE SUBMISSION",15,Muted,28);footer.enableAutoSizing=true;footer.fontSizeMin=12;footer.fontSizeMax=17;built=true;ApplySafeArea();LayoutNavigation();
        
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            }
            finally
            {
                UnityEngine.Profiling.Profiler.EndSample();
                var __sparkUiOmegaMs = (System.Diagnostics.Stopwatch.GetTimestamp() - __sparkUiOmegaStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                UnityEngine.Debug.Log("[SparkUIOmega] END SparkUIOmega/SparkPlayerCommandCenter/Build elapsed_ms=" + __sparkUiOmegaMs.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            }
#endif
}
        void Render(bool resetScroll){
            if(!body)return;float old=scroll.verticalNormalizedPosition;ReleaseRenderedRows();VisibleRows=0;
            for(int i=0;i<nav.Length;i++){bool selected=i==tab;((Image)nav[i].targetGraphic).color=selected?Color.Lerp(Panel2,Cyan,.27f):Panel2;navArt[i].SetAccent(selected?Cyan:Muted);navLabels[i].color=selected?Cyan:White;}
            filterBar.gameObject.SetActive(tab==1||tab==2);headline.text="SPARK // "+Tabs[tab];footer.text="DEVICE-LOCAL / NATIVE UPLOAD, RESTORE & SCORES BLOCKED";
            if(tab==0){Instrument("ENGINEERING RANK / LOCAL DISPLAY ONLY",SparkCommandRules.Rank(ready?levels.Count:-1),0);Card("CAMPAIGN",ready?levels.Count+" / 130 completed":"Native bridge unavailable",ready?Mint:Amber);ProgressGauge();Card("ACHIEVEMENTS",ready?unlocked.Count+" / 139 (138 locally eligible)":"Awaiting native evidence",Cyan);Card("ACCOUNT",IdentityText()+"\nNative progress is device-local and not account-verified.",White);Card("CERTIFICATION","Level 120 official certification: evidence required",Amber);ActionRow("Refresh display",RefreshView);}
            else if(tab==1){var matches=new List<int>();for(int i=1;i<=130;i++)if(SparkCommandRules.Matches(query,i.ToString(),LevelName(i),"level "+i.ToString("D3")))matches.Add(i);page=SparkCommandRules.ClampPage(page,matches.Count);Card("CAMPAIGN INDEX",matches.Count+" matches  /  page "+(page+1)+" of "+SparkCommandRules.Pages(matches.Count),Cyan);for(int i=page*SparkCommandRules.PageSize;i<Math.Min(matches.Count,(page+1)*SparkCommandRules.PageSize);i++){int n=matches[i];Card(n.ToString("D3")+"  /  "+LevelName(n),!ready?"UNKNOWN":levels.Contains(n)?"LOCAL COMPLETED":"NOT COMPLETED",ready&&levels.Contains(n)?Mint:Muted);VisibleRows++;}}
            else if(tab==2){var matches=new List<UniverseAchievement>();foreach(var a in catalog)if(SparkCommandRules.Matches(query,a.Id,a.Name,SparkCommandRules.AwardDescription(a)))matches.Add(a);page=SparkCommandRules.ClampPage(page,matches.Count);Card("AWARD CATALOG",matches.Count+" matches  /  page "+(page+1)+" of "+SparkCommandRules.Pages(matches.Count),Cyan);for(int i=page*SparkCommandRules.PageSize;i<Math.Min(matches.Count,(page+1)*SparkCommandRules.PageSize);i++){var a=matches[i];string state=SparkCommandRules.AwardState(ready,a.Id,unlocked);Card(a.Name,state+"\n"+SparkCommandRules.AwardDescription(a),state=="LOCAL UNLOCKED"?Mint:Muted);VisibleRows++;}ActionRow("Open Play Games achievements",OpenPlatformAwards,BrowseReady());}
            else if(tab==3){Card("COMPETITIVE RANKING","LOCKED / server verification required",Amber);foreach(var b in Boards)Card(b,"No verified score or ranking available",Muted);ActionRow("Browse platform leaderboards",OpenPlatformRanks,BrowseReady());}
            else if(tab==4){Instrument("DATA VAULT / DEVICE LOCAL",vault?"LOCAL VAULT":"NOT CONNECTED",4);Card("VAULT STATUS",VaultText(),White);Card("LOCAL SNAPSHOTS / READ ONLY",archiveSummary,Muted);ActionRow("Inspect local snapshots",InspectLocalSnapshots,ready&&approvedMap);Card("CLOUD ACCESS","Native upload and restoration blocked. Staging adapter is not production cloud sync.",Amber);}
            else{Card("IDENTITY",IdentityText()+"\n"+PlatformText(),White);var core=SparkGlobalServicesManager.Instance;Card("GLOBAL SERVICES V1",core&&core.IsRunning?"Editor sandbox running / not live service proof":"Service manager not running",Muted);Card("NATIVE BRIDGE",bridge?bridge.Status:"Not assigned",ready?Mint:Amber);Card("CLOUD VAULT",VaultText(),White);Card("NOTIFICATIONS",notice,Muted);Card("PROTECTION","No login, purchases, ads, native save writes or competitive submissions initiated by this panel.",Amber);ActionRow("Refresh display",RefreshView);ThemeControls();}
            ClearDormantCardText();
            Canvas.ForceUpdateCanvases();LayoutNavigation();Canvas.ForceUpdateCanvases();scroll.verticalNormalizedPosition=resetScroll?1:Mathf.Clamp01(old);
        }
    }
}
