using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ProjectSpark.Cameras;
using UnityEngine.EventSystems;

namespace ProjectSpark.Gameplay.Shelf
{
    // All visual objects are authored by the Editor baker. No runtime hierarchy creation.
    [DisallowMultipleComponent]
    public sealed class SparkDigitalShelfV3Panel : MonoBehaviour
    {
        [Serializable] public sealed class Card
        {
            public Button button;
            public Text title, subtitle;
            public Image icon;
        }
        [Header("Native authorities (scene instance overrides)")]
        [SerializeField] private SparkObjectShelf shelf;
        [SerializeField] private SparkManualShelfPlacement placement;
        [SerializeField] private SparkLevelShelfController levelShelf;
        [SerializeField] private ProjectSpark.Gameplay.SparkPurchasedComponentSpawner spawner;
        [SerializeField] private Button stockTab;
        [SerializeField] private Text stockTabLabel;
        [Header("Native monitor focus")]
        [SerializeField] private SparkGameCameraRig cameraRig;
        [Header("Baked transition")]
        [SerializeField] private CanvasGroup bodyGroup;
        [SerializeField] private RectTransform bodyRect;
        [SerializeField, Min(0f)] private float openSeconds=.28f, closeSeconds=.20f;
        [SerializeField, Min(0f)] private float slideDistance=110f;
        private Coroutine transition;
        private bool requestedOpen, subscribed;
        private Vector2 restingPosition;
        public void ConfigureTransition(SparkGameCameraRig rig, CanvasGroup group, RectTransform rect)
        { if(rig) cameraRig=rig; if(group) bodyGroup=group; if(rect) bodyRect=rect; }
        private bool MonitorFocused => cameraRig && cameraRig.ActiveWallDisplay;
        [Header("Baked view")]
        [SerializeField] private RectTransform safeArea;
        [SerializeField] private GameObject panel;
        [SerializeField] private Button launcher, close, category, previous, next, returnButton, worktop, cancel;
        [SerializeField] private InputField search;
        [SerializeField] private Text heading, categoryLabel, countLabel, status, detail, returnLabel, worktopLabel;
        [SerializeField] private Card[] cards;
        [Header("Optional: decoration only, never component or slot renderers")]
        [SerializeField] private bool hideShelfDecoration;
        [SerializeField] private Renderer[] decorativeShelfRenderers = Array.Empty<Renderer>();
        private readonly List<SparkShelfItem> items = new List<SparkShelfItem>(64);
        private readonly List<SparkShelfItem> nativeAllowed = new List<SparkShelfItem>(64);
        private bool inventoryLogged;
        private readonly List<SparkShelfSlot> slots = new List<SparkShelfSlot>(32);
        private readonly Dictionary<Renderer,bool> decorationStates = new Dictionary<Renderer,bool>();
        private readonly WaitForSecondsRealtime refreshDelay = new WaitForSecondsRealtime(.35f);
        private static readonly SparkShelfCategory[] Categories = (SparkShelfCategory[])Enum.GetValues(typeof(SparkShelfCategory));
        private SparkShelfItem chosen, ownedSelection;
        private readonly List<ProjectSpark.Gameplay.SparkEconomyCatalog.Item> stock = new List<ProjectSpark.Gameplay.SparkEconomyCatalog.Item>(64);
        private readonly HashSet<SparkShelfItem> beforeDelivery = new HashSet<SparkShelfItem>();
        private readonly Dictionary<string,SparkShelfCategory> stockCategories = new Dictionary<string,SparkShelfCategory>(StringComparer.Ordinal);
        private ProjectSpark.Gameplay.SparkEconomyCatalog cachedCatalog;
        private string chosenStockId;
        private bool stockMode, delivering;
        private ProjectSpark.Gameplay.SparkEconomyService Economy => ProjectSpark.Gameplay.SparkEconomyService.Instance;
        public bool StockAvailable => spawner && Economy && Economy.Catalog;
        public void ConfigureStock(ProjectSpark.Gameplay.SparkPurchasedComponentSpawner nativeSpawner, Button tab, Text tabLabel)
        { spawner=nativeSpawner; if(tab) stockTab=tab; if(tabLabel) stockTabLabel=tabLabel; }
        private void ToggleStock()
        { CancelOwned(); chosen=null; chosenStockId=null; choosingSlot=false; stockMode=!stockMode; categoryIndex=0;query="";search.SetTextWithoutNotify("");page=0; notice=stockMode?"Choose an owned component, then deliver it.":"Choose a laboratory component."; RefreshView(); }
        private SparkShelfCategory StockCategory(ProjectSpark.Gameplay.SparkEconomyCatalog.Item entry)
        {
            if(cachedCatalog!=Economy.Catalog){cachedCatalog=Economy.Catalog;stockCategories.Clear();}
            if(stockCategories.TryGetValue(entry.id,out var value)) return value;
            var native=entry.prefab?entry.prefab.GetComponentInChildren<SparkShelfItem>(true):null;
            value=native?native.Category:SparkShelfCategory.Other; stockCategories[entry.id]=value; return value;
        }
        private void DeliverStock()
        {
            if(delivering || !Ready || !StockAvailable || !stockMode || string.IsNullOrEmpty(chosenStockId)) return;
            string id=chosenStockId;
            if(Economy.GetItemCount(id)<=0){notice="No owned stock remaining.";chosenStockId=null;RefreshView();return;}
            delivering=true;
            try
            {
                beforeDelivery.Clear(); foreach(var item in shelf.RegisteredItems) if(item) beforeDelivery.Add(item);
                if(!spawner.TryPlaceOwnedItem(id)){notice="Delivery rejected by native stock or storage rules. Check free storage.";return;}
                // The existing spawner owns registration and stock consumption. Never debit or spawn here.
                SparkShelfItem added=null; int addedCount=0;
                foreach(var item in shelf.RegisteredItems) if(item&&!beforeDelivery.Contains(item)){added=item;addedCount++;}
                stockMode=false; chosenStockId=null; categoryIndex=0; query=""; search.SetTextWithoutNotify(""); page=0; chosen=null;
                if(addedCount==1 && added && ItemVisible(added) && added.IsInStorage && placement.SelectItem(added))
                { chosen=added; ownedSelection=added; choosingSlot=true; notice="Delivered. Select a compatible workstation."; }
                else notice="Delivered through native inventory. Select the component in the laboratory list.";
            }
            finally {beforeDelivery.Clear(); delivering=false;RefreshView();}
        }
        private int categoryIndex, page;
        private bool choosingSlot, wired;
        private Coroutine refresh;
        private Rect lastSafe;
        private Vector2Int lastSize;
        private string notice = "Choose a component to begin.";
        private string query = "";
        public bool IsOpen => requestedOpen && panel && panel.activeSelf;
        public bool ReferencesValid => shelf && placement && levelShelf && spawner && cameraRig && ViewValid;
        public bool ViewValid
        {
            get
            {
                if (!bodyGroup || !bodyRect || bodyRect.gameObject != panel || bodyGroup.gameObject != panel || !safeArea || !panel || !launcher || !close || !category || !previous || !next || !returnButton || !worktop || !cancel || !search || !heading || !categoryLabel || !countLabel || !status || !detail || !returnLabel || !worktopLabel || !stockTab || !stockTabLabel || cards == null || cards.Length != 6) return false;
                foreach (Card c in cards) if (c == null || !c.button || !c.title || !c.subtitle || !c.icon) return false;
                return true;
            }
        }
        public void ConfigureAuthorities(SparkObjectShelf s, SparkManualShelfPlacement p, SparkLevelShelfController l)
        { shelf = s; placement = p; levelShelf = l; }
        public void ConfigureView(RectTransform safe, GameObject body, Button openButton, Button closeButton, Button filter, Button prev, Button forward, Button ret, Button physical, Button back, InputField input, Text title, Text filterLabel, Text count, Text message, Text info, Text retLabel, Text physicalLabel, Card[] bakedCards)
        {
            safeArea=safe; panel=body; launcher=openButton; close=closeButton; category=filter; previous=prev; next=forward; returnButton=ret; worktop=physical; cancel=back; search=input; heading=title; categoryLabel=filterLabel; countLabel=count; status=message; detail=info; returnLabel=retLabel; worktopLabel=physicalLabel; cards=bakedCards;
        }
        private void Awake()
        {
            if (!ReferencesValid) { Debug.LogError("[SparkDigitalShelfV3] Missing baked references. Run scene binding validation.",this); if (launcher) launcher.interactable=false; if(panel) panel.SetActive(false); enabled=false; return; }
            launcher.onClick.AddListener(Toggle); close.onClick.AddListener(Close); category.onClick.AddListener(ChangeCategory);
            previous.onClick.AddListener(Previous); next.onClick.AddListener(Next); returnButton.onClick.AddListener(ReturnChosen); worktop.onClick.AddListener(Worktop); cancel.onClick.AddListener(Back);
            search.onValueChanged.AddListener(SearchChanged); stockTab.onClick.AddListener(ToggleStock);
            for (int i=0;i<cards.Length;i++) { int index=i; cards[i].button.onClick.AddListener(()=>ChooseCard(index)); }
            wired=true; restingPosition=bodyRect.anchoredPosition; requestedOpen=false; SetVisual(0f); panel.SetActive(false); ApplySafeArea();
        }
        private void OnEnable()
        {
            if (!wired) return;
            if(!subscribed)
            {
                cameraRig.WallDisplayChanged += OnMonitorChanged;
                placement.ItemPlaced += OnNativePlacement;
                subscribed=true;
            }
            ApplyDecoration(); OnMonitorChanged();
        }
        private void OnMonitorChanged()
        {
            if(!wired) return;
            if(MonitorFocused && IsOpen) Hide(false);
            SyncLauncher();
        }
        private void OnNativePlacement(SparkShelfItem item, SparkShelfSlot slot)
        {
            // Native manual event is raised after move acceptance, before movement completion.
            if(IsOpen && slot && slot.Kind==SparkShelfSlotKind.Workstation) Hide(true);
        }
        private void SyncLauncher()
        { if(wired && launcher) launcher.gameObject.SetActive(!MonitorFocused && isActiveAndEnabled); }
        private void Start() { if(wired) ApplySafeArea(); }
        private void OnRectTransformDimensionsChange() { if (wired) ApplySafeArea(); }
        private void ApplySafeArea()
        {
            if(!safeArea || Screen.width<=0 || Screen.height<=0) return;
            Rect r=Screen.safeArea; Vector2Int size=new Vector2Int(Screen.width,Screen.height);
            if(r==lastSafe && size==lastSize) return;
            lastSafe=r;lastSize=size;
            safeArea.anchorMin=new Vector2(r.xMin/size.x,r.yMin/size.y); safeArea.anchorMax=new Vector2(r.xMax/size.x,r.yMax/size.y);
            safeArea.offsetMin=Vector2.zero; safeArea.offsetMax=Vector2.zero;
            ReflowWindow();
        }
        // Floating window geometry is independent of the inventory and of the slide transition.
        // All coordinates are in the existing safe-area RectTransform, not screen pixels.
        private const float ActionOverhang=.12f, TopReserve=.065f, Margin=10f;
        private bool windowInitialized;
        private Vector2 windowArea, windowSize, targetSize, targetPosition;
        private Vector2 gestureStart, gesturePosition, gestureSize;
        private int windowPointer=int.MinValue;
        private bool resizing;
        private Coroutine windowMotion;
        private Vector2 WindowBounds => safeArea.rect.size;
        private Vector2 MaxWindowSize(Vector2 a)
        {
            float m=Mathf.Min(Margin,Mathf.Min(a.x,a.y)*.025f);
            return new Vector2(Mathf.Max(1,a.x-2*m),Mathf.Max(1,(a.y*(1-TopReserve)-2*m)/(1+ActionOverhang)));
        }
        private Vector2 MinWindowSize(Vector2 a)
        {
            var max=MaxWindowSize(a);
            return new Vector2(Mathf.Min(max.x,Mathf.Max(680,a.x*.43f)),Mathf.Min(max.y,Mathf.Max(460,a.y*.48f)));
        }
        private void ClampWindow(ref Vector2 p,ref Vector2 s,Vector2 a)
        {
            var min=MinWindowSize(a);var max=MaxWindowSize(a);
            s=new Vector2(Mathf.Clamp(s.x,min.x,max.x),Mathf.Clamp(s.y,min.y,max.y));
            float m=Mathf.Min(Margin,Mathf.Min(a.x,a.y)*.025f);
            float left=-a.x*.5f+m+s.x*.5f,right=a.x*.5f-m-s.x*.5f;
            float bottom=-a.y*.5f+m+s.y*(.5f+ActionOverhang),top=a.y*(.5f-TopReserve)-m-s.y*.5f;
            p=new Vector2(Mathf.Clamp(p.x,left,Mathf.Max(left,right)),Mathf.Clamp(p.y,bottom,Mathf.Max(bottom,top)));
        }
        private void InitializeWindow()
        {
            if(windowInitialized)return;
            safeArea.ForceUpdateRectTransforms();var a=WindowBounds;
            if(a.x<1 || a.y<1)return;
            windowArea=a;windowInitialized=true;
            // Default authored size; reserve space for the existing action strip and top toolbar.
            windowSize=Vector2.Scale(a,new Vector2(.70f,.79f));restingPosition=new Vector2(0,a.y*.025f);
            bodyRect.anchorMin=bodyRect.anchorMax=new Vector2(.5f,.5f);bodyRect.pivot=new Vector2(.5f,.5f);
            ClampWindow(ref restingPosition,ref windowSize,a);targetPosition=restingPosition;targetSize=windowSize;
            ApplyWindow();
        }
        private void ApplyWindow()
        {
            if(!windowInitialized)return;
            bodyRect.sizeDelta=windowSize;
            SetVisual(bodyGroup.alpha);
        }
        private void ReflowWindow()
        {
            if(!windowInitialized)return;
            safeArea.ForceUpdateRectTransforms();var a=WindowBounds;
            if(a.x<1||a.y<1||a==windowArea)return;
            StopWindowMotion(false);
            var ratio=new Vector2(a.x/windowArea.x,a.y/windowArea.y);
            restingPosition=Vector2.Scale(restingPosition,ratio);windowSize=Vector2.Scale(windowSize,ratio);windowArea=a;
            ClampWindow(ref restingPosition,ref windowSize,a);targetPosition=restingPosition;targetSize=windowSize;ApplyWindow();
        }
        private bool WindowPoint(Vector2 screen,Camera eventCamera,out Vector2 p)
        {
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(safeArea,screen,eventCamera,out p))return false;
            p-=safeArea.rect.center;return true;
        }
        public bool BeginWindowGesture(PointerEventData e,bool resize)
        {
            if(e==null||e.button!=PointerEventData.InputButton.Left||!IsOpen||!bodyGroup.interactable||MonitorFocused||windowPointer!=int.MinValue)return false;
            InitializeWindow();ReflowWindow();if(!windowInitialized||!WindowPoint(e.pressPosition,e.pressEventCamera,out gestureStart))return false;
            StopWindowMotion(false);gesturePosition=restingPosition;gestureSize=windowSize;
            windowPointer=e.pointerId;resizing=resize;return true;
        }
        public void MoveWindowGesture(PointerEventData e)
        {
            if(e==null||e.pointerId!=windowPointer||!IsOpen||!WindowPoint(e.position,e.pressEventCamera,out var point))return;
            Vector2 d=point-gestureStart;
            targetSize=gestureSize;targetPosition=gesturePosition;
            if(resizing)
            {
                Vector2 a=windowArea;Vector2 min=MinWindowSize(a);float m=Mathf.Min(Margin,Mathf.Min(a.x,a.y)*.025f);
                Vector2 upperLeft=gesturePosition+new Vector2(-gestureSize.x*.5f,gestureSize.y*.5f);
                float maxW=Mathf.Max(min.x,a.x*.5f-m-upperLeft.x);
                float maxH=Mathf.Max(min.y,(upperLeft.y+a.y*.5f-m)/(1+ActionOverhang));
                targetSize=new Vector2(Mathf.Clamp(gestureSize.x+d.x,min.x,maxW),Mathf.Clamp(gestureSize.y-d.y,min.y,maxH));
                targetPosition=upperLeft+new Vector2(targetSize.x*.5f,-targetSize.y*.5f);
            }
            else targetPosition+=d;
            ClampWindow(ref targetPosition,ref targetSize,windowArea);StartWindowMotion();
        }
        public void EndWindowGesture(int pointer)
        { if(pointer==windowPointer)windowPointer=int.MinValue; }
        public void FitWindow()
        {
            if(!IsOpen||!bodyGroup.interactable||MonitorFocused)return;
            InitializeWindow();ReflowWindow();if(!windowInitialized)return;
            StopWindowMotion(false);targetSize=MaxWindowSize(windowArea);targetPosition=Vector2.zero;
            ClampWindow(ref targetPosition,ref targetSize,windowArea);StartWindowMotion();
        }
        public void ResetWindow()
        {
            if(!IsOpen||!bodyGroup.interactable||MonitorFocused)return;
            InitializeWindow();ReflowWindow();if(!windowInitialized)return;
            StopWindowMotion(false);targetSize=Vector2.Scale(windowArea,new Vector2(.70f,.79f));targetPosition=new Vector2(0,windowArea.y*.025f);
            ClampWindow(ref targetPosition,ref targetSize,windowArea);StartWindowMotion();
        }
        private void StartWindowMotion()
        { if(windowMotion==null)windowMotion=StartCoroutine(AnimateWindow()); }
        private IEnumerator AnimateWindow()
        {
            // Yield first so the coroutine handle cannot be left stale on immediate completion.
            yield return null;
            while(IsOpen && windowInitialized)
            {
                float t=1f-Mathf.Exp(-24f*Mathf.Min(Time.unscaledDeltaTime,.1f));
                restingPosition=Vector2.Lerp(restingPosition,targetPosition,t);windowSize=Vector2.Lerp(windowSize,targetSize,t);
                ClampWindow(ref restingPosition,ref windowSize,windowArea);
                bool settled=(restingPosition-targetPosition).sqrMagnitude<.25f&&(windowSize-targetSize).sqrMagnitude<.25f;
                if(settled){restingPosition=targetPosition;windowSize=targetSize;}
                ApplyWindow();if(settled)break;yield return null;
            }
            windowMotion=null;
        }
        private void StopWindowMotion(bool finish)
        {
            if(windowMotion!=null){StopCoroutine(windowMotion);windowMotion=null;}
            windowPointer=int.MinValue;
            if(finish&&windowInitialized){restingPosition=targetPosition;windowSize=targetSize;ClampWindow(ref restingPosition,ref windowSize,windowArea);ApplyWindow();}
            targetPosition=restingPosition;targetSize=windowSize;
        }
        private void ApplyDecoration()
        {
            if(!hideShelfDecoration || decorativeShelfRenderers==null) return;
            foreach(Renderer r in decorativeShelfRenderers)
            {
                if(!r || decorationStates.ContainsKey(r)) continue;
                // Do not hide renderers belonging to an item or a slot, or any renderer with a collider ancestor.
                if(r.GetComponentInParent<SparkShelfItem>() || r.GetComponentInParent<SparkShelfSlot>() || r.GetComponentInParent<Collider>() || r.GetComponentInChildren<SparkShelfItem>(true) || r.GetComponentInChildren<SparkShelfSlot>(true) || r.GetComponentInChildren<Collider>(true)) continue;
                decorationStates.Add(r,r.forceRenderingOff); r.forceRenderingOff=true;
            }
        }
        private void RestoreDecoration() { foreach(var pair in decorationStates) if(pair.Key) pair.Key.forceRenderingOff=pair.Value; decorationStates.Clear(); }
        public void Toggle() { if(IsOpen) Close(); else Open(); }
        public void Open()
        {
            if(!wired || !isActiveAndEnabled || IsOpen || MonitorFocused) return;
            ApplySafeArea(); InitializeWindow(); ReflowWindow(); choosingSlot=false; stockMode=false; chosenStockId=null; chosen=null;
            categoryIndex=Array.IndexOf(Categories,SparkShelfCategory.Any); if(categoryIndex<0) categoryIndex=0;
            query=""; search.SetTextWithoutNotify(""); page=0; inventoryLogged=false; notice="Choose a component to begin.";
            requestedOpen=true; panel.SetActive(true); SyncLauncher(); RefreshView();
            AnimateTo(true); refresh=StartCoroutine(RefreshWhileOpen());
        }
        public void Close() { Hide(false); }
        private void ClearView()
        {
            chosen=null; chosenStockId=null; stockMode=false; choosingSlot=false; items.Clear(); nativeAllowed.Clear(); slots.Clear(); stock.Clear(); beforeDelivery.Clear(); stockCategories.Clear(); cachedCatalog=null; nativeIcons.Clear(); nativeIconCatalog=null;
            foreach(var card in cards ?? Array.Empty<Card>()) if(card!=null && card.icon){card.icon.sprite=null;card.icon.enabled=false;}
        }
        private void Hide(bool keepNativeSelection)
        {
            if(!requestedOpen) return;
            StopWindowMotion(true);
            requestedOpen=false;
            if(refresh!=null) { StopCoroutine(refresh);refresh=null; }
            if(!keepNativeSelection) CancelOwned(); else ownedSelection=null;
            if(search && search.isFocused) search.DeactivateInputField();
            var es=EventSystem.current;
            if(es && es.currentSelectedGameObject && es.currentSelectedGameObject.transform.IsChildOf(bodyRect)) es.SetSelectedGameObject(null);
            AnimateTo(false); SyncLauncher();
        }
        private void SetVisual(float value)
        {
            bodyGroup.alpha=value;
            bodyRect.anchoredPosition=restingPosition+Vector2.left*(slideDistance*(1f-value));
        }
        private void AnimateTo(bool opening)
        {
            if(transition!=null){StopCoroutine(transition);transition=null;}
            bodyGroup.interactable=false; bodyGroup.blocksRaycasts=opening;
            float start=bodyGroup.alpha,target=opening?1f:0f;
            float duration=(opening?openSeconds:closeSeconds)*Mathf.Abs(target-start);
            if(duration<=.001f){FinishTransition(opening);return;}
            transition=StartCoroutine(Transition(start,target,duration,opening));
        }
        private IEnumerator Transition(float start,float target,float duration,bool opening)
        {
            float elapsed=0f;
            while(elapsed<duration)
            {
                yield return null;
                elapsed+=Time.unscaledDeltaTime;
                float t=Mathf.Clamp01(elapsed/duration);
                float eased=opening?1f-Mathf.Pow(1f-t,3f):t*t*(3f-2f*t);
                SetVisual(Mathf.LerpUnclamped(start,target,eased));
            }
            transition=null; FinishTransition(opening);
        }
        private void FinishTransition(bool opening)
        {
            SetVisual(opening?1f:0f);
            bodyGroup.interactable=opening; bodyGroup.blocksRaycasts=opening;
            if(!opening){ClearView();panel.SetActive(false);}
        }
        private void OnDisable()
        {
            if(subscribed)
            {
                if(cameraRig) cameraRig.WallDisplayChanged-=OnMonitorChanged;
                if(placement) placement.ItemPlaced-=OnNativePlacement;
                subscribed=false;
            }
            if(refresh!=null){StopCoroutine(refresh);refresh=null;}
            if(transition!=null){StopCoroutine(transition);transition=null;}
            StopWindowMotion(false); requestedOpen=false; CancelOwned(); ClearView();
            if(bodyGroup && bodyRect){SetVisual(0f);bodyGroup.interactable=false;bodyGroup.blocksRaycasts=false;}
            if(panel) panel.SetActive(false);
            if(launcher) launcher.gameObject.SetActive(false);
            RestoreDecoration();
        }
        private IEnumerator RefreshWhileOpen()
        {
            while(IsOpen) { yield return refreshDelay; if(IsOpen) { ApplySafeArea(); RefreshView(); } }
            refresh=null;
        }
        private void CancelOwned()
        { if(placement && ownedSelection && placement.SelectedItem==ownedSelection) placement.CancelSelection(); ownedSelection=null; }
        private bool Ready => shelf && placement && levelShelf && shelf.isActiveAndEnabled && placement.isActiveAndEnabled && levelShelf.isActiveAndEnabled && levelShelf.InventoryReady;
        // Exact native catalog match only. Ambiguous or unmatched identities stay text-only.
        private ProjectSpark.Gameplay.SparkEconomyCatalog nativeIconCatalog;
        private readonly Dictionary<string,Sprite> nativeIcons = new Dictionary<string,Sprite>(StringComparer.Ordinal);
        private static string IconKey(SparkShelfItem item) => item.Category + "|" + item.ItemId + "|" + item.StorageLabel;
        private Sprite NativeIcon(SparkShelfItem item)
        {
            if (!StockAvailable || !item) return null;
            var catalog = Economy.Catalog;
            if (nativeIconCatalog != catalog)
            {
                nativeIconCatalog = catalog; nativeIcons.Clear();
                foreach (var entry in catalog.Items)
                {
                    if (entry == null || !entry.prefab || !entry.icon) continue;
                    var parts = entry.prefab.GetComponentsInChildren<SparkShelfItem>(true);
                    if (parts.Length != 1 || !parts[0]) continue;
                    string key = IconKey(parts[0]);
                    if (nativeIcons.TryGetValue(key, out var existing))
                    { if (existing != entry.icon) nativeIcons[key] = null; }
                    else nativeIcons.Add(key, entry.icon);
                }
            }
            return nativeIcons.TryGetValue(IconKey(item), out var result) ? result : null;
        }
        private static void SetIcon(Card c,Sprite sprite){if(c.icon.sprite!=sprite)c.icon.sprite=sprite;if(c.icon.enabled!=(sprite!=null))c.icon.enabled=sprite!=null;}
        private static void Set(Text t,string s) { if(t && t.text!=s) t.text=s; }
        private static bool Match(string value,string filter) => string.IsNullOrEmpty(filter) || (!string.IsNullOrEmpty(value) && value.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0);
        private bool ItemVisible(SparkShelfItem i) => i && i.isActiveAndEnabled && i.gameObject.activeInHierarchy && (i.IsInStorage || i.IsAtWorkbench || i.IsMoving) && (i.AllowTouch || i.IsMoving);
        private bool CanUseNativeItem(SparkShelfItem i) => Ready && i && placement.IsDigitalShelfItemAllowed(i) && IsRegistered(i) && ItemVisible(i) && !i.IsMoving && i.CurrentSlot && i.CurrentSlot.InstalledItem==i;
        private string NativeState(SparkShelfItem i)
        {
            if (!i) return "MISSING";
            if (!IsRegistered(i)) return "NOT REGISTERED";
            if (!i.isActiveAndEnabled || !i.gameObject.activeInHierarchy) return "INACTIVE";
            if (i.IsMoving) return "MOVING";
            if (!i.CurrentSlot) return "NO STORAGE / BENCH SLOT";
            if (i.CurrentSlot.InstalledItem!=i) return "SLOT OCCUPANCY MISMATCH";
            if (!i.AllowTouch) return "NATIVE LOCK";
            if (i.IsInStorage) return "IN STORAGE";
            if (i.IsAtWorkbench) return "ON BENCH";
            return "UNAVAILABLE";
        }
        private static int CompareNativeItems(SparkShelfItem a,SparkShelfItem b)
        {
            int cmp=string.Compare(a.ItemId,b.ItemId,StringComparison.OrdinalIgnoreCase);
            return cmp!=0?cmp:a.GetInstanceID().CompareTo(b.GetInstanceID());
        }
        [ContextMenu("Debug / Log digital shelf inventory (Play Mode)")]
        public void LogNativeInventory()
        {
            if(!Application.isPlaying || !shelf || !placement || !levelShelf) return;
            var snapshot=new List<SparkShelfItem>(64); placement.CopyDigitalShelfAllowedItems(snapshot);
            var log=new System.Text.StringBuilder(1024);
            log.Append("[DigitalShelfV5.3] Ready=").Append(Ready).Append(" | InventoryReady=").Append(levelShelf.InventoryReady)
                .Append(" | Allowed=").Append(snapshot.Count).Append(" | Registered=").Append(shelf.RegisteredItems==null?0:shelf.RegisteredItems.Count)
                .Append(" | AllowedSlots=").Append(placement.AllowedSlotCount);
            foreach(var i in snapshot) if(i) log.Append("\n").Append(i.ItemId).Append(" | ").Append(i.Category).Append(" | ").Append(NativeState(i))
                .Append(" | activeSelf=").Append(i.gameObject.activeSelf).Append(" | activeHierarchy=").Append(i.gameObject.activeInHierarchy)
                .Append(" | touch=").Append(i.AllowTouch).Append(" | slot=").Append(i.CurrentSlot?i.CurrentSlot.SlotId:"none");
            Debug.Log(log.ToString(),this);
        }
        private bool IsRegistered(SparkShelfItem item)
        { if(!item || shelf.RegisteredItems==null) return false; foreach(var i in shelf.RegisteredItems) if(i==item) return true; return false; }
        private bool ValidSlot(SparkShelfSlot slot, SparkShelfItem item)
        { return slot && slot.isActiveAndEnabled && slot.Kind==SparkShelfSlotKind.Workstation && slot.IsAvailable && item && placement.AllowsPlacement(item,slot) && slot.CanAccept(item); }
        private void RefreshView()
        {
            if(!IsOpen) return;
            items.Clear(); slots.Clear(); stock.Clear();
            bool ready=Ready;
            if(!ready)chosenStockId=null;
            if(!ready || (chosen && (!IsRegistered(chosen) || !placement.IsDigitalShelfItemAllowed(chosen) || !ItemVisible(chosen)))) { CancelOwned(); chosen=null; choosingSlot=false; page=0; }
            if(choosingSlot && (!chosen || placement.SelectedItem!=chosen || chosen.IsMoving || !chosen.IsInStorage)) { CancelOwned(); chosen=null; choosingSlot=false; page=0; notice="Selection changed. Choose a component again."; }
            if(ready)
            {
                if(choosingSlot && shelf.RegisteredSlots!=null)
                { foreach(var slot in shelf.RegisteredSlots) if(ValidSlot(slot,chosen)) slots.Add(slot); }
                else if(stockMode)
                {
                    if(StockAvailable) foreach(var entry in Economy.Catalog.Items)
                    {
                        if(entry==null || string.IsNullOrEmpty(entry.id) || !entry.prefab || Economy.GetItemCount(entry.id)<=0) continue;
                        var kind=StockCategory(entry);
                        if(Categories[categoryIndex]!=SparkShelfCategory.Any && kind!=Categories[categoryIndex]) continue;
                        if(!Match(entry.id,query)&&!Match(entry.displayName,query)&&!Match(kind.ToString(),query)) continue;
                        stock.Add(entry);
                    }
                }
                else
                {
                    // The native manual placement controller is the authority for level availability.
                    // Keep blocked items visible with their reason, never grant permission from the UI.
                    placement.CopyDigitalShelfAllowedItems(nativeAllowed);
                    nativeAllowed.Sort(CompareNativeItems);
                    foreach(var i in nativeAllowed)
                    { if(!i) continue; if(Categories[categoryIndex]!=SparkShelfCategory.Any && i.Category!=Categories[categoryIndex]) continue;
                      if(!Match(i.ItemId,query) && !Match(i.StorageLabel,query) && !Match(i.Category.ToString(),query)) continue; items.Add(i); }
                    if(!inventoryLogged)
                    {
                        inventoryLogged=true;
                        int repaired=0, blocked=0;
                        var diagnostic=new System.Text.StringBuilder(1024);
                        foreach(var i in nativeAllowed)
                        {
                            if(!i || i.CurrentSlot || !IsRegistered(i)) continue;
                            if(shelf.TryRepairDigitalStorage(i,out var reason)) repaired++; else blocked++;
                            diagnostic.Append("\n").Append(i.ItemId).Append(" | ").Append(reason);
                        }
                        if(shelf.RegisteredSlots!=null) foreach(var s in shelf.RegisteredSlots)
                        {
                            if(!s || s.Kind!=SparkShelfSlotKind.Storage) continue;
                            diagnostic.Append("\nStorage ").Append(s.SlotId).Append(" | active=").Append(s.isActiveAndEnabled)
                                .Append(" | occupant=").Append(s.Occupant?s.Occupant.ItemId:"none");
                        }
                        Debug.Log("[DigitalShelfV5.3] Native slot recovery: restored="+repaired+" blocked="+blocked+diagnostic.ToString(),this);
                        LogNativeInventory();
                    }
                }
            }
            int count=choosingSlot?slots.Count:stockMode?stock.Count:items.Count; int pages=Mathf.Max(1,(count+cards.Length-1)/cards.Length); page=Mathf.Clamp(page,0,pages-1);
            Set(heading,choosingSlot?"SELECT WORKSTATION":stockMode?"DIGITAL OWNED STOCK":"DIGITAL COMPONENT SHELF");
            Set(stockTabLabel,stockMode?"LAB COMPONENTS":"OWNED STOCK"); stockTab.interactable=ready&&!choosingSlot&&!delivering;
            Set(categoryLabel,Categories[categoryIndex]==SparkShelfCategory.Any?"ALL TYPES":Categories[categoryIndex].ToString().ToUpperInvariant());
            category.interactable=ready&&!choosingSlot;search.interactable=ready&&!choosingSlot;
            previous.interactable=page>0;next.interactable=page+1<pages;
            Set(countLabel,$"{count} {(choosingSlot?"slots":"items")}   |   {page+1}/{pages}");
            for(int i=0;i<cards.Length;i++)
            {
                int index=page*cards.Length+i; Card c=cards[i]; bool visible=index<count; if(c.button.gameObject.activeSelf!=visible)c.button.gameObject.SetActive(visible);
                if(!visible){SetIcon(c,null);continue;}
                if(choosingSlot)SetIcon(c,null);
                if(choosingSlot) { var s=slots[index]; Set(c.title,s.SlotId);Set(c.subtitle,s.Category+"  |  AVAILABLE");c.button.interactable=true; }
                else if(stockMode) {var entry=stock[index]; Set(c.title,string.IsNullOrWhiteSpace(entry.displayName)?entry.id:entry.displayName); Set(c.subtitle,entry.id+"  |  OWNED "+Economy.GetItemCount(entry.id)); SetIcon(c,entry.icon);c.button.interactable=!delivering;}
                else { var item=items[index]; Set(c.title,item.StorageLabel); Set(c.subtitle,item.Category+"  |  "+NativeState(item));SetIcon(c,NativeIcon(item));c.button.interactable=CanUseNativeItem(item); }
            }
            bool canReturn=ready&&!choosingSlot&&CanUseNativeItem(chosen)&&chosen.IsAtWorkbench;
            returnButton.interactable=stockMode?ready&&StockAvailable&&!delivering&&!string.IsNullOrEmpty(chosenStockId)&&Economy.GetItemCount(chosenStockId)>0:canReturn; worktop.interactable=ready&&choosingSlot&&chosen&&placement.SelectedItem==chosen;
            Set(returnLabel,stockMode?"DELIVER COMPONENT":"RETURN TO STORAGE"); Set(worktopLabel,"TAP REAL SLOT");
            Set(detail,stockMode?(string.IsNullOrEmpty(chosenStockId)?"Select owned stock":chosenStockId+"  /  ready for delivery"):chosen?chosen.ItemId+"  /  "+chosen.Category:"No component selected");
            Set(status,!ready?"Inventory is not ready. Enter the laboratory or wait for the level.":stockMode&&!StockAvailable?"Native economy or delivery spawner unavailable.":!choosingSlot&&count==0?(stockMode?"No owned stock matches this filter.":placement.AllowedItemCount==0?"No components authorized for this level. Check native level inventory.":"No matching components. Change category or clear search."):notice);
        }
        private void SearchChanged(string value) { chosenStockId=null;query=value??"";page=0;RefreshView(); }
        private void ChangeCategory() { if(choosingSlot)return;chosenStockId=null;categoryIndex=(categoryIndex+1)%Categories.Length;page=0;RefreshView(); }
        private void Previous(){page=Mathf.Max(0,page-1);RefreshView();}
        private void Next(){page++;RefreshView();}
        private void ChooseCard(int row)
        {
            if(!Ready || !IsOpen) return;
            int index=page*cards.Length+row;
            // Use the displayed object identity, then revalidate against native authority. Never choose a new index after refreshing.
            if(choosingSlot)
            {
                if(index>=slots.Count || index<0 || !chosen || placement.SelectedItem!=chosen) return;
                SparkShelfSlot slot=slots[index];
                if(!ValidSlot(slot,chosen)) { notice="Slot no longer available.";RefreshView();return; }
                bool accepted=placement.TryPlaceAt(slot);
                notice=accepted?"Placement accepted by native shelf.":"Placement rejected by native safety rules.";
                if(accepted) { ownedSelection=null;chosen=null;choosingSlot=false;page=0;Hide(true); }
                RefreshView();return;
            }
            if(stockMode)
            { if(index<0||index>=stock.Count||!StockAvailable)return;var entry=stock[index];if(Economy.GetItemCount(entry.id)<=0){RefreshView();return;}chosenStockId=entry.id;notice="Tap DELIVER COMPONENT to use one owned unit.";RefreshView();return; }
            if(index<0||index>=items.Count) return;
            var item=items[index];
            if(!CanUseNativeItem(item)) { notice="Component unavailable: "+NativeState(item);RefreshView();return; }
            CancelOwned();chosen=item;
            if(item.IsAtWorkbench) { notice="Return requires disconnected wires and native permission.";RefreshView();return; }
            if(!item.IsInStorage) { notice="Component is not in storage.";RefreshView();return; }
            if(placement.SelectedItem!=item)
            {
                if(!placement.SelectItem(item)) {notice="Selection rejected by native inventory or circuit rules.";chosen=null;RefreshView();return;}
                ownedSelection=item;
            }
            choosingSlot=true;page=0;notice="Choose a compatible slot, or tap a real workstation slot.";RefreshView();
        }
        private void ReturnChosen()
        {
            if(stockMode){DeliverStock();return;}
            if(!CanUseNativeItem(chosen) || !chosen.IsAtWorkbench) return;
            bool accepted=placement.TryReturnItem(chosen);notice=accepted?"Return accepted by native shelf.":"Return rejected. Check wires and storage availability.";if(accepted) chosen=null;RefreshView();
        }
        private void Worktop() { if(Ready && choosingSlot && chosen && placement.SelectedItem==chosen) Hide(true); }
        private void Back() { CancelOwned();chosen=null;chosenStockId=null;choosingSlot=false;page=0;notice="Selection cleared.";RefreshView(); }
    }
}
