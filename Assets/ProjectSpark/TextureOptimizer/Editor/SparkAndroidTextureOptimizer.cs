#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;

namespace ProjectSpark.TextureOptimizer.Editor
{
    // Editor-only; no runtime hooks, build hooks, package dependencies or source-image writes.
    public sealed class SparkAndroidTextureOptimizer : EditorWindow
    {
        const string Android = "Android";
        const int PageSize = 45;
        static readonly int[] Caps = {32,64,128,256,512,1024,2048,4096,8192,16384};
        static readonly string[] ScaleNames = {"Smart balanced", "25% - maximum", "50% - balanced", "75% - conservative", "100% - no resize"};
        static readonly string[] FormatNames = {"Preserve existing", "ASTC adaptive 4x4 / 6x6", "ASTC 4x4", "ASTC 6x6", "ASTC 8x8"};
        static readonly string[] FilterNames = {"All", "Eligible", "Selected", "Review only", "Protected", "Managed", "Conflicts"};
        static readonly Color Cyan = new Color(.22f,.85f,.94f);
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        static string Data => Path.Combine(Root,"SparkTextureOptimizerData");
        static string JournalDir => Path.Combine(Data,"Journal");
        static string ReportDir => Path.Combine(Data,"Reports");
        static string Stamp => DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);

        [Serializable] sealed class PlatformState
        {
            public bool overridden, crunch, alpha, ignore;
            public int cap, format, compression, quality, resize, fallback;
            public static PlatformState Read(TextureImporterPlatformSettings p) => new PlatformState {
                overridden=p.overridden, cap=p.maxTextureSize, format=(int)p.format,
                compression=(int)p.textureCompression, quality=p.compressionQuality,
                crunch=p.crunchedCompression, alpha=p.allowsAlphaSplitting,
                resize=(int)p.resizeAlgorithm, fallback=(int)p.androidETC2FallbackOverride,
                ignore=p.ignorePlatformSupport };
            public PlatformState Clone() => (PlatformState)MemberwiseClone();
            public TextureImporterPlatformSettings ToSettings() => new TextureImporterPlatformSettings {
                name=Android, overridden=overridden, maxTextureSize=cap,
                format=(TextureImporterFormat)format, textureCompression=(TextureImporterCompression)compression,
                compressionQuality=quality, crunchedCompression=crunch, allowsAlphaSplitting=alpha,
                resizeAlgorithm=(TextureResizeAlgorithm)resize,
                androidETC2FallbackOverride=(AndroidETC2FallbackOverride)fallback, ignorePlatformSupport=ignore };
            public bool Same(PlatformState other) => other!=null && overridden==other.overridden &&
                (!overridden || (cap==other.cap && format==other.format && compression==other.compression &&
                quality==other.quality && crunch==other.crunch && alpha==other.alpha && resize==other.resize &&
                fallback==other.fallback && ignore==other.ignore));
            public bool Exact(PlatformState other) => other!=null && JsonUtility.ToJson(this)==JsonUtility.ToJson(other);
        }
        [Serializable] sealed class Journal
        {
            public int schema=1;
            public string guid, originalPath, state, updatedUtc;
            public int width,height,baselineCap;
            public PlatformState original, originalEffective, defaultState, last, pendingBefore, pendingAfter;
        }
        enum Risk { Safe, Review, Protected }
        sealed class Item
        {
            public string path,guid,category,reason,error;
            public int width,height,currentCap,baselineCap,plannedCap,importWidth,importHeight;
            public long sourceBytes, sourceWriteTicks, estimatedBefore, estimatedAfter, observedMemory;
            public bool selected,managed,mips,conflict;
            public TextureImporterNPOTScale npot;
            public Risk risk;
            public PlatformState current, effective, defaults, proposed;
            public string Status => conflict ? "Conflict" : error!=null ? "Error" : risk==Risk.Protected ? "Protected" : managed ? "Managed" : risk==Risk.Review ? "Review" : "Ready";
            public bool Change => proposed!=null && !current.Same(proposed);
        }
        readonly List<Item> items=new List<Item>();
        readonly List<Item> visible=new List<Item>();
        readonly List<string> eventsLog=new List<string>();
        readonly List<string> scanPaths=new List<string>();
        List<Item> work=new List<Item>();
        List<string> restoreGuids=new List<string>();
        int scale, format, filter, page, cursor, success, failed, skipped, quality=50, floor=128, batch=1;
        bool allowReview, busy, cancel, scanned;
        string query="", extraProtection="", status="Ready. Scan to begin.", op="";
        Vector2 scroll;
        double nextTick;
        GUIStyle hero, small, tableText;

