using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;

namespace ProjectSpark.SparkV5.Pro
{
    // The isolated field mode uses a separate local PhysicsScene. No live object is moved by isolated mode,
    // cloned as a GameObject, connected, powered, or given new components.
    public sealed partial class SparkSuperAbilityDirector
    {
        // Native stock route is intentionally limited to the physically verified Level 12 recipe.
        // The isolated field retains its own physics and never drives live stock.
        sealed class NativeStockReview
        {
            public LevelGamePlayManager Manager;
            public SparkLevelDefinition Level;
            public SparkLevelLayout Layout;
            public SparkObjectShelf Shelf;
            public SparkManualShelfPlacement Placement;
            public SparkShelfItem Item;
            public SparkShelfSlot Source, Target;
            public SparkPowerSupply Supply;
            public SparkPowerSupply[] Supplies;
            public float RunDeadline;
            public MeshRenderer Grip;
            public Vector3 Position, SeatPosition;
            public Quaternion Rotation, SeatRotation;
            public int Topology;
            public float Expires;
            public bool Cancelled;
        }
        NativeStockReview nativeStockReview, nativeStockRun;
        string nativeStockLast="No native TELEKINETIC stock operation.";
        public bool NativeFieldActive => nativeStockRun != null;
        static bool NativeFieldCommand(string c) => c != null && c.StartsWith("field native", StringComparison.Ordinal);
        static bool NativeFieldKnown(string c) => c is "field native plan" or "field native approve" or "field native status" or "field native cancel";
        bool NativeFieldIdle => FusionIdle && !FieldBusy && !FusionBusy && !OverlordActive && !AbsoluteBusy && absoluteJobs.Count==0 && !PrimeBusy && !GeneratorActive && !WarpActive && !ForgeWatching && !SentinelRunning && pending==null &&
            arms && arms.IsBound && arms.HasNativeCollisionConfiguration && arms.AreOriginalArmsResting && cinematic && cinematic.isActiveAndEnabled && wire && wire.Workbench;
        // Do not use Allowed/NativeBusy inside the owned native coroutine: its own performer is busy.
        bool NativeFieldContext(NativeStockReview r) => r != null && executive && isActiveAndEnabled && executive.isActiveAndEnabled && !executive.ExamMode && !executive.SuperAbilityWarning && MotionBodySafe && Time.timeScale > 0 &&
            r.Manager && r.Layout && r.Layout.gameObject.activeInHierarchy && r.Manager.ActiveLevel == r.Level && r.Level.LevelNumber == 12 && !r.Manager.IsFailed && !r.Manager.IsCompleted && r.Manager.LayoutLoader && r.Manager.LayoutLoader.ActiveLayout == r.Layout && executive.ActiveLevelManager == r.Manager &&
            r.Layout.SceneBindings && r.Supply && !r.Supply.IsOutputActive && r.Supply.State != SparkPowerSupplyState.Fault && r.Item && r.Item.isActiveAndEnabled && r.Source && r.Target && r.Grip && r.Grip.enabled && r.Placement && r.Shelf &&
            r.Target.Anchor && Vector3.Distance(r.Target.Anchor.position,r.SeatPosition)<.001f && Quaternion.Angle(r.Target.Anchor.rotation,r.SeatRotation)<.1f && (!flight || !flight.IsFlying);
        string NativeFieldBlocker(string c)
        {
            if(!NativeFieldKnown(c))return "Unknown native TELEKINETIC command.";
            if(c=="field native cancel")return "";
            if(!executive||!isActiveAndEnabled||executive.ExamMode)return "Native TELEKINETIC unavailable during independent assessment or inactive AI.";
            if(c=="field native status")return "";
            if(NativeFieldActive)return "Native stock operation owns Spark; wait or cancel.";
            if(!NativeFieldIdle)return "Requires idle collision-configured original hands, grounded body and no competing operation.";
            if(!ObservationContext(out var m,out _) || m.ActiveLevel.LevelNumber!=12 || m.IsCompleted || m.IsFailed)return "Native stock route currently supports the verified Level 12 workstation only.";
            if(c=="field native approve" && nativeStockReview==null)return "Preview the exact native stock transfer first.";
            return "";
        }
        bool CaptureNativeStock(out NativeStockReview r,out string why)
        {
            r=null;why=NativeFieldBlocker("field native plan");if(why.Length>0)return false;
            var m=executive.ActiveLevelManager;var layout=m.LayoutLoader.ActiveLayout;
            var bindings=layout.SceneBindings;
            if(!bindings || !bindings.TryGetComponent("PowerSupply_01",out var component) || component is not SparkPowerSupply supply || supply.IsOutputActive || supply.State==SparkPowerSupplyState.Fault)
            {why="Isolate the authored PowerSupply_01 using the native controls before previewing. No automatic power change.";return false;}
            var supplies=layout.GetComponentsInChildren<SparkPowerSupply>(true);
            foreach(var other in supplies)if(other.IsOutputActive){why="An authored supply is active; isolate it first.";return false;}
            var shelf=FindFirstObjectByType<SparkObjectShelf>();var placement=FindFirstObjectByType<SparkManualShelfPlacement>();var inventory=FindFirstObjectByType<SparkLevelShelfController>();
            if(!shelf||!placement||placement.HasSelection||!inventory||!inventory.InventoryReady||!m.HasCurrentElectricalEvaluation){why="Wait for native inventory and current evaluation; clear the placement selection.";return false;}
            SparkShelfSlot slot=null;
            foreach(var s in layout.GetComponentsInChildren<SparkShelfSlot>(true))if(s.SlotId=="Register_Slot_2"&&s.Kind==SparkShelfSlotKind.Workstation){if(slot){why="Ambiguous workstation slot.";return false;}slot=s;}
            if(!slot||!slot.isActiveAndEnabled||slot.Occupant||!slot.Anchor||!bindings.IsTerminalIdDeclared("R2_Input")||!bindings.IsTerminalIdDeclared("R2_Output")){why="Need the empty authored R2 workstation and declared terminal bindings.";return false;}
            foreach(var item in shelf.RegisteredItems)
            {
                if(!item||!item.isActiveAndEnabled||!item.IsInStorage||!item.CanBeSelected||item.transform.IsChildOf(layout.transform)||!item.CurrentSlot||item.CurrentSlot!=item.PreferredStorageSlot||item.CurrentSlot.InstalledItem!=item||!item.TryGetComponent<SparkResistor>(out var part)||!Mathf.Approximately(part.ResistanceOhms,220)||!placement.AllowsPlacement(item,slot))continue;
                MeshRenderer grip=null;bool ambiguous=false;
                foreach(var mesh in item.GetComponentsInChildren<MeshRenderer>())if(mesh.enabled&&mesh.name=="Strip3"){if(grip){ambiguous=true;break;}grip=mesh;}
                if(!grip||ambiguous)continue;
                r=new NativeStockReview{Manager=m,Level=m.ActiveLevel,Layout=layout,Shelf=shelf,Placement=placement,Item=item,Source=item.CurrentSlot,Target=slot,Supply=supply,Supplies=supplies,Grip=grip,Position=item.transform.position,Rotation=item.transform.rotation,SeatPosition=slot.Anchor.position,SeatRotation=slot.Anchor.rotation,Topology=m.CircuitSystem.TopologyVersion,Expires=Time.realtimeSinceStartup+30f};
                return true;
            }
            why="No matching original 220 ohm stock with its authored grip surface.";return false;
        }
        bool NativeFieldStillReviewed(NativeStockReview r)
        {
            if(!NativeFieldContext(r)||Time.realtimeSinceStartup>r.Expires||!NativeFieldIdle||r.Manager.CircuitSystem.TopologyVersion!=r.Topology||r.Placement.HasSelection||r.Target.Occupant||!r.Item.IsInStorage||!r.Item.CanBeSelected||r.Item.CurrentSlot!=r.Source||r.Source.InstalledItem!=r.Item||Vector3.Distance(r.Position,r.Item.transform.position)>=.001f||Quaternion.Angle(r.Rotation,r.Item.transform.rotation)>=.1f||!r.Placement.AllowsPlacement(r.Item,r.Target))return false;
            if(!r.Layout.SceneBindings.TryGetComponent("PowerSupply_01",out var bound)||bound!=r.Supply)return false;
            foreach(var other in r.Layout.GetComponentsInChildren<SparkPowerSupply>(false))if(other.IsOutputActive)return false;
            return r.Item.TryGetComponent<SparkResistor>(out var part)&&Mathf.Approximately(part.ResistanceOhms,220);
        }
        void NativeFieldCancel(string reason)
        {
            nativeStockReview=null;
            if(nativeStockRun!=null){nativeStockRun.Cancelled=true;nativeStockLast=reason+" Native recovery requested; completion not yet verified.";}
            else nativeStockLast=reason+" Review cleared; no owned native transfer.";
        }
        string NativeFieldExecute(string c)
        {
            if(c=="field native cancel"){NativeFieldCancel("Cancellation requested.");return nativeStockLast;}
            string blocker=NativeFieldBlocker(c);if(blocker.Length>0)return blocker;
            if(c=="field native status")return nativeStockLast;
            if(c=="field native plan")
            {
                nativeStockReview=null;
                if(!CaptureNativeStock(out var review,out var why))return why;
                nativeStockReview=review;
                return nativeStockLast=$"REVIEW READY: Level 12, original {review.Item.ItemId} (instance {review.Item.GetInstanceID()}) from {review.Source.SlotId} to {review.Target.SlotId}. Supply isolated. Approve within 30 seconds; no movement yet.";
            }
            var r=nativeStockReview;nativeStockReview=null;
            if(!NativeFieldStillReviewed(r))return nativeStockLast="Review invalidated by context, stock, power, topology or expiration; preview again.";
            StopPending();r.RunDeadline=Time.realtimeSinceStartup+90f;nativeStockRun=r;nativeStockLast="NATIVE TRANSFER STARTED: original hand and native shelf; verify final status.";
            cinematic.StartCoroutine(NativeFieldTransfer(r,cinematic,wire.Workbench));return nativeStockLast;
        }
        IEnumerator NativeFieldTransfer(NativeStockReview r,SparkNativeWireCinematic performer,SparkWorkbenchNavigation bench)
        {
            int commits=0;bool held=false;bool finished=false;
            void OnPlaced(SparkShelfItem item,SparkShelfSlot slot){if(item==r.Item&&slot==r.Target)commits++;}
            bool Valid() {if(!NativeFieldContext(r))return false;held|=r.Item.IsMoving&&r.Source.Occupant==r.Item&&r.Target.Occupant==r.Item&&Vector3.Distance(r.Position,r.Item.transform.position)>.025f; if(r.Cancelled||Time.realtimeSinceStartup>=r.RunDeadline)return false;foreach(var supply in r.Supplies)if(!supply||supply.IsOutputActive)return false;return true;}
            r.Shelf.ItemPlaced+=OnPlaced;
            try
            {
                yield return performer.PlaceShelfPart(r.Placement,r.Item,r.Target,r.Grip,bench,r.Layout.transform,Valid);
                float deadline=Time.realtimeSinceStartup+15f;
                while(r.Item&&arms&&(!arms.AreOriginalArmsResting||r.Item.IsMoving)&&Time.realtimeSinceStartup<deadline)yield return null;
                bool rest=arms&&arms.AreOriginalArmsResting&&performer&&!performer.IsPerforming;
                bool Installed(){if(!r.Layout||!r.Item||!r.Target||r.Target.InstalledItem!=r.Item||!r.Item.TryGetComponent<SparkResistor>(out var part))return false;var b=r.Layout.SceneBindings;return b&&b.TryGetTerminal("R2_Input",out var a)&&b.TryGetTerminal("R2_Output",out var z)&&a.Owner==part&&z.Owner==part;}
                deadline=Time.realtimeSinceStartup+3f;
                while(!r.Cancelled&&NativeFieldContext(r)&&performer.Succeeded&&rest&&!Installed()&&Time.realtimeSinceStartup<deadline)yield return null;
                if(!r.Cancelled&&NativeFieldContext(r)&&performer.Succeeded&&rest&&held&&commits==1&&Installed())nativeStockLast="INSTALLED VERIFIED: original hand carried the reviewed item; one native commit; both live terminals belong to the part; arms resting.";
                else if(r.Cancelled&&NativeFieldContext(r)&&rest&&held&&commits==0&&r.Source.InstalledItem==r.Item&&!r.Target.Occupant&&Vector3.Distance(r.Position,r.Item.transform.position)<.001f&&!r.Layout.SceneBindings.TryGetTerminal("R2_Input",out _))nativeStockLast="CANCELLED VERIFIED: held stock returned to storage; destination clear; original arms resting.";
                else nativeStockLast=$"NOT CERTIFIED: held={held}; commits={commits}; rest={rest}; cancelled={r.Cancelled}. Native diagnostic: {performer.LastError}. Inspect actual stock and power before another attempt.";
                finished=true;
            }
            finally
            {
                if(r.Shelf)r.Shelf.ItemPlaced-=OnPlaced;
                if(!finished)nativeStockLast="NOT CERTIFIED: native transfer interrupted; inspect custody and arm rest.";
                if(nativeStockRun==r)nativeStockRun=null;
                Debug.Log("[Spark V30.4.4] "+nativeStockLast,this);
            }
        }
        internal static bool NativeFieldAsk(SparkProExecutive source,string q,out string response)
        {
            response=null;if(!source)return false;
            if(q.StartsWith("spark ",StringComparison.Ordinal))q=q.Substring(6);
            var d=source.GetComponent<SparkSuperAbilityDirector>();
            if(q.StartsWith("ability field native",StringComparison.Ordinal)){response=Ensure(source).NativeFieldExecute(q.Substring(8));return true;}
            if(!d||!d.NativeFieldActive)return false;
            if(q is "stop" or "emergency stop"){d.NativeFieldCancel("Native emergency stop requested.");return false;} // Preserve the existing global emergency-stop handler.
            if(q is "return to idle" or "ability cancel"){d.NativeFieldCancel("Stop requested.");response=d.nativeStockLast;return true;}
            if(q=="ability status"){response=d.nativeStockLast;return true;}
            if(q is "stop speaking" or "mute microphone")return false;
            response="Native TELEKINETIC transfer active; wait or cancel before another command.";return true;
        }

