using System;
using UnityEngine;
using UnityEngine.UI;
using ProjectSpark.UIManagement;

namespace ProjectSpark.AdaptiveUI
{
    /// <summary>Geometry-only adapter on an existing reviewed floating UI. No reparenting, cloning, or visibility-manager replacement.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    [DefaultExecutionOrder(1000)]
    public sealed class SparkAdaptivePanel : MonoBehaviour
    {
        [Header("Baked editor references")]
        [SerializeField] private string stableId;
        [SerializeField] private RectTransform toolbar;
        [SerializeField] private SparkAdaptiveGrip moveGrip,resizeGrip;
        [SerializeField] private Button zoomOut,zoomIn,resetButton,lockButton,dockButton,foldButton;
        [SerializeField] private Text zoomLabel,lockLabel,foldLabel;
        [Header("Optional reviewed content group (visual collapse only)")]
        [SerializeField] private CanvasGroup foldBody;
        [Header("Player layout")]
        [SerializeField] private bool persistLayout=true, respectWorkbench=true, magneticSnap=true;
        [SerializeField,Range(.4f,1f)] private float minZoom=.65f;
        [SerializeField,Range(1f,3f)] private float maxZoom=1.8f;
        [SerializeField] private Vector2 minPanelSize=new Vector2(140,90), maxPanelSize=new Vector2(2200,1600);
        [SerializeField,Range(.02f,.25f)] private float smoothing=.065f;
        [SerializeField,Min(0)] private float edgeSnapPixels=24f, safeMarginPixels=10f;

        [Serializable] private sealed class LayoutData
        {
            public int version=1;
            public float x,y,w=1,h=1,zoom=1;
            public bool locked,folded;
        }
        private RectTransform frame,parent;
        private Canvas canvas;
        private Camera uiCamera;
        private SparkUIPanel nativePanel;
        private Rect safe;
        private Vector2 initialSize, initialSizeDelta,initialAnchor,initialCenter, expandedSize,
            desiredSize,desiredCenter,displaySize,displayCenter,pin;
        private Vector3 initialScale, initialPosition,lastWrittenPosition,lastWrittenScale;
        private Vector2 lastWrittenSize;
        private float desiredZoom=1,displayZoom=1,bodyAlpha;
        private bool bodyInteractable,bodyBlocks,bodyCaptured;
        private bool initialized,ownsGeometry,animating,locked,folded,suspended,claimed,pendingInitialize,refoldOnEnable;
        private int initAttempts,lastPercent=int.MinValue;
        private string settingsKey;
        private SparkAdaptiveGrip source;
        private const int NoPointer=int.MinValue;
        private int first=NoPointer,second=NoPointer;
        private Vector2 firstScreen,secondScreen,startPoint,startCenter,startSize,startMid;
        private float startDistance,startZoom;
        private bool moved,suppressSave,conflictReported;
        private int screenWidth,screenHeight;
        private Rect lastScreenSafe;
        private Vector2 lastParentSize;
        public string StableId=>stableId;
        public bool IsConfigured=>toolbar&&moveGrip&&resizeGrip&&moveGrip.Owner==this&&resizeGrip.Owner==this&&
            zoomOut&&zoomIn&&resetButton&&lockButton&&dockButton&&foldButton&&zoomLabel&&lockLabel&&foldLabel;
        public bool IsSuspended=>suspended;
        public bool IsLocked=>locked;
        public bool IsFolded=>folded;
        public float Zoom=>desiredZoom;
        public RectTransform Toolbar=>toolbar;
        public SparkAdaptiveGrip MoveGrip=>moveGrip;
        public SparkAdaptiveGrip ResizeGrip=>resizeGrip;
        public bool OwnsPointer(int id)=>id!=NoPointer&&(first==id||second==id);

