using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.UIManagement;
using UnityEngine.UI;

namespace ProjectSpark.AdaptiveUI
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(30000)]
    public sealed class SparkNativeWindowHost : MonoBehaviour
    {
        [SerializeField] Canvas overlay;
        [SerializeField] SparkNativeWindowSlot[] slots;
        [SerializeField] SparkNativeWindowRoute[] routes;
        [SerializeField] Button arrangeButton;
        [SerializeField] Text arrangeLabel;
        readonly List<Rect> occupied=new List<Rect>(40);
        SparkNativeWindowSlot selected;
        bool arranging;
        public bool Arranging=>arranging&&arrangeButton&&arrangeButton.gameObject.activeInHierarchy;
        public bool HasArrangeControl=>arrangeButton&&arrangeLabel;
        public bool IsSelected(SparkNativeWindowSlot slot)=>Arranging&&selected==slot;
        public void ConfigureArrange(Button button,Text label){arrangeButton=button;arrangeLabel=label;}
        public void ToggleArrange()
        {
            if(!ready||!arrangeButton||!arrangeButton.interactable||SparkNativeWindowBridge.IsGestureActive)return;
            arranging=!arranging;selected=null;
            if(arrangeLabel)arrangeLabel.text=arranging?"DONE":"ARRANGE UI";
        }
        internal void ToggleSelection(SparkNativeWindowSlot slot)
        {
            if(!Arranging||!slot||!slot.Bound||SparkNativeWindowBridge.IsGestureActive)return;
            selected=selected==slot?null:slot;
            if(selected)Promote(selected);
        }
        internal void Promote(SparkNativeWindowSlot slot)
        {if(slot)slot.transform.SetAsLastSibling();if(arrangeButton)arrangeButton.transform.SetAsLastSibling();}
        internal void Forget(SparkNativeWindowSlot slot){if(selected==slot)selected=null;}
        void UpdateArrangeControl()
        {
            if(!arrangeButton)return;
            bool available=SparkNativeWindowBridge.ModalAllows("",false)&&!AAAUI.VFX.SignalWireBuilder.AnyWireDrawing;
            if(!available){arranging=false;selected=null;}
            if(arrangeButton.gameObject.activeSelf!=available)arrangeButton.gameObject.SetActive(available);
            if(arrangeLabel)arrangeLabel.text=arranging?"DONE":"ARRANGE UI";
            if(!available||!Plane)return;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(Plane,Screen.safeArea.min,null,out var lo)||
               !RectTransformUtility.ScreenPointToLocalPointInRectangle(Plane,Screen.safeArea.max,null,out var hi))return;
            var r=(RectTransform)arrangeButton.transform;
            float w=hi.x-lo.x,h=hi.y-lo.y;
            float scale=Mathf.Min(1f,Mathf.Max(.05f,Mathf.Min(w/r.rect.width,h/r.rect.height)*.9f));
            r.localScale=new Vector3(scale,scale,1);
            var center=new Vector2((lo.x+hi.x)*.5f,lo.y+r.rect.height*scale*.5f+8);
            r.anchoredPosition=center;
            occupied.Add(new Rect(center-r.rect.size*scale*.5f,r.rect.size*scale));
        }
        internal Vector2 ReserveChrome(Vector2 wanted,Vector2 size,Vector2 lo,Vector2 hi,bool avoid)
        {
            Vector2 half=size*.5f;
            Vector2 Clamp(Vector2 x)=>new Vector2(Mathf.Clamp(x.x,lo.x+half.x,Mathf.Max(lo.x+half.x,hi.x-half.x)),
                Mathf.Clamp(x.y,lo.y+half.y,Mathf.Max(lo.y+half.y,hi.y-half.y)));
            Vector2 chosen=Clamp(wanted);Rect rect=new Rect(chosen-half,size);
            if(avoid)
            {
                for(int n=0;n<48;n++)
                {
                    int step=(n+1)/2;float sign=n%2==0?1f:-1f;
                    var candidate=Clamp(wanted+Vector2.up*(step*sign*(size.y+5)));
                    var test=new Rect(candidate-half,size);bool clear=true;
                    foreach(var used in occupied)if(test.Overlaps(used)){clear=false;break;}
                    if(clear){chosen=candidate;rect=test;break;}
                }
            }
            occupied.Add(rect);return chosen;
        }
        [SerializeField,Min(.25f)] float discoveryInterval=.8f;
        readonly List<GameObject> roots=new List<GameObject>(128);
        readonly Dictionary<string,GameObject> rootMap=new Dictionary<string,GameObject>(128);
        readonly Dictionary<SparkAdaptivePanel,int> suspendedV2=new Dictionary<SparkAdaptivePanel,int>();
        readonly HashSet<SparkAdaptivePanel> previouslyEnabled=new HashSet<SparkAdaptivePanel>();
        readonly Dictionary<string,string> status=new Dictionary<string,string>();
        float nextProbe,nextSave;
        bool ready,dirty;
        SparkUIManager manager;
        public int BoundCount {get;private set;}
        public int VisibleCount {get;private set;}
        public int OverflowCount {get;private set;}
        public IReadOnlyDictionary<string,string> Status=>status;
        public RectTransform Plane=>overlay?(RectTransform)overlay.transform:null;
        public SparkNativeWindowSlot[] Slots=>slots;
        public void Configure(Canvas canvas,SparkNativeWindowSlot[] pool,SparkNativeWindowRoute[] targets)
        {overlay=canvas;slots=pool;routes=targets;}
        void OnEnable()
        {
            if(!Application.isPlaying)return;
            if(GesturePilot.SparkGestureCohortConfig.LegacyRetired)
            {
                if(overlay && (overlay.transform==transform || overlay.transform.IsChildOf(transform)))overlay.enabled=false;
                if(arrangeButton && arrangeButton.transform.IsChildOf(transform))arrangeButton.gameObject.SetActive(false);
                if(slots!=null)foreach(var slot in slots)
                    if(slot && slot.transform!=transform && slot.transform.IsChildOf(transform))slot.gameObject.SetActive(false);
                enabled=false;
                return;
            }
            if(SparkNativeWindowBridge.Host&&SparkNativeWindowBridge.Host!=this)
            {Debug.LogWarning("[NativeWindow] Duplicate scene host disabled.",this);enabled=false;return;}
            if(!overlay||slots==null||slots.Length==0){Debug.LogError("[NativeWindow] Missing baked host/pool.",this);enabled=false;return;}
            SparkNativeWindowBridge.Host=this;ready=true;arranging=false;selected=null;
            if(!HasArrangeControl)Debug.LogWarning("[NativeWindow] V3.2 requires rebaking the host prefab to add ARRANGE UI.",this);
            foreach(var slot in slots)if(slot)slot.AttachHost(this);
            SceneManager.sceneLoaded+=OnSceneLoaded;SceneManager.sceneUnloaded+=OnSceneUnloaded;
            SparkNativeWindowBridge.Flush(this);nextProbe=Time.unscaledTime+.6f;
        }
        void OnSceneLoaded(Scene s,LoadSceneMode m){nextProbe=Time.unscaledTime+.4f;}
        void OnSceneUnloaded(Scene s){nextProbe=0;}
        void ManagerChanged(){nextProbe=Mathf.Min(nextProbe,Time.unscaledTime+.12f);}
        void OnDisable()
        {
            if(!ready)return;ready=false;arranging=false;selected=null;
            SceneManager.sceneLoaded-=OnSceneLoaded;SceneManager.sceneUnloaded-=OnSceneUnloaded;
            if(manager)manager.Changed-=ManagerChanged;
            foreach(var slot in slots)if(slot)slot.Unbind();
            if(SparkNativeWindowBridge.Host==this)SparkNativeWindowBridge.Host=null;
            Flush();status.Clear();
        }
        void OnApplicationPause(bool pause){if(pause&&slots!=null){foreach(var s in slots)if(s)s.CancelGesture();Flush();}}
        void OnApplicationFocus(bool focus){if(!focus&&slots!=null)foreach(var s in slots)if(s)s.CancelGesture();}
        void OnApplicationQuit(){Flush();}
        internal void MarkDirty(){dirty=true;}
        void Flush(){if(dirty){PlayerPrefs.Save();dirty=false;}}
        internal void SuspendLegacy(SparkAdaptivePanel p)
        {
            if(!p)return;
            if(suspendedV2.TryGetValue(p,out int n)){suspendedV2[p]=n+1;return;}
            suspendedV2[p]=1;if(p.enabled){previouslyEnabled.Add(p);p.enabled=false;}
        }
        internal void RestoreLegacy(SparkAdaptivePanel p)
        {
            if(!p)return;
            if(!suspendedV2.TryGetValue(p,out int n))return;
            if(n>1){suspendedV2[p]=n-1;return;}
            suspendedV2.Remove(p);if(previouslyEnabled.Remove(p))p.enabled=true;
        }
        public void Report(string key,string reason){status[key]=reason;}
        private void RefreshRootMap()
        {
            rootMap.Clear();
            for(int i=0;i<SceneManager.sceneCount;i++)
            {
                var scene=SceneManager.GetSceneAt(i);if(!scene.isLoaded)continue;
                roots.Clear();scene.GetRootGameObjects(roots);
                foreach(var go in roots)if(go)
                {
                    // Duplicate root names are ambiguous, never silently bind the wrong instance.
                    if(rootMap.ContainsKey(go.name))rootMap[go.name]=null;else rootMap.Add(go.name,go);
                }
            }
        }
        private RectTransform FindExact(string path)
        {
            if(string.IsNullOrEmpty(path))return null;
            int slash=path.IndexOf('/');
            string first=slash<0?path:path.Substring(0,slash);
            if(!rootMap.TryGetValue(first,out var go)||!go)return null;
            var t=slash<0?go.transform:go.transform.Find(path.Substring(slash+1));
            return t as RectTransform;
        }
        void Discover()
        {
            if(routes==null)return;
            OverflowCount=0;RefreshRootMap();SparkNativeWindowBridge.Flush(this);
            foreach(var route in routes)
            {
                if(route==null||string.IsNullOrWhiteSpace(route.key))continue;
                bool tracked=false;
                foreach(var slot in slots)if(slot&&slot.Bound&&slot.Key==route.key){tracked=true;break;}
                if(tracked)continue;
                var root=FindExact(route.path);
                if(!root){Report(route.key,"Waiting for native visual: "+route.path);continue;}
                TryRegister(new SparkNativeWindowBridge.Registration{root=root,key=route.key,label=route.label,nativeId=route.nativeId,mode=route.mode});
            }
            if(manager)
                foreach(var panel in manager.Panels)
                {
                    if(!panel||!(panel.transform is RectTransform visual)||(int)panel.Layer<(int)SparkUILayer.Main||(int)panel.Layer>(int)SparkUILayer.Popup||string.IsNullOrWhiteSpace(panel.Id))continue;
                    if(panel.name.IndexOf("registration",StringComparison.OrdinalIgnoreCase)>=0)continue;
                    bool tracked=false;foreach(var slot in slots)if(slot&&slot.Bound&&(slot.Root==visual||slot.Key=="native-"+panel.Id)){tracked=true;break;}
                    if(!tracked)TryRegister(new SparkNativeWindowBridge.Registration{root=visual,key="native-"+panel.Id,label=panel.name,nativeId=panel.Id});
                }
        }
        public bool HitChrome(Vector2 point)
        {if(!ready)return false;
            if(arrangeButton&&arrangeButton.gameObject.activeInHierarchy&&RectTransformUtility.RectangleContainsScreenPoint((RectTransform)arrangeButton.transform,point,null))return true;
            foreach(var s in slots)if(s&&s.HitChrome(point))return true;return false;}
        internal void ReleaseRoot(RectTransform root)
        {foreach(var slot in slots)if(slot&&slot.Bound&&slot.Root==root){slot.Unbind();return;}}
        internal bool TryRegister(SparkNativeWindowBridge.Registration r)
        {
            if(!ready||!r.root||SparkNativeWindowBridge.IsReleased(r.root))return false;
            foreach(var slot in slots)
                if(slot&&slot.Bound)
                {
                    if(slot.Root==r.root&&slot.Key==r.key)return true;
                    if(slot.Key==r.key){Report(r.key,"Duplicate live stable ID; use unique key.");return false;}
                    if(slot.Root&&(slot.Root==r.root||slot.Root.IsChildOf(r.root)||r.root.IsChildOf(slot.Root)))
                    {Report(r.key,"Related visual already managed: "+slot.Key);return false;}
                }
            string reason=SparkNativeWindowSlot.Validate(r.root);
            if(reason!=null){Report(r.key,reason);return false;}
            foreach(var slot in slots)
                if(slot&&!slot.Bound)
                {
                    try{if(slot.Bind(r)){Report(r.key,"Registered");return true;}}
                    catch(Exception ex){slot.Unbind();Report(r.key,"Binding failed: "+ex.Message);return false;}
                    // A carrier may have been destroyed with its native parent; try remaining baked slots. 
                }
            OverflowCount++;Report(r.key,"Pool full; bake more slots.");return false;
        }
        void LateUpdate()
        {
            if(!ready)return;
            var current=SparkUIManager.Instance;
            if(current!=manager){if(manager)manager.Changed-=ManagerChanged;manager=current;if(manager)manager.Changed+=ManagerChanged;nextProbe=0;}
            BoundCount=VisibleCount=0;occupied.Clear();UpdateArrangeControl();
            var first=selected;
            if(first&&first.Bound&&first.Root){first.Tick();}
            foreach(var slot in slots)if(slot)
            {
                if(slot.Bound&&!slot.Root){slot.Unbind();continue;}
                if(slot.Bound){if(slot!=first)slot.Tick();if(slot.Bound){BoundCount++;if(slot.ChromeVisible)VisibleCount++;}}
            }
            if(dirty&&!SparkNativeWindowBridge.IsGestureActive&&Time.unscaledTime>=nextSave){nextSave=Time.unscaledTime+2f;Flush();}
            if(Time.unscaledTime>=nextProbe&&!SparkNativeWindowBridge.IsGestureActive)
            {nextProbe=Time.unscaledTime+discoveryInterval;Discover();}
        }
    }
}