        [MenuItem("Project Spark/Optimization/Android Texture Optimizer AAA", priority=100)]
        public static void Open() { var w=GetWindow<SparkAndroidTextureOptimizer>(); w.titleContent=new GUIContent("SPARK Texture AAA"); w.minSize=new Vector2(850,550); w.Show(); }
        void OnEnable() { minSize=new Vector2(850,550); EditorApplication.update-=Tick; }
        void OnDisable() { EditorApplication.update-=Tick; busy=false; }
        void Styles() {
            if(hero!=null) return;
            hero=new GUIStyle(EditorStyles.boldLabel){fontSize=21,normal={textColor=Cyan}};
            small=new GUIStyle(EditorStyles.miniLabel){wordWrap=true};
            tableText=new GUIStyle(EditorStyles.label){clipping=TextClipping.Clip};
        }
        void OnGUI() {
            Styles();
            var banner=GUILayoutUtility.GetRect(1,64,GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(banner,new Color(.055f,.10f,.15f));
            GUI.Label(new Rect(banner.x+15,banner.y+6,banner.width-25,28),"SPARK / ANDROID TEXTURE OPTIMIZER",hero);
            GUI.Label(new Rect(banner.x+16,banner.y+35,banner.width-25,20),"AAA V1.0   |   ANDROID ONLY   |   PNG   |   RECOVERY JOURNAL",new GUIStyle(EditorStyles.miniBoldLabel){normal={textColor=Color.white}});
            EditorGUILayout.HelpBox("Preview first. Only Android platform importer settings are changed. Original PNGs and other platform settings are not edited. Review visual quality before release; this does not estimate AAB size.",MessageType.Info);
            using(new EditorGUI.DisabledScope(busy)) {
                EditorGUILayout.BeginHorizontal();
                if(GUILayout.Button("1  SCAN ALL PNG",GUILayout.Height(30))) StartScan();
                if(GUILayout.Button("2  SELECT SAFE",GUILayout.Height(30))) SelectSafe();
                using(new EditorGUI.DisabledScope(!scanned)) if(GUILayout.Button("3  APPLY SELECTED",GUILayout.Height(30))) StartApply();
                if(GUILayout.Button("RESTORE ALL MANAGED",GUILayout.Height(30))) StartRestore();
                EditorGUILayout.EndHorizontal();
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.BeginHorizontal();
                scale=EditorGUILayout.Popup(scale,ScaleNames,GUILayout.MinWidth(140));
                format=EditorGUILayout.Popup(format,FormatNames,GUILayout.MinWidth(170));
                floor=EditorGUILayout.IntPopup(floor,new[]{"Floor 32","Floor 64","Floor 128","Floor 256","Floor 512"},new[]{32,64,128,256,512},GUILayout.Width(105));
                quality=EditorGUILayout.IntPopup(quality,new[]{"Fast","Normal","Best"},new[]{0,50,100},GUILayout.Width(85));
                batch=EditorGUILayout.IntPopup(batch,new[]{"1 / tick","2 / tick","4 / tick"},new[]{1,2,4},GUILayout.Width(95));
                EditorGUILayout.EndHorizontal();
                allowReview=EditorGUILayout.ToggleLeft("Allow individual selection of reviewed UI, sprites, normal maps and hero assets (never auto-selected)",allowReview);
                extraProtection=EditorGUILayout.TextField("Extra protection (semicolon-separated path terms)",extraProtection);
                if(EditorGUI.EndChangeCheck()) { // fresh scan for changes to scope; plans are never silently reused
                    if(items.Count>0) Replan();
                }
                EditorGUILayout.BeginHorizontal();
                if(GUILayout.Button("Export CSV")) Export();
                if(GUILayout.Button("Measure selected (Android active)")) StartMeasure();
                if(GUILayout.Button("Open reports / recovery")) { Directory.CreateDirectory(Data); EditorUtility.RevealInFinder(Data); }
                if(GUILayout.Button("Planner self-test")) SelfTest();
                EditorGUILayout.EndHorizontal();
            }
            if(format!=0)EditorGUILayout.HelpBox("ASTC requires compatible devices or a tested fallback. Explicit format changes can increase size for some existing textures; preview and test representative devices.",MessageType.Warning);
            DrawStats();
            if(busy) {
                int total=op=="Scan"?scanPaths.Count:op=="Restore"?restoreGuids.Count:work.Count;
                Rect p=GUILayoutUtility.GetRect(1,22,GUILayout.ExpandWidth(true));
                EditorGUI.ProgressBar(p,total==0?0f:(float)cursor/total,op+"  "+cursor+" / "+total+"   |   "+success+" OK   "+failed+" errors   "+skipped+" skipped");
                if(GUILayout.Button(cancel?"Stopping after current item...":"Cancel after current item")) cancel=true;
            }
            EditorGUILayout.LabelField(status,small);
            using(new EditorGUI.DisabledScope(busy)) {
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.BeginHorizontal();
                query=EditorGUILayout.TextField(query, GUILayout.MinWidth(200));
                filter=EditorGUILayout.Popup(filter,FilterNames,GUILayout.Width(110));
                if(GUILayout.Button("Largest first",GUILayout.Width(105))) { items.Sort((a,b)=>b.estimatedBefore.CompareTo(a.estimatedBefore)); RefreshVisible(); }
                if(GUILayout.Button("Select filtered",GUILayout.Width(110))) { foreach(var x in visible) if(x.risk==Risk.Safe && Eligible(x)) x.selected=true; }
                if(GUILayout.Button("Clear selection",GUILayout.Width(105))) foreach(var x in items)x.selected=false;
                EditorGUILayout.EndHorizontal();
                if(EditorGUI.EndChangeCheck()) {page=0;RefreshVisible();}
                DrawTable();
            }
            EditorGUILayout.LabelField("Recovery: one durable journal per asset GUID. External changes cause conflict skips. Re-run project certification after import changes.",small);
        }
        void DrawStats() {
            int selected=0, protectedCount=0, review=0, managed=0; long before=0,after=0,source=0;
            foreach(var x in items) { source+=x.sourceBytes; if(x.risk==Risk.Protected)protectedCount++; if(x.risk==Risk.Review)review++; if(x.managed)managed++; if(x.selected&&Eligible(x)){selected++;before+=x.estimatedBefore;after+=x.estimatedAfter;} }
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            Stat("PNG SCANNED",items.Count.ToString()); Stat("SELECTED",selected.ToString()); Stat("PROTECTED / REVIEW",protectedCount+" / "+review); Stat("MANAGED",managed.ToString()); Stat("RGBA32 EST. SAVED",MiB(Math.Max(0,before-after))); Stat("PNG SOURCE TOTAL",MiB(source));
            EditorGUILayout.EndHorizontal();
        }
        void Stat(string label,string value) { EditorGUILayout.BeginVertical(GUILayout.MinWidth(90)); EditorGUILayout.LabelField(label,EditorStyles.miniLabel); EditorGUILayout.LabelField(value,EditorStyles.boldLabel); EditorGUILayout.EndVertical(); }
        void DrawTable() {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("Use",GUILayout.Width(30)); GUILayout.Label("Texture / category"); GUILayout.Label("Source",GUILayout.Width(88)); GUILayout.Label("Current > target",GUILayout.Width(125)); GUILayout.Label("PNG MiB",GUILayout.Width(75)); GUILayout.Label("Status",GUILayout.Width(84)); GUILayout.Label("",GUILayout.Width(40)); EditorGUILayout.EndHorizontal();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            int start=page*PageSize, end=Math.Min(start+PageSize,visible.Count);
            for(int i=start;i<end;i++) {
                var x=visible[i];
                EditorGUILayout.BeginHorizontal(i%2==0?EditorStyles.helpBox:GUIStyle.none);
                using(new EditorGUI.DisabledScope(!Eligible(x))) x.selected=GUILayout.Toggle(x.selected,GUIContent.none,GUILayout.Width(30));
                EditorGUILayout.BeginVertical();
                GUILayout.Label(new GUIContent(Path.GetFileName(x.path),x.path),tableText);
                GUILayout.Label(new GUIContent(x.category+" / "+x.reason,x.error??x.path),EditorStyles.miniLabel);
                EditorGUILayout.EndVertical();
                GUILayout.Label(x.width+"x"+x.height,GUILayout.Width(88));
                GUILayout.Label(x.currentCap+" > "+x.plannedCap,GUILayout.Width(125));
                GUILayout.Label((x.sourceBytes/1048576d).ToString("0.00"),GUILayout.Width(75));
                GUILayout.Label(x.Status,GUILayout.Width(84));
                if(GUILayout.Button("Ping",GUILayout.Width(40))) EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(x.path));
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.BeginHorizontal();
            using(new EditorGUI.DisabledScope(page<=0)) if(GUILayout.Button("Previous")){page--;scroll=Vector2.zero;}
            GUILayout.FlexibleSpace(); GUILayout.Label(visible.Count+" matches  |  Page "+(page+1)+" / "+Math.Max(1,(visible.Count+PageSize-1)/PageSize)); GUILayout.FlexibleSpace();
            using(new EditorGUI.DisabledScope(end>=visible.Count)) if(GUILayout.Button("Next")){page++;scroll=Vector2.zero;}
            EditorGUILayout.EndHorizontal();
        }
        static string MiB(long b)=>(b/1048576d).ToString("N1",CultureInfo.InvariantCulture)+" MiB";
        static bool Has(string value,params string[] terms) {foreach(string t in terms) if(value.IndexOf(t,StringComparison.OrdinalIgnoreCase)>=0)return true;return false;}
        static bool InScope(string p)=>p.StartsWith("Assets/",StringComparison.Ordinal)&&p.EndsWith(".png",StringComparison.OrdinalIgnoreCase);
        static bool CanRun()=>!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&!BuildPipeline.isBuildingPlayer;
        bool CheckRun(){if(CanRun())return true;status="Wait for imports/compilation, exit Play Mode and finish any build.";return false;}
        void Begin(string name) {op=name;busy=true;cancel=false;cursor=success=failed=skipped=0;eventsLog.Clear();nextTick=0;status=name+" in progress...";EditorApplication.update-=Tick;EditorApplication.update+=Tick;}
        void StartScan() {
            if(!CheckRun())return; items.Clear();visible.Clear();scanPaths.Clear();page=0;scanned=false;
            foreach(string path in AssetDatabase.GetAllAssetPaths()) if(InScope(path)) scanPaths.Add(path);
            Begin("Scan");
        }
        void StartApply() {
            if(!CheckRun())return;work.Clear();foreach(var x in items)if(x.selected&&Eligible(x))work.Add(x);
            if(work.Count==0){status="No eligible textures selected.";return;}
            if(EditorUtility.DisplayDialog("Apply Android overrides", "Apply to "+work.Count+" selected PNGs? One recovery record is saved before each change. Source files and Windows settings are not changed. Review assets visually and refresh release certification afterwards.","Apply Android only","Cancel"))Begin("Apply");
        }
        void StartRestore() {
            if(!CheckRun())return;restoreGuids.Clear();if(Directory.Exists(JournalDir))foreach(string p in Directory.GetFiles(JournalDir,"*.json"))restoreGuids.Add(Path.GetFileNameWithoutExtension(p));
            if(restoreGuids.Count==0){status="No recovery records.";return;}
            if(EditorUtility.DisplayDialog("Restore Android settings","Restore original Android settings for managed textures. Records with external changes are skipped. Other platform settings are not changed.","Restore","Cancel"))Begin("Restore");
        }
        void StartMeasure(){if(!CheckRun())return;if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android){status="Switch to Android to measure actual imported dimensions and Editor memory.";return;} work.Clear();foreach(var x in items)if(x.selected)work.Add(x);if(work.Count==0){status="Select textures to measure.";return;}if(EditorUtility.DisplayDialog("Measure Editor texture objects","Load selected Android-imported texture objects one at a time. Report observed dimensions and Editor profiler memory (not bundle bytes). This can temporarily increase Editor RAM.","Measure","Cancel"))Begin("Measure");}
        void Tick() {
            if(!busy){EditorApplication.update-=Tick;return;}
            if(cancel||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||BuildPipeline.isBuildingPlayer){cancel=true;Finish("Stopped");return;}
            if(EditorApplication.isUpdating||EditorApplication.timeSinceStartup<nextTick)return;
            int count=op=="Scan"?scanPaths.Count:op=="Restore"?restoreGuids.Count:work.Count;
            int limit=op=="Scan"?35:op=="Measure"?1:batch;
            for(int n=0;n<limit&&cursor<count;n++,cursor++) {
                string key=op=="Scan"?scanPaths[cursor]:op=="Restore"?restoreGuids[cursor]:work[cursor].path;
                try {
                    if(op=="Scan"){items.Add(Inspect(key));success++;}
                    else if(op=="Apply"){Apply(work[cursor]);success++;eventsLog.Add("APPLIED "+key);}
                    else if(op=="Restore"){if(Restore(key)){success++;eventsLog.Add("RESTORED "+key);}else skipped++;}
                    else {Measure(work[cursor]);success++;}
                } catch(Exception ex){failed++;eventsLog.Add("ERROR "+key+" | "+ex.Message);if(op=="Scan")items.Add(new Item{path=key,category="Scan error",reason="Not changed",risk=Risk.Protected,error=ex.Message}); if(op=="Apply"||op=="Restore"){cancel=true;cursor++;break;}}
            }
            nextTick=EditorApplication.timeSinceStartup+(op=="Scan"?.01:.08);Repaint();
            if(cursor>=count||cancel)Finish(cancel?"Stopped":"Completed");
        }
        void Finish(string result){EditorApplication.update-=Tick;busy=false;status=op+" "+result+" | "+success+" OK, "+failed+" errors, "+skipped+" skipped.";
            if(op=="Scan"){scanned=!cancel&&cursor>=scanPaths.Count; if(!scanned)status+=" Incomplete scan; rescan before applying.";else if(failed>0)status+=" Scan-error items are protected.";items.Sort((a,b)=>b.estimatedBefore.CompareTo(a.estimatedBefore));RefreshVisible();}
            else if(op=="Apply"||op=="Restore"){scanned=false;foreach(var x in items)x.selected=false;status+=" Rescan before another apply.";}
            try {Directory.CreateDirectory(ReportDir);File.WriteAllLines(Path.Combine(ReportDir,Stamp+"_"+op+".log"),new[]{status}); if(eventsLog.Count>0)File.WriteAllLines(Path.Combine(ReportDir,Stamp+"_"+op+"_details.log"),eventsLog);if(op=="Measure")Export();}catch(Exception ex){status+=" Report write failed: "+ex.Message;} Repaint();}
        Item Inspect(string path) {
            var t=AssetImporter.GetAtPath(path) as TextureImporter;if(t==null)throw new InvalidOperationException("No TextureImporter");
            var file=new FileInfo(Path.Combine(Root,path));
            var x=new Item{path=path,guid=AssetDatabase.AssetPathToGUID(path),sourceBytes=file.Length,sourceWriteTicks=file.LastWriteTimeUtc.Ticks,mips=t.mipmapEnabled,npot=t.npotScale};
            t.GetSourceTextureWidthAndHeight(out x.width,out x.height);
            if(x.width<=0||x.height<=0||string.IsNullOrEmpty(x.guid))throw new InvalidOperationException("Invalid source dimensions or GUID");
            x.current=PlatformState.Read(t.GetPlatformTextureSettings(Android));x.defaults=PlatformState.Read(t.GetDefaultPlatformTextureSettings());x.effective=x.current.overridden?x.current:x.defaults;
            x.currentCap=x.effective.cap;x.baselineCap=x.currentCap;
            var j=ReadJournal(x.guid);
            if(j!=null){x.managed=j.state!="Restored";x.baselineCap=j.baselineCap;if(j.width!=x.width||j.height!=x.height||!j.defaultState.Exact(x.defaults)||(j.state!="Applied"&&j.state!="Restored")||!j.last.Same(x.current))x.conflict=true;}
            Classify(x,t); Plan(x);return x;
        }
        void Classify(Item x,TextureImporter t) {
            string p=x.path; x.risk=Risk.Safe;x.category="General / environment";x.reason="Eligible";
            // Unknown ownership and non-color/data types are excluded by default.
            if(!p.StartsWith("Assets/My_Assets/",StringComparison.OrdinalIgnoreCase)&&!p.StartsWith("Assets/ProjectSpark/",StringComparison.OrdinalIgnoreCase)){Protect(x,"External / unknown ownership");return;}
            if(Has(p,"/Editor/","/Tests/","/Plugins/","/ThirdParty/","/Third Party/","/StreamingAssets/","/Gizmos/","/_Recovery/","/AddressableAssetsData/","/Firebase/","GoogleMobileAds","GooglePlayGames","/TextMesh Pro/","/TMP/","/Fonts/","fontatlas","sdfatlas","lightmap","shadowmask","lookup","/lut/","colormap","heightmap","data_texture","datatexture","/Data/","/Masks/","_mask","_orm","_metallic","_roughness","_occlusion","/TextureAtlases/","/SpriteAtlases/","/LUTs/","_lut","_sdf","_depth","_height","_idmap","/Fonts & Materials/")){Protect(x,"Data, tooling, plugin or atlas protection");return;}
            foreach(var token in extraProtection.Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries))if(token.Trim().Length>0&&Has(p,token.Trim())){Protect(x,"Custom exclusion");return;}
            if(t.textureShape!=TextureImporterShape.Texture2D||t.isReadable||t.vtOnly){Protect(x,"Non-2D, CPU-readable or virtual texture");return;}
            if(t.textureType!=TextureImporterType.Default&&t.textureType!=TextureImporterType.Sprite&&t.textureType!=TextureImporterType.NormalMap){Protect(x,"Special importer type: "+t.textureType);return;}
            if(t.textureType==TextureImporterType.Sprite&&t.spriteImportMode==SpriteImportMode.Multiple){Protect(x,"Multi-sprite sheet / atlas");return;}
            if(t.textureType==TextureImporterType.NormalMap||Has(p,"normalmap","_normal","normal2","_nrm")){Review(x,"Normal map","Surface fidelity");return;}
            if(Has(p,"FinalCharacter","FlyingRobo","/Character/","/Characters/","/Robot/","/Robots/","SparkRobot","/Hands/","/Visor/","/Face/","/Spark AI/","/SparkAI/","/SparkV5/")){Review(x,"Hero character","Character fidelity");return;}
            if(Has(p,"motherboard","multimeter","terminal","socket","/Labels/","/Instruments/","/Display/","screen","schematic","diagram","/PCB/","NexusMonitor","NexusBezel","Microfinish","HoloCore","/Voltage/","/Measurement/")){Review(x,"Scientific / monitor","Legibility and precision");return;}
            if(Has(p,"thumbnail","/Banners/","/Banner/","banner.png","levelbanner")){x.category="Level thumbnail";return;}
            if(t.textureType==TextureImporterType.Sprite||Has(p,"/UI/","/UIManager/","/Icons/","/HUD/","logo","/Sprites/","/Interface/","/Canvas/","/Buttons/","bezel","atlas")){Review(x,"UI / sprite","Check text, borders and atlas dependencies");return;}
            if(Has(p,"/Components/","/Electronic Components/","/Models/","/Textures/","/Levels/"))x.category="Component / environment";
            else if(!Has(p,"environment","background","/Work Shop/","/Workshop/"))Review(x,"Unclassified project texture","Review intended use");
        }
        static void Protect(Item x,string why){x.risk=Risk.Protected;x.category="Protected";x.reason=why;}
        static void Review(Item x,string cat,string why){x.risk=Risk.Review;x.category=cat;x.reason=why;}
        static int Npot(int n,TextureImporterNPOTScale s){if(s==TextureImporterNPOTScale.None)return n;int hi=Mathf.NextPowerOfTwo(n);int lo=Math.Max(1,hi/2);if(n==hi)return n;if(s==TextureImporterNPOTScale.ToLarger)return hi;if(s==TextureImporterNPOTScale.ToSmaller)return lo;return n-lo<hi-n?lo:hi;}
        static Vector2Int Dimensions(int w,int h,int cap,TextureImporterNPOTScale npot){w=Npot(w,npot);h=Npot(h,npot);double f=Math.Min(1d,(double)Math.Max(1,cap)/Math.Max(w,h));return new Vector2Int(Math.Max(1,(int)Math.Round(w*f)),Math.Max(1,(int)Math.Round(h*f)));}
        static int TargetCap(int w,int h,int baseline,int current,int pct,int min,TextureImporterNPOTScale npot){if(pct>=100)return current;var b=Dimensions(w,h,baseline,npot);var c=Dimensions(w,h,current,npot);int longest=Math.Max(b.x,b.y);double goal=Math.Max(min,longest*pct/100d);int target=Caps[0];foreach(int cap in Caps){if(cap>goal)break;target=cap;}target=Math.Max(min,target);target=Math.Min(current,target);return target>=Math.Max(c.x,c.y)?current:target;}
        static long Rgba(Vector2Int d,bool mips){long n=0;int w=d.x,h=d.y;while(true){n+=4L*w*h;if(!mips||(w==1&&h==1))return n;w=Math.Max(1,w/2);h=Math.Max(1,h/2);}}
        void Plan(Item x){if(x.current==null)return;int pct=scale==0?(x.category=="Level thumbnail"?50:x.risk==Risk.Review?75:25):scale==1?25:scale==2?50:scale==3?75:100;
            x.plannedCap=TargetCap(x.width,x.height,x.baselineCap,x.currentCap,pct,floor,x.npot);
            if(scale==0&&x.category=="Level thumbnail"&&Math.Max(Dimensions(x.width,x.height,x.currentCap,x.npot).x,Dimensions(x.width,x.height,x.currentCap,x.npot).y)>Math.Max(floor,512))x.plannedCap=Math.Min(x.plannedCap,Math.Max(floor,512));
            x.proposed=x.effective.Clone();x.proposed.overridden=true;x.proposed.cap=x.plannedCap;
            if(format!=0){x.proposed.format=(int)(format==2||format==1&&x.risk==Risk.Review?TextureImporterFormat.ASTC_4x4:format==4?TextureImporterFormat.ASTC_8x8:TextureImporterFormat.ASTC_6x6);x.proposed.crunch=false;x.proposed.alpha=false;x.proposed.ignore=false;x.proposed.quality=quality;}
            if(x.plannedCap==x.currentCap&&(format==0||x.proposed.format==x.effective.format&&x.proposed.quality==x.effective.quality&&!x.effective.crunch&&!x.effective.alpha))x.proposed=x.current.Clone();
            if(x.risk==Risk.Protected||x.conflict||x.error!=null){x.proposed=x.current.Clone();x.plannedCap=x.currentCap;}
            x.estimatedBefore=Rgba(Dimensions(x.width,x.height,x.currentCap,x.npot),x.mips);x.estimatedAfter=Rgba(Dimensions(x.width,x.height,x.plannedCap,x.npot),x.mips);
            if(!Eligible(x))x.selected=false;
        }
        bool Eligible(Item x)=>!x.conflict&&x.error==null&&x.risk!=Risk.Protected&&(x.risk!=Risk.Review||allowReview)&&x.Change;
        void Replan(){foreach(var x in items){if(x.current==null)continue;var t=AssetImporter.GetAtPath(x.path) as TextureImporter;if(t==null){x.conflict=true;x.selected=false;continue;}Classify(x,t);Plan(x);}RefreshVisible();}
        void SelectSafe(){foreach(var x in items)x.selected=x.risk==Risk.Safe&&Eligible(x);RefreshVisible();}
        void RefreshVisible(){visible.Clear();foreach(var x in items){if(!string.IsNullOrWhiteSpace(query)&&!Has(x.path,query)&&!Has(x.category,query))continue;if(filter==1&&!Eligible(x)||filter==2&&!x.selected||filter==3&&x.risk!=Risk.Review||filter==4&&x.risk!=Risk.Protected||filter==5&&!x.managed||filter==6&&!x.conflict)continue;visible.Add(x);}page=Math.Min(page,Math.Max(0,(visible.Count-1)/PageSize));}
        static string JournalPath(string guid)=>Path.Combine(JournalDir,guid+".json");
        static Journal ReadJournal(string guid){string p=JournalPath(guid);if(!File.Exists(p))return null;var j=JsonUtility.FromJson<Journal>(File.ReadAllText(p));if(j==null||j.schema!=1||j.guid!=guid||j.original==null||j.defaultState==null||j.last==null)throw new InvalidDataException("Invalid recovery record: "+p);return j;}
        static void WriteJournal(Journal j){Directory.CreateDirectory(JournalDir);j.updatedUtc=DateTime.UtcNow.ToString("O");string p=JournalPath(j.guid),temp=p+".tmp";byte[] bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(j,true));using(var s=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){s.Write(bytes,0,bytes.Length);s.Flush(true);}if(File.Exists(p))File.Replace(temp,p,p+".bak");else File.Move(temp,p);}
        static TextureImporter Resolve(string guid){string path=AssetDatabase.GUIDToAssetPath(guid);if(!InScope(path))throw new InvalidOperationException("Asset no longer an Assets PNG");var t=AssetImporter.GetAtPath(path) as TextureImporter;if(t==null)throw new InvalidOperationException("Missing importer");if(!AssetDatabase.IsOpenForEdit(path)||new FileInfo(Path.Combine(Root,path+".meta")).IsReadOnly)throw new IOException("Asset/meta is not editable");return t;}
        void Apply(Item preview){var t=Resolve(preview.guid);if(t.assetPath!=preview.path)throw new InvalidOperationException("Path changed; rescan");var live=Inspect(preview.path);if(!Eligible(live)||!live.current.Exact(preview.current)||!live.defaults.Exact(preview.defaults)||live.width!=preview.width||live.height!=preview.height||live.sourceBytes!=preview.sourceBytes||live.sourceWriteTicks!=preview.sourceWriteTicks||live.npot!=preview.npot||live.mips!=preview.mips||!live.proposed.Exact(preview.proposed))throw new InvalidOperationException("Preview changed; rescan");
            var j=ReadJournal(live.guid);if(j==null){j=new Journal{guid=live.guid,originalPath=live.path,width=live.width,height=live.height,baselineCap=live.baselineCap,original=live.current.Clone(),originalEffective=live.effective.Clone(),defaultState=live.defaults.Clone(),last=live.current.Clone()};Directory.CreateDirectory(JournalDir);string backup=Path.Combine(JournalDir,live.guid+".original.meta");if(!File.Exists(backup))File.Copy(Path.Combine(Root,live.path+".meta"),backup);}
            j.state="PendingApply";j.pendingBefore=live.current.Clone();j.pendingAfter=live.proposed.Clone();WriteJournal(j);
            t.SetPlatformTextureSettings(live.proposed.ToSettings());t.SaveAndReimport();
            t=Resolve(live.guid);var actual=PlatformState.Read(t.GetPlatformTextureSettings(Android));if(!actual.Same(live.proposed))throw new InvalidOperationException("Importer normalized or changed settings. Recovery record retained; inspect or restore.");
            if(!j.defaultState.Exact(PlatformState.Read(t.GetDefaultPlatformTextureSettings())))throw new InvalidOperationException("Default settings changed during import; inspect external importer hooks");
            j.last=actual;j.state="Applied";j.pendingBefore=j.pendingAfter=null;WriteJournal(j);preview.managed=true;
        }
        bool Restore(string guid){var j=ReadJournal(guid);if(j==null||j.state=="Restored")return false;var t=Resolve(guid);var current=PlatformState.Read(t.GetPlatformTextureSettings(Android));
            t.GetSourceTextureWidthAndHeight(out int rw,out int rh);if(rw!=j.width||rh!=j.height)throw new InvalidOperationException("Source dimensions changed; manual review required");
            if(!j.defaultState.Exact(PlatformState.Read(t.GetDefaultPlatformTextureSettings())))throw new InvalidOperationException("Default settings changed externally; manual review required");
            if(!current.Same(j.last)&&!current.Same(j.pendingBefore)&&!current.Same(j.pendingAfter)&&!current.Same(j.original))throw new InvalidOperationException("Android settings changed externally; manual review required");
            j.state="PendingRestore";j.pendingBefore=current;j.pendingAfter=j.original;WriteJournal(j);
            if(!current.Same(j.original)){if(j.original.overridden)t.SetPlatformTextureSettings(j.original.ToSettings());else t.ClearPlatformTextureSettings(Android);t.SaveAndReimport();}
            var actual=PlatformState.Read(Resolve(guid).GetPlatformTextureSettings(Android));if(!actual.Same(j.original))throw new InvalidOperationException("Restore readback mismatch; inspect journal");
            j.last=actual;j.state="Restored";j.pendingBefore=j.pendingAfter=null;WriteJournal(j);return true;
        }
        static void Measure(Item x){if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)throw new InvalidOperationException("Android no longer active");var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(x.path);if(tex==null)throw new InvalidOperationException("Texture object not available");x.importWidth=tex.width;x.importHeight=tex.height;x.observedMemory=Profiler.GetRuntimeMemorySizeLong(tex);}
        static string Csv(string s)=>"\""+(s??"").Replace("\"","\"\"")+"\"";
        void Export(){try{Directory.CreateDirectory(ReportDir);string p=Path.Combine(ReportDir,Stamp+"_PNG_Audit.csv");using(var w=new StreamWriter(p,false,new UTF8Encoding(true))){w.WriteLine("Asset,Category,Protection,Status,Selected,SourceWidth,SourceHeight,CurrentAndroidCap,TargetAndroidCap,SourcePNGBytes,CurrentRGBA32Estimate,TargetRGBA32Estimate,CurrentFormat,TargetFormat,ObservedImportedWidth,ObservedImportedHeight,ObservedEditorMemoryBytes,Reason");foreach(var x in items)w.WriteLine(string.Join(",",Csv(x.path),Csv(x.category),x.risk.ToString(),Csv(x.Status),x.selected.ToString(),x.width.ToString(),x.height.ToString(),x.currentCap.ToString(),x.plannedCap.ToString(),x.sourceBytes.ToString(),x.estimatedBefore.ToString(),x.estimatedAfter.ToString(),Csv(x.effective==null?"":((TextureImporterFormat)x.effective.format).ToString()),Csv(x.proposed==null?"":((TextureImporterFormat)x.proposed.format).ToString()),x.importWidth.ToString(),x.importHeight.ToString(),x.observedMemory.ToString(),Csv(x.error??x.reason)));}status="CSV saved: "+p; }catch(Exception ex){status="CSV failed: "+ex.Message;}}
        static void SelfTest(){int n=0;Action<bool,string> check=(ok,label)=>{if(!ok)throw new Exception("FAIL: "+label);n++;};try{check(TargetCap(4096,4096,4096,4096,25,128,TextureImporterNPOTScale.None)==1024,"25 percent");check(TargetCap(4096,4096,4096,1024,25,128,TextureImporterNPOTScale.None)==1024,"Idempotent");check(TargetCap(4096,4096,4096,1024,50,128,TextureImporterNPOTScale.None)==1024,"No upscale");check(TargetCap(64,64,2048,2048,25,128,TextureImporterNPOTScale.None)==2048,"Small source unchanged");check(TargetCap(4096,1024,4096,4096,100,128,TextureImporterNPOTScale.None)==4096,"100 percent");check(Dimensions(4096,1024,1024,TextureImporterNPOTScale.None)==new Vector2Int(1024,256),"Aspect");check(Rgba(new Vector2Int(4,4),true)==84,"Mip sum");var a=new PlatformState{overridden=true,cap=1024};check(a.Same(a.Clone()),"Snapshot");var b=a.Clone();b.cap=512;check(!a.Same(b),"Drift");EditorUtility.DisplayDialog("Planner self-test",n+" / "+n+" pure planner checks passed. This is not an Android or importer integration test.","OK");}catch(Exception ex){EditorUtility.DisplayDialog("Planner self-test failed",ex.Message,"OK");}}
    }
}
#endif