        public void Configure(string id,RectTransform bar,SparkAdaptiveGrip move,SparkAdaptiveGrip resize,
            Button minus,Button plus,Button reset,Button lockControl,Button dock,Button fold,Text zoom,Text lockText,Text foldText,bool persist)
        {
            stableId=id;toolbar=bar;moveGrip=move;resizeGrip=resize;zoomOut=minus;zoomIn=plus;resetButton=reset;
            lockButton=lockControl;dockButton=dock;foldButton=fold;zoomLabel=zoom;lockLabel=lockText;foldLabel=foldText;persistLayout=persist;
        }

        private void OnEnable()
        {
            if(!Application.isPlaying)return;
            if(GesturePilot.SparkGestureCohortConfig.LegacyRetired)
            {
                if(toolbar && toolbar!=transform && toolbar.IsChildOf(transform))toolbar.gameObject.SetActive(false);
                if(resizeGrip && resizeGrip.transform!=transform && resizeGrip.transform.IsChildOf(transform))
                    resizeGrip.gameObject.SetActive(false);
                enabled=false;
                return;
            }
            if(!IsConfigured){Debug.LogWarning("[AdaptiveUI] Missing baked references: "+name,this);enabled=false;return;}
            toolbar.gameObject.SetActive(true);resizeGrip.gameObject.SetActive(!folded);
            initAttempts=0;
            if(!initialized)pendingInitialize=true;
            else if(!Resume())pendingInitialize=true;
        }
        public void ConfigurePersistence(string id,bool save){stableId=id;persistLayout=save;}
        private bool Resume()
        {
            if(!RefreshSafe())return false;
            // Preserve native open/close ownership; reapply player geometry only after the panel reopens.
            if(refoldOnEnable){if(!suspended&&CanFold)SetFold(true);refoldOnEnable=false;}
            if(ownsGeometry){desiredCenter=SparkAdaptiveGeometry.Denormalize(pin,safe);FitTargets();animating=true;RememberWritten();}
            else if(!suspended)FitDefaultIfNeeded();
            RefreshChrome();pendingInitialize=false;return true;
        }
        private bool RefreshSafe()
        {
            if(!frame||!parent||!canvas||!canvas.rootCanvas)return false;
            Canvas root=canvas.rootCanvas;
            if(root.renderMode==RenderMode.WorldSpace)return false;
            uiCamera=root.renderMode==RenderMode.ScreenSpaceOverlay?null:root.worldCamera;
            if(root.renderMode==RenderMode.ScreenSpaceCamera&&!uiCamera)return false;
            Rect s=Screen.safeArea;
            Vector2 margin=Vector2.one*safeMarginPixels;
            if(s.width<=2*safeMarginPixels||s.height<=2*safeMarginPixels)return false;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,s.min+margin,uiCamera,out var a)||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,s.max-margin,uiCamera,out var b))return false;
            safe=Rect.MinMaxRect(Mathf.Min(a.x,b.x),Mathf.Min(a.y,b.y),Mathf.Max(a.x,b.x),Mathf.Max(a.y,b.y));
            if(safe.width<=1||safe.height<=1)return false;
            screenWidth=Screen.width;screenHeight=Screen.height;lastScreenSafe=Screen.safeArea;lastParentSize=parent.rect.size;
            return true;
        }
        private bool Initialize()
        {
            frame=(RectTransform)transform;parent=frame.parent as RectTransform;canvas=GetComponentInParent<Canvas>(true);
            if(!frame||!parent||!canvas||!RefreshSafe()||frame.rect.width<1||frame.rect.height<1)return false;
            if(frame.localScale.x<=0||frame.localScale.y<=0||Quaternion.Angle(frame.localRotation,Quaternion.identity)>.01f)
            {Suspend("unsupported initial scale or rotation");pendingInitialize=false;return false;}
            initialSize=frame.rect.size;initialSizeDelta=frame.sizeDelta;initialAnchor=frame.anchoredPosition;
            initialPosition=frame.localPosition;initialScale=frame.localScale;
            initialCenter=CurrentCenter();
            desiredSize=displaySize=expandedSize=initialSize;desiredCenter=displayCenter=initialCenter;
            pin=SparkAdaptiveGeometry.Normalize(initialCenter,safe);
            desiredZoom=displayZoom=1;
            nativePanel=GetComponent<SparkUIPanel>();
            settingsKey="Spark.AdaptiveUI.v1."+stableId;
            claimed=persistLayout&&!string.IsNullOrWhiteSpace(stableId)&&SparkAdaptiveAuthority.ClaimSettings(settingsKey,this);
            if(persistLayout&&!claimed)Debug.LogWarning("[AdaptiveUI] Duplicate/missing layout ID; persistence disabled for "+name,this);
            initialized=true;pendingInitialize=false;
            if(claimed&&PlayerPrefs.HasKey(settingsKey))LoadLayout();
            if(!ownsGeometry)FitDefaultIfNeeded();
            RefreshChrome();RememberWritten();return true;
        }
        private void FitDefaultIfNeeded()
        {
            ReadLivePoseIfUnowned();
            Vector2 before=desiredCenter;
            float zoom=desiredZoom;
            FitTargets();
            // Keep chrome reachable on initial open without moving already-fitting authored panels.
            if((before-desiredCenter).sqrMagnitude>.04f||Mathf.Abs(zoom-desiredZoom)>.001f)
                Wake();
        }
        private Vector2 CurrentCenter()
        {
            Vector2 p=frame.localPosition;
            return p+Vector2.Scale(frame.rect.center,new Vector2(frame.localScale.x,frame.localScale.y));
        }
        private Vector2 BaseScale=>new Vector2(initialScale.x,initialScale.y);
        private bool CanAdjust()=>initialized&&!suspended&&isActiveAndEnabled&&SparkAdaptiveAuthority.CanAdjust(respectWorkbench);
        private bool CanFold=>foldBody&&foldBody.transform.IsChildOf(transform)&&foldBody.transform!=transform&&
            !toolbar.IsChildOf(foldBody.transform)&&!resizeGrip.transform.IsChildOf(foldBody.transform)&&
            (!nativePanel||(!nativePanel.BlocksGameplayInput&&nativePanel.AllowMinimize));
        private Vector2 LimitSize(Vector2 size)=>new Vector2(
            Mathf.Clamp(size.x,Mathf.Min(initialSize.x,Mathf.Max(40,minPanelSize.x)),Mathf.Max(initialSize.x,maxPanelSize.x)),
            Mathf.Clamp(size.y,Mathf.Min(initialSize.y,Mathf.Max(40,minPanelSize.y)),Mathf.Max(initialSize.y,maxPanelSize.y)));
        private void FitTargets()
        {
            desiredZoom=SparkAdaptiveGeometry.FitZoom(desiredSize,BaseScale,safe,folded,minZoom,maxZoom,desiredZoom);
            desiredCenter=SparkAdaptiveGeometry.ClampCenter(desiredCenter,SparkAdaptiveGeometry.RelativeBounds(desiredSize,BaseScale*desiredZoom,folded),safe);
            pin=SparkAdaptiveGeometry.Normalize(desiredCenter,safe);
        }
        private void Wake(){ownsGeometry=true;animating=true;FitTargets();RefreshChrome();}
        private void ReadLivePoseIfUnowned()
        {
            if(ownsGeometry)return;
            desiredCenter=displayCenter=CurrentCenter();desiredSize=displaySize=expandedSize=frame.rect.size;
            desiredZoom=displayZoom=frame.localScale.x/Mathf.Max(.001f,initialScale.x);
            RememberWritten();
        }
        private bool ToLocal(Vector2 screen,out Vector2 local)
        {local=default;return parent&&RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,screen,uiCamera,out local);}
        private void Rebase()
        {
            if(!ToLocal(firstScreen,out startPoint))return;
            startCenter=desiredCenter;startSize=desiredSize;startZoom=desiredZoom;
            if(second!=NoPointer&&ToLocal(secondScreen,out var b))
            {startMid=(startPoint+b)*.5f;startDistance=Mathf.Max(1,Vector2.Distance(startPoint,b));}
        }
        internal bool BeginPointer(SparkAdaptiveGrip grip,int id,Vector2 screen)
        {
            if(!CanAdjust()||locked||id==NoPointer||!SparkAdaptiveGeometry.Finite(screen)||!grip||grip.Owner!=this||
                (grip.IsResize&&folded)||!RefreshSafe())return false;
            if(first!=NoPointer)
            {
                if(grip!=source||grip.IsResize||second!=NoPointer||id==first)return false;
                second=id;secondScreen=screen;Rebase();return true;
            }
            ReadLivePoseIfUnowned();if(!ToLocal(screen,out _))return false;
            // Grabbing a still-easing panel starts from the actual rendered pose.
            if(ownsGeometry&&animating)
            {
                desiredCenter=displayCenter=CurrentCenter();desiredSize=displaySize=frame.rect.size;
                desiredZoom=displayZoom=frame.localScale.x/Mathf.Max(.001f,initialScale.x);
                if(!folded)expandedSize=desiredSize;
                animating=false;RememberWritten();
            }
            first=id;firstScreen=screen;second=NoPointer;source=grip;moved=false;
            Rebase();SparkAdaptiveAuthority.Capture(this,true);
            // Use existing registry focus if this is the real registered visual panel (not a native proxy).
            if(nativePanel&&nativePanel.IsVisible&&SparkUIManager.Instance&&
                SparkUIManager.Instance.Find(nativePanel.Id)==nativePanel)SparkUIManager.Instance.BringToFront(nativePanel.Id);
            return true;
        }
        internal void MovePointer(SparkAdaptiveGrip grip,int id,Vector2 screen)
        {
            if(grip!=source||!OwnsPointer(id))return;
            if(!CanAdjust()||!SparkAdaptiveGeometry.Finite(screen)){CancelGesture(true);return;}
            if(first==id)firstScreen=screen;else secondScreen=screen;
            if(!ToLocal(firstScreen,out var a))return;
            moved=true;
            if(second!=NoPointer&&!grip.IsResize&&ToLocal(secondScreen,out var b))
            {
                desiredZoom=Mathf.Clamp(startZoom*Vector2.Distance(a,b)/startDistance,minZoom,maxZoom);
                desiredCenter=(a+b)*.5f+(startCenter-startMid)*(desiredZoom/Mathf.Max(.05f,startZoom));
            }
            else if(grip.IsResize)
            {
                Vector2 delta=a-startPoint;
                Vector2 scale=BaseScale*Mathf.Max(.05f,startZoom);
                desiredSize=LimitSize(startSize+new Vector2(delta.x/scale.x,-delta.y/scale.y));
                // Keep the upper-left panel corner stable while the lower-right grip moves.
                Vector2 change=Vector2.Scale(desiredSize-startSize,scale);
                desiredCenter=startCenter+new Vector2(change.x*.5f,-change.y*.5f);
                expandedSize=desiredSize;
            }
            else desiredCenter=startCenter+(a-startPoint);
            Wake();
        }
        internal void EndPointer(SparkAdaptiveGrip grip,int id)
        {
            if(grip!=source||!OwnsPointer(id))return;
            if(second!=NoPointer)
            {
                if(first==id){first=second;firstScreen=secondScreen;}
                second=NoPointer;Rebase();return;
            }
            bool changed=moved;
            CancelGesture(false);
            if(changed){if(magneticSnap)Snap(false);SaveLayout();}
        }
        internal void CancelSource(SparkAdaptiveGrip grip){if(source==grip)CancelGesture(true);}
        private void CancelGesture(bool save)
        {
            if(first==NoPointer)return;
            bool changed=moved;
            if(source)source.Highlight(false);
            source=null;first=second=NoPointer;moved=false;
            SparkAdaptiveAuthority.Capture(this,false);
            if(save&&changed)SaveLayout();
        }
        private void Snap(bool force)
        {
            if(!RefreshSafe())return;
            Rect bounds=SparkAdaptiveGeometry.RelativeBounds(desiredSize,BaseScale*desiredZoom,folded);
            float threshold=edgeSnapPixels;
            if(ToLocal(Vector2.zero,out var zero)&&ToLocal(Vector2.right*edgeSnapPixels,out var edge))threshold=Vector2.Distance(zero,edge);
            desiredCenter=SparkAdaptiveGeometry.Snap(desiredCenter,bounds,safe,threshold,force);
            Wake();
        }
        public void ZoomIn()=>ChangeZoom(.15f);
        public void ZoomOut()=>ChangeZoom(-.15f);
        internal void WheelZoom(float delta){if(Mathf.Abs(delta)>.001f)ChangeZoom(Mathf.Sign(delta)*.1f);}
        private void ChangeZoom(float delta)
        {
            if(!CanAdjust()||locked||first!=NoPointer||!RefreshSafe())return;
            ReadLivePoseIfUnowned();desiredZoom=Mathf.Clamp(desiredZoom+delta,minZoom,maxZoom);Wake();SaveLayout();
        }
        public void DockNearest()
        {
            if(!CanAdjust()||locked||first!=NoPointer||!RefreshSafe())return;
            ReadLivePoseIfUnowned();Snap(true);SaveLayout();
        }
        public void ToggleLock()
        {
            if(!CanAdjust()||first!=NoPointer)return;
            ReadLivePoseIfUnowned();locked=!locked;RefreshChrome();SaveLayout();
        }
        public void ToggleFold()
        {
            if(!CanAdjust()||locked||first!=NoPointer||!CanFold||!RefreshSafe())return;
            ReadLivePoseIfUnowned();SetFold(!folded);Wake();SaveLayout();
        }
        private void SetFold(bool value)
        {
            if(value==folded)return;
            if(value)
            {
                if(!CanFold)return;
                expandedSize=desiredSize;bodyAlpha=foldBody.alpha;bodyInteractable=foldBody.interactable;bodyBlocks=foldBody.blocksRaycasts;bodyCaptured=true;
                foldBody.alpha=0;foldBody.interactable=false;foldBody.blocksRaycasts=false;
                desiredSize=new Vector2(Mathf.Max(140,Mathf.Min(expandedSize.x,352)),48);
            }
            else
            {
                RestoreBody();desiredSize=expandedSize;
            }
            folded=value;
            if(resizeGrip)resizeGrip.gameObject.SetActive(!folded);
        }
        private void RestoreBody()
        {
            if(bodyCaptured&&foldBody){foldBody.alpha=bodyAlpha;foldBody.interactable=bodyInteractable;foldBody.blocksRaycasts=bodyBlocks;}
            bodyCaptured=false;
        }
        public void ResetLayout()
        {
            if(!initialized||!SparkAdaptiveAuthority.CanAdjust(respectWorkbench)||first!=NoPointer)return;
            // Restore the captured native geometry, not a guessed anchor. Suspended panels yield to native owner.
            if(claimed){PlayerPrefs.DeleteKey(settingsKey);SparkAdaptiveAuthority.Dirty();}
            suppressSave=true;
            if(folded)SetFold(false);
            refoldOnEnable=false;locked=false;
            if(!suspended)
            {
                // Reconstruct the authored geometry for the current parent size (including stretch anchors).
                Vector2 parentSize=parent.rect.size;
                desiredSize=expandedSize=Vector2.Scale(parentSize,frame.anchorMax-frame.anchorMin)+initialSizeDelta;
                if(desiredSize.x<=1||desiredSize.y<=1)desiredSize=expandedSize=initialSize;
                Vector2 anchor=parent.rect.min+Vector2.Scale(parentSize,
                    frame.anchorMin+Vector2.Scale(frame.anchorMax-frame.anchorMin,frame.pivot));
                desiredCenter=anchor+initialAnchor+Vector2.Scale(Vector2.Scale(new Vector2(.5f,.5f)-frame.pivot,desiredSize),BaseScale);
                desiredZoom=1;Wake();
            }
            suppressSave=false;RefreshChrome();
        }
        private void RefreshChrome()
        {
            if(!IsConfigured)return;
            if(!Application.isPlaying)return;
            bool active=initialized&&!suspended;
            int percent=Mathf.RoundToInt(desiredZoom*100);
            if(percent!=lastPercent){lastPercent=percent;zoomLabel.text=percent+"%";}
            lockLabel.text=locked?"UNLOCK":"LOCK";
            foldLabel.text=folded?"+":"−";
            zoomOut.interactable=zoomIn.interactable=dockButton.interactable=active&&!locked;
            lockButton.interactable=active;resetButton.interactable=initialized;
            foldButton.interactable=active&&!locked&&CanFold;
        }
        private void LoadLayout()
        {
            try
            {
                var d=JsonUtility.FromJson<LayoutData>(PlayerPrefs.GetString(settingsKey));
                if(d==null||d.version!=1||!SparkAdaptiveGeometry.Finite(new Vector2(d.x,d.y))||
                    !SparkAdaptiveGeometry.Finite(new Vector2(d.w,d.h))||!SparkAdaptiveGeometry.Finite(d.zoom))return;
                desiredSize=expandedSize=LimitSize(Vector2.Scale(initialSize,new Vector2(Mathf.Clamp(d.w,.1f,10),Mathf.Clamp(d.h,.1f,10))));
                desiredZoom=Mathf.Clamp(d.zoom,minZoom,maxZoom);
                desiredCenter=SparkAdaptiveGeometry.Denormalize(new Vector2(Mathf.Clamp01(d.x),Mathf.Clamp01(d.y)),safe);
                locked=d.locked;if(d.folded&&CanFold)SetFold(true);Wake();
            }
            catch(Exception ex){Debug.LogWarning("[AdaptiveUI] Ignored invalid layout for "+name+": "+ex.Message,this);}
        }
        private void SaveLayout()
        {
            if(!claimed||!initialized||suppressSave||suspended||!SparkAdaptiveGeometry.Finite(desiredCenter))return;
            Vector2 ratio=new Vector2(expandedSize.x/Mathf.Max(1,initialSize.x),expandedSize.y/Mathf.Max(1,initialSize.y));
            Vector2 normalized=SparkAdaptiveGeometry.Normalize(desiredCenter,safe);
            var data=new LayoutData{x=normalized.x,y=normalized.y,w=ratio.x,h=ratio.y,zoom=desiredZoom,locked=locked,folded=folded};
            PlayerPrefs.SetString(settingsKey,JsonUtility.ToJson(data));
            SparkAdaptiveAuthority.Dirty();
        }
        private void RememberWritten()
        {lastWrittenPosition=frame.localPosition;lastWrittenSize=frame.rect.size;lastWrittenScale=frame.localScale;}
        private bool ExternalWrite()=> (frame.localPosition-lastWrittenPosition).sqrMagnitude>.05f||
            (frame.rect.size-lastWrittenSize).sqrMagnitude>.05f||(frame.localScale-lastWrittenScale).sqrMagnitude>.00005f;
        private void Suspend(string reason)
        {
            CancelGesture(false);RestoreBody();folded=false;ownsGeometry=animating=false;suspended=true;
            if(resizeGrip)resizeGrip.gameObject.SetActive(true);
            if(!conflictReported){conflictReported=true;Debug.LogWarning("[AdaptiveUI] Yielded to native layout: "+name+" ("+reason+"). Review in Editor.",this);}
            RefreshChrome();
        }
        private void LateUpdate()
        {
            if(pendingInitialize)
            {
                bool ready=initialized?Resume():Initialize();
                if(!ready&&++initAttempts>=120){pendingInitialize=false;Suspend("Canvas geometry never became ready");}
                return;
            }
            if(!initialized||suspended||!frame||!parent)return;
            if(frame.parent!=parent){Suspend("native parent changed");return;}
            if(first!=NoPointer&&!CanAdjust()){CancelGesture(true);}
            bool geometryChanged=Screen.width!=screenWidth||Screen.height!=screenHeight||Screen.safeArea!=lastScreenSafe||parent.rect.size!=lastParentSize;
            if(geometryChanged)
            {
                if(!RefreshSafe())return;
                if(ownsGeometry){desiredCenter=SparkAdaptiveGeometry.Denormalize(pin,safe);FitTargets();animating=true;RememberWritten();}
                else FitDefaultIfNeeded();
                if(first!=NoPointer)CancelGesture(true); // orientation/canvas changes invalidate the old screen gesture
            }
            if(!ownsGeometry){return;}
            // A competing native owner has priority. No transform tug-of-war.
            if(!geometryChanged&&ExternalWrite()){Suspend("another script or layout changed this RectTransform");return;}
            if(!animating)return;
            float blend=SparkAdaptiveGeometry.Blend(Time.unscaledDeltaTime,smoothing);
            displaySize=Vector2.Lerp(displaySize,desiredSize,blend);
            displayZoom=Mathf.Lerp(displayZoom,desiredZoom,blend);
            displayCenter=Vector2.Lerp(displayCenter,desiredCenter,blend);
            if((displaySize-desiredSize).sqrMagnitude<.04f&&(displayCenter-desiredCenter).sqrMagnitude<.04f&&Mathf.Abs(displayZoom-desiredZoom)<.001f)
            {displaySize=desiredSize;displayCenter=desiredCenter;displayZoom=desiredZoom;animating=false;}
            float fit=SparkAdaptiveGeometry.FitZoom(displaySize,BaseScale,safe,folded,.05f,maxZoom,displayZoom);
            Vector2 scale=BaseScale*fit;
            Vector2 center=SparkAdaptiveGeometry.ClampCenter(displayCenter,SparkAdaptiveGeometry.RelativeBounds(displaySize,scale,folded),safe);
            if(Mathf.Abs(frame.rect.width-displaySize.x)>.01f)frame.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,displaySize.x);
            if(Mathf.Abs(frame.rect.height-displaySize.y)>.01f)frame.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,displaySize.y);
            Vector3 localScale=new Vector3(scale.x,scale.y,initialScale.z);
            if((frame.localScale-localScale).sqrMagnitude>.000001f)frame.localScale=localScale;
            Vector2 pivot=center-Vector2.Scale(frame.rect.center,scale);
            Vector3 position=new Vector3(pivot.x,pivot.y,initialPosition.z);
            if((frame.localPosition-position).sqrMagnitude>.0001f)frame.localPosition=position;
            RememberWritten();
        }
        private void OnDisable()
        {
            if(!Application.isPlaying)return;
            CancelGesture(true);
            if(folded){refoldOnEnable=true;RestoreBody();folded=false;desiredSize=expandedSize;}
            if(toolbar && toolbar!=transform && toolbar.IsChildOf(transform))toolbar.gameObject.SetActive(false);
            if(resizeGrip && resizeGrip.transform!=transform && resizeGrip.transform.IsChildOf(transform))resizeGrip.gameObject.SetActive(false);
        }
        private void OnDestroy(){CancelGesture(false);RestoreBody();if(claimed)SparkAdaptiveAuthority.ReleaseSettings(settingsKey,this);}
        private void OnApplicationFocus(bool focused){if(!focused)CancelGesture(true);}
        private void OnApplicationPause(bool paused){if(paused)CancelGesture(true);SparkAdaptiveAuthority.FlushOnPause(paused);}
        private void OnApplicationQuit(){SparkAdaptiveAuthority.FlushOnQuit();}
    }
}