        const int FieldLimit=3, FieldMeshLimit=16;
        const float FieldStep=1f/60f, FieldSessionSeconds=120f;
        sealed class FieldPart
        {
            public Transform Source;
            public Rigidbody Body;
            public Vector3 Size, Goal;
            public float Yaw;
            public bool Held;
            public LineRenderer Beam;
        }
        readonly List<FieldPart> fieldParts=new List<FieldPart>(FieldLimit);
        readonly List<GameObject> fieldRoots=new List<GameObject>(12);
        Coroutine fieldRoutine;
        Scene fieldScene;
        AsyncOperation fieldUnload;
        PhysicsScene fieldPhysics;
        LevelGamePlayManager fieldManager;
        Transform fieldLayout;
        Vector3 fieldOrigin;
        int fieldTopology,fieldIndex,fieldAutoIndex,fieldPhase;
        float fieldDeadline,fieldPhaseAge,fieldStable;
        bool fieldAuto;
        string fieldLast="No telekinetic session.";
        bool FieldBusy=>fieldRoutine!=null;
        static bool FieldCommand(string c)=>c!=null&&(c=="field"||c.StartsWith("field ",StringComparison.Ordinal));
        static bool FieldKnown(string c)
        {
            switch(c){case "field":case "field plan":case "field open":case "field add":case "field next":case "field lift":case "field lower":case "field left":case "field right":case "field forward":case "field back":case "field rotate":case "field hold":case "field release":case "field auto":case "field halt":case "field status":case "field close":case "field self test":return true;default:return false;}
        }
        static float FieldLane(int i)=>(i-1)*.30f;
        static Vector3 FieldClamp(Vector3 p)=>new Vector3(Mathf.Clamp(p.x,-.32f,.32f),Mathf.Clamp(p.y,.12f,.40f),Mathf.Clamp(p.z,-.23f,.23f));
        static bool FieldFinite(Vector3 p)=>!float.IsNaN(p.x)&&!float.IsInfinity(p.x)&&!float.IsNaN(p.y)&&!float.IsInfinity(p.y)&&!float.IsNaN(p.z)&&!float.IsInfinity(p.z);
        static bool FieldNear(Vector3 a,Vector3 b,float tolerance)=>(a-b).sqrMagnitude<=tolerance*tolerance;
        bool FieldContext()=>Allowed&&MotionBodySafe&&isActiveAndEnabled&&Time.timeScale>0f&&
            !FusionBusy&&!MotionBusy&&!OverlordActive&&effect==null&&queueRunner==null&&jobs.Count==0&&
            !ownsArm&&(!arms||!arms.IsActive)&&(!flight||(!flight.IsMoving&&!flight.IsFlying))&&
            ObservationContext(out var m,out var l)&&m==fieldManager&&l==fieldLayout&&m.CircuitSystem.TopologyVersion==fieldTopology;
        bool FieldMeshes(Transform target,List<MeshRenderer> output,out Bounds bounds)
        {
            bounds=default;if(!target||!target.gameObject.activeInHierarchy)return false;
            foreach(var r in target.GetComponentsInChildren<MeshRenderer>(false)){
                if(!r||!r.enabled)continue;var mf=r.GetComponent<MeshFilter>();
                if(!mf||!mf.sharedMesh||mf.sharedMesh.vertexCount>100000)continue;
                if(output.Count>=FieldMeshLimit)return false;
                var b=r.bounds;if(!FieldFinite(b.center)||!FieldFinite(b.size))return false;
                if(output.Count==0)bounds=b;else bounds.Encapsulate(b);output.Add(r);
            }
            return output.Count>0&&bounds.size.sqrMagnitude>1e-10f&&FieldFinite(bounds.size)&&FieldFinite(bounds.center);
        }
        string FieldBlocker(string c)
        {
            if(!FieldKnown(c))return "Unknown TELEKINETIC command. Use field plan.";
            if(c=="field close")return FieldBusy?"":"No open field.";
            if(!executive||!isActiveAndEnabled||executive.ExamMode)return "TELEKINETIC unavailable or restricted.";
            if(c=="field"||c=="field plan"||c=="field status"||c=="field self test")return "";
            if(c=="field open"||(c=="field auto"&&!FieldBusy)){
                if(FieldBusy)return "Field already open.";
                if(fieldUnload!=null&&!fieldUnload.isDone)return "Previous isolated scene is unloading.";
                if(!FusionIdle||OverlordActive||Time.timeScale<=0f)return "Finish native operations and resolve warnings first.";
                if(!ObservationContext(out _,out _)||!Selected())return "Select an active level component.";
                return "";
            }
            string temporalBlock=ChronosFieldBlocker(c);if(temporalBlock.Length>0)return temporalBlock;
            if(!FieldBusy)return "Open the isolated field first.";
            if(!FieldContext())return "Context changed; field is closing.";
            if(c=="field halt")return fieldAuto?"":"No automatic formation running.";
            if(fieldAuto)return "Automatic formation active; halt or close first.";
            if(c=="field add"){
                if(fieldParts.Count>=FieldLimit)return "Three-object capacity reached.";
                var s=Selected();if(!s)return "Select another active level component.";
                foreach(var p in fieldParts)if(p.Source==s)return "This source already has a field copy.";
            }
            return "";
        }
        GameObject FieldObject(string name,Vector3 local)
        {
            var go=new GameObject(name);fieldRoots.Add(go);SceneManager.MoveGameObjectToScene(go,fieldScene);
            go.layer=2;go.transform.position=fieldOrigin+local;return go;
        }
        void FieldWall(string name,Vector3 local,Vector3 size)
        {var go=FieldObject(name,local);go.AddComponent<BoxCollider>().size=size;}
        LineRenderer FieldLine(GameObject go,int count,float width)
        {
            var l=go.AddComponent<LineRenderer>();l.sharedMaterial=LineMaterial();l.positionCount=count;l.useWorldSpace=true;
            l.widthMultiplier=width;l.startColor=l.endColor=new Color(.20f,.90f,1f,1f);l.numCapVertices=2;return l;
        }
        void FieldOutline()
        {
            var l=FieldLine(FieldObject("FIELD / isolated tray",Vector3.zero),5,.004f);
            Vector3[] corners={new Vector3(-.48f,0,-.36f),new Vector3(.48f,0,-.36f),new Vector3(.48f,0,.36f),new Vector3(-.48f,0,.36f),new Vector3(-.48f,0,-.36f)};
            for(int i=0;i<corners.Length;i++)l.SetPosition(i,fieldOrigin+corners[i]);
            for(int i=0;i<FieldLimit;i++){
                var marker=FieldLine(FieldObject("FIELD / destination "+(i+1),Vector3.zero),5,.0025f);
                var c=new Vector3(FieldLane(i),.002f,.23f);
                for(int j=0;j<5;j++){float a=(j%4)*Mathf.PI*.5f+Mathf.PI*.25f;marker.SetPosition(j,fieldOrigin+c+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.10f);}
            }
        }
        bool FieldAdd(Transform source,out string why)
        {
            why="";var renderers=new List<MeshRenderer>(FieldMeshLimit);
            if(!FieldMeshes(source,renderers,out var bounds)){why="Unsupported geometry: need 1–16 enabled static mesh renderers.";return false;}
            float scale=.16f/Mathf.Max(bounds.size.x,Mathf.Max(bounds.size.y,bounds.size.z));
            if(float.IsInfinity(scale)||float.IsNaN(scale)){why="Invalid proxy scale.";return false;}
            var size=Vector3.Max(bounds.size*scale,Vector3.one*.025f);
            var start=new Vector3(FieldLane(fieldParts.Count),size.y*.5f+.01f,-.23f);
            // Do not spawn through an existing proxy, even after manual transport.
            foreach(var p in fieldParts)if(Vector3.Distance(p.Body.position,fieldOrigin+start)<.20f){why="Stock position occupied; move existing copies first.";return false;}
            var go=FieldObject("FIELD / isolated copy "+source.name,start);
            foreach(var r in renderers){
                var child=new GameObject("Visual mesh only");fieldRoots.Add(child);SceneManager.MoveGameObjectToScene(child,fieldScene);child.layer=2;
                child.transform.SetParent(go.transform,false);fieldRoots.Remove(child);child.transform.localPosition=(r.transform.position-bounds.center)*scale;
                child.transform.localRotation=r.transform.rotation;child.transform.localScale=r.transform.lossyScale*scale;
                child.AddComponent<MeshFilter>().sharedMesh=r.GetComponent<MeshFilter>().sharedMesh;
                var mr=child.AddComponent<MeshRenderer>();mr.sharedMaterials=r.sharedMaterials;mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;mr.receiveShadows=false;
            }
            go.AddComponent<BoxCollider>().size=size;
            var rb=go.AddComponent<Rigidbody>();rb.mass=1;rb.useGravity=true;rb.linearDamping=2;rb.angularDamping=3;
            rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;rb.maxAngularVelocity=5;
            var beam=FieldLine(FieldObject("FIELD / force beam",Vector3.zero),3,.003f);beam.enabled=false;
            fieldParts.Add(new FieldPart{Source=source,Body=rb,Size=size,Goal=start,Yaw=0,Beam=beam});fieldIndex=fieldParts.Count-1;activeTarget=source;ChronosRosterChanged();return true;
        }
        bool FieldOpen(out string why)
        {
            why="";if(!LineMaterial()){why="Missing supported line material.";return false;}
            if(!ObservationContext(out fieldManager,out fieldLayout)){why="No active layout.";return false;}
            var source=Selected();if(!FieldMeshes(source,new List<MeshRenderer>(FieldMeshLimit),out _)){why="Selected source needs supported static geometry.";fieldManager=null;fieldLayout=null;return false;}
            fieldTopology=fieldManager.CircuitSystem.TopologyVersion;fieldOrigin=transform.position+Vector3.up*1.40f;
            StopPending();
            try{
                fieldScene=SceneManager.CreateScene("SparkTelekinetic_"+Guid.NewGuid().ToString("N"),new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                fieldPhysics=fieldScene.GetPhysicsScene();if(!fieldPhysics.IsValid())throw new InvalidOperationException("Local physics scene unavailable.");
                FieldWall("Floor",new Vector3(0,-.035f,0),new Vector3(.98f,.07f,.74f));
                FieldWall("Left wall",new Vector3(-.49f,.26f,0),new Vector3(.02f,.52f,.74f));FieldWall("Right wall",new Vector3(.49f,.26f,0),new Vector3(.02f,.52f,.74f));
                FieldWall("Back wall",new Vector3(0,.26f,-.37f),new Vector3(.98f,.52f,.02f));FieldWall("Front wall",new Vector3(0,.26f,.37f),new Vector3(.98f,.52f,.02f));
                FieldOutline();if(!FieldAdd(source,out why)){FieldDispose();return false;}
                fieldDeadline=Time.unscaledTime+FieldSessionSeconds;activeMode="field open";activeTarget=source;stage="FIELD MANUAL";progress=0;
                fieldRoutine=StartCoroutine(FieldRun());fieldLast="Isolated force workspace opened. Source objects untouched.";return true;
            }catch(Exception e){why="Field initialization failed: "+e.Message;FieldDispose();return false;}
        }
        void FieldDispose()
        {
            ChronosReset("Temporal session closed.");chronosLine=null;
            // Disable immediately; asynchronous unload cannot expose a running body to gameplay.
            foreach(var go in fieldRoots)if(go){go.SetActive(false);if(go.scene!=fieldScene)Destroy(go);}
            fieldRoots.Clear();fieldParts.Clear();fieldAuto=false;fieldIndex=0;fieldManager=null;fieldLayout=null;
            if(fieldScene.IsValid()&&fieldScene.isLoaded)fieldUnload=SceneManager.UnloadSceneAsync(fieldScene);
            fieldScene=default;fieldPhysics=default;
        }
        void FieldClose(string why,bool fromRoutine=false)
        {
            if(!FieldBusy&&!fieldScene.IsValid())return;
            if(fieldRoutine!=null&&!fromRoutine)StopCoroutine(fieldRoutine);fieldRoutine=null;
            FieldDispose();activeMode="";activeTarget=null;stage="FIELD CLOSED";progress=0;fieldLast=why;status=why;Trace(why);
        }
        void FieldReleaseAll(){foreach(var p in fieldParts){p.Held=false;if(p.Beam)p.Beam.enabled=false;}}
        void FieldAutoStart(){FieldReleaseAll();fieldAuto=true;fieldAutoIndex=0;fieldPhase=0;fieldPhaseAge=0;fieldStable=0;activeMode="field auto";stage="FIELD AUTO / LIFT";progress=0;fieldLast="Automatic formation started; completion pending.";}
        void FieldAutoFail(string why){FieldReleaseAll();fieldAuto=false;stage="FIELD AUTO STOPPED";progress=0;activeMode="field open";fieldLast="Formation not completed: "+why;Trace(fieldLast);}
        void FieldAutoTick(float dt)
        {
            var p=fieldParts[fieldAutoIndex];activeTarget=p.Source;var pos=p.Body.position-fieldOrigin;
            bool entering=fieldPhaseAge==0;fieldPhaseAge+=dt;if(fieldPhaseAge>12f){FieldAutoFail("phase timeout / obstruction or force limit");return;}
            var destination=new Vector3(FieldLane(fieldAutoIndex),.30f,.23f);
            if(fieldPhase==0){if(entering){p.Goal=FieldClamp(new Vector3(pos.x,.30f,pos.z));p.Yaw=p.Body.rotation.eulerAngles.y;}p.Held=true;stage="FIELD AUTO / LIFT";}
            else if(fieldPhase==1){p.Goal=destination;p.Yaw=90;p.Held=true;stage="FIELD AUTO / TRANSPORT";}
            else if(fieldPhase==2){p.Goal=new Vector3(destination.x,.12f,destination.z);p.Yaw=90;p.Held=true;stage="FIELD AUTO / LOWER";}
            else {p.Held=false;stage="FIELD AUTO / RELEASE VERIFY";}
            bool settled=p.Body.linearVelocity.magnitude<.06f&&p.Body.angularVelocity.magnitude<.25f;
            bool orientation=Quaternion.Angle(p.Body.rotation,Quaternion.Euler(0,p.Yaw,0))<8f;
            bool reached=fieldPhase<3?FieldNear(pos,p.Goal,.025f)&&settled&&orientation:
                Mathf.Abs(pos.y-p.Size.y*.5f)<.025f&&Mathf.Abs(pos.x-destination.x)<.035f&&Mathf.Abs(pos.z-destination.z)<.035f&&settled&&orientation;
            fieldStable=reached?fieldStable+dt:0;progress=(fieldAutoIndex+Mathf.Min(fieldPhase,3)/4f)/fieldParts.Count;
            if(fieldStable<.30f)return;fieldStable=0;fieldPhaseAge=0;fieldPhase++;
            if(fieldPhase<4)return;
            fieldAutoIndex++;fieldPhase=0;
            if(fieldAutoIndex<fieldParts.Count)return;
            fieldAuto=false;activeMode="field open";stage="FIELD FORMATION COMPLETE";progress=1;fieldLast="Completed and settled "+fieldParts.Count+" isolated rigid bodies; native components unchanged.";Trace(fieldLast);
        }
        void FieldForce(FieldPart p)
        {
            if(!p.Held){p.Beam.enabled=false;return;}
            Vector3 delta=fieldOrigin+p.Goal-p.Body.position;
            // PD spring plus gravity compensation. No transform/velocity teleportation.
            Vector3 acceleration=Vector3.ClampMagnitude(36f*delta-10f*p.Body.linearVelocity-Physics.gravity,32f);
            p.Body.AddForce(acceleration,ForceMode.Acceleration);
            Quaternion error=Quaternion.Euler(0,p.Yaw,0)*Quaternion.Inverse(p.Body.rotation);
            if(error.w<0)error=new Quaternion(-error.x,-error.y,-error.z,-error.w);
            error.ToAngleAxis(out float angle,out var axis);
            if(angle>180)angle-=360;
            if(FieldFinite(axis)&&Mathf.Abs(angle)>.01f)p.Body.AddTorque(Vector3.ClampMagnitude(axis*(angle*Mathf.Deg2Rad*35f)-8f*p.Body.angularVelocity,35f),ForceMode.Acceleration);
            p.Beam.enabled=true;p.Beam.SetPosition(0,fieldOrigin+Vector3.up*.48f);p.Beam.SetPosition(1,Vector3.Lerp(fieldOrigin+Vector3.up*.48f,p.Body.position,.65f)+Vector3.up*.035f);p.Beam.SetPosition(2,p.Body.position);
        }
        IEnumerator FieldRun()
        {
            yield return null;float accumulator=0;
            while(FieldContext()&&fieldScene.IsValid()&&fieldScene.isLoaded&&fieldPhysics.IsValid()&&Time.unscaledTime<fieldDeadline){
                string failure=null;accumulator=Mathf.Min(accumulator+Time.unscaledDeltaTime,4*FieldStep);
                try{
                    // Check source identity and simulated envelope; no native collider queries.
                    foreach(var p in fieldParts){var v=p.Body?p.Body.position-fieldOrigin:Vector3.one*99;if(!p.Source||!p.Source.IsChildOf(fieldLayout)||!p.Source.gameObject.activeInHierarchy||!FieldFinite(v)||Mathf.Abs(v.x)>.65f||Mathf.Abs(v.z)>.53f||v.y<-.10f||v.y>.70f){failure="Source or isolated body left the validated envelope.";break;}}
                    if(failure==null&&ChronosTemporalTick(Time.unscaledDeltaTime))accumulator=0;
                    else while(failure==null&&accumulator>=FieldStep){if(fieldAuto)FieldAutoTick(FieldStep);foreach(var p in fieldParts)FieldForce(p);fieldPhysics.Simulate(FieldStep);ChronosAfterStep(FieldStep);accumulator-=FieldStep;}
                }catch(Exception e){failure="Local physics error: "+e.Message;}
                if(failure!=null){FieldClose(failure,true);yield break;}yield return null;
            }
            FieldClose("Field closed: context, safety, pause or session timeout.",true);
        }
        string FieldExecute(string c)
        {
            string block=FieldBlocker(c);if(block.Length>0)return block;
            if(c=="field"||c=="field plan"){
                var target=Selected();var meshes=new List<MeshRenderer>(FieldMeshLimit);
                string detail=!target?"Select an active component.":FieldMeshes(target,meshes,out var bounds)?"Selected: "+target.name+" / "+meshes.Count+" supported static meshes; normalized to 0.16 m. ":"Selected geometry cannot be copied within this workspace limit. ";
                if(FieldBusy)detail+="Current roster: "+fieldParts.Count+"/3. ";
                return "TELEKINETIC / PREVIEW ONLY: "+detail+"Open, add selected (max 3), next, lift/lower, left/right/forward/back, rotate, hold/release, auto formation, halt, status, close. Auto sequence: lift 0.30 m, transport to a marked lane, yaw 90 degrees, lower, release and verify settled. Local rigid-body copies only; no live circuit movement.";
            }
            if(c=="field self test")return FieldSelfTest();
            if(c=="field status"){
                if(!FieldBusy)return fieldLast;int i=fieldAuto?Mathf.Min(fieldAutoIndex,fieldParts.Count-1):fieldIndex;var sample=fieldParts[i];
                if(!sample.Body)return "Isolated body missing; session closing.";
                return fieldLast+" | "+stage+" | copies "+fieldParts.Count+"/3 | active "+(i+1)+" | held "+sample.Held+
                    " | position "+(sample.Body.position-fieldOrigin).ToString("F3")+" m | speed "+sample.Body.linearVelocity.magnitude.ToString("F3")+" m/s"+
                    (sample.Held?" | target error "+Vector3.Distance(sample.Body.position,fieldOrigin+sample.Goal).ToString("F3")+" m":"");
            }
            if(c=="field close"){FieldClose("Field closed by player; all isolated objects removed from display.");return fieldLast;}
            if(c=="field open"||(c=="field auto"&&!FieldBusy)){if(!FieldOpen(out var why))return why;if(c=="field auto")FieldAutoStart();return fieldLast;}
            if(c=="field auto"){FieldAutoStart();return fieldLast;}
            if(c=="field halt"){FieldAutoFail("halt requested; copies released under local gravity");return fieldLast;}
            if(c=="field add"){
                try{if(!FieldAdd(Selected(),out var why))return why;}catch(Exception e){FieldClose("Copy creation failed: "+e.Message);return fieldLast;}
                return fieldLast="Added isolated copy "+fieldParts.Count+"/3.";
            }
            if(c=="field next"){fieldIndex=(fieldIndex+1)%fieldParts.Count;activeTarget=fieldParts[fieldIndex].Source;ChronosRefreshTrail();return "Selected copy "+(fieldIndex+1);}
            var p=fieldParts[fieldIndex];if(c=="field release"){p.Held=false;return fieldLast="Force released; settling not yet verified.";}
            if(!p.Held){p.Goal=FieldClamp(p.Body.position-fieldOrigin);p.Yaw=p.Body.rotation.eulerAngles.y;p.Held=true;}
            switch(c){case "field lift":p.Goal+=Vector3.up*.08f;break;case "field lower":p.Goal-=Vector3.up*.08f;break;case "field left":p.Goal-=Vector3.right*.08f;break;case "field right":p.Goal+=Vector3.right*.08f;break;case "field forward":p.Goal+=Vector3.forward*.08f;break;case "field back":p.Goal-=Vector3.forward*.08f;break;case "field rotate":p.Yaw=Mathf.Repeat(p.Yaw+45,360);break;}
            p.Goal=FieldClamp(p.Goal);activeTarget=p.Source;stage="FIELD MANUAL / FORCE";activeMode="field open";progress=0;return fieldLast="Force target updated for copy "+(fieldIndex+1)+"; arrival not yet verified.";
        }
        static string FieldSelfTest()
        {
            int n=0;void Check(bool ok){if(ok)n++;}
            Check(FieldLane(0)==-.30f&&FieldLane(1)==0&&FieldLane(2)==.30f);Check(FieldClamp(new Vector3(9,9,-9))==new Vector3(.32f,.40f,-.23f));
            Check(FieldClamp(new Vector3(-9,-9,9))==new Vector3(-.32f,.12f,.23f));Check(FieldNear(Vector3.zero,new Vector3(.01f,0,0),.025f));
            Check(!FieldNear(Vector3.zero,new Vector3(.04f,0,0),.025f));Check(!FieldFinite(new Vector3(float.NaN,0,0)));Check(!FieldFinite(new Vector3(0,float.PositiveInfinity,0)));Check(FieldKnown("field auto")&&!FieldKnown("field teleport"));
            return "TELEKINETIC model self-test "+n+"/8. Does not test Unity collision, rendering or live motion.";
        }
        internal static bool FieldGuardAsk(SparkProExecutive source,string q,out string response)
        {
            response=null;var d=source?source.GetComponent<SparkSuperAbilityDirector>():null;if(!d||!d.FieldBusy)return false;
            if(q.StartsWith("spark ",StringComparison.Ordinal))q=q.Substring(6);
            if(q=="stop"||q=="emergency stop"||q=="return to idle"){d.FieldClose("Field closed by native stop request.");return false;}
            if(q=="ability cancel"){d.CancelOwned();response=d.fieldLast;return true;}
            if(q.StartsWith("ability chronos",StringComparison.Ordinal)){response=d.ChronosExecute(q.Substring(8));return true;}
            if(q.StartsWith("ability field",StringComparison.Ordinal)){response=d.FieldExecute(q.Substring(8));return true;}
            if(q=="ability status"){response=d.FieldExecute("field status");return true;}
            if(q=="stop speaking"||q=="mute microphone")return false;
            response="TELEKINETIC workspace active; close it before another Spark command.";return true;
        }
    }
}
