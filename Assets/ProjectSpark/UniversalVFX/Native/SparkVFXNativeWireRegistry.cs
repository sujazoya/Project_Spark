using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using AAAUI.VFX;
using ProjectSpark.Gameplay;
using ProjectSpark.Electrical;
namespace ProjectSpark.UniversalVFX.Native
{
    /// <summary>Optional extra wire layer. Existing mesh and native electrical glow are never modified.</summary>
    [DisallowMultipleComponent,DefaultExecutionOrder(250)]
    public sealed class SparkVFXNativeWireRegistry : MonoBehaviour
    {
        public SparkWireRegistry registry;
        public SparkElectricalSolver solver;
        public SparkVFXService service;
        public bool enableOverlay=false; public bool skipNativeGlow=true;
        [Range(1,128)]public int maxWires=24;
        [Range(.05f,.5f)]public float refreshInterval=.12f;
        [Min(.001f)]public float width=.035f;
        [Min(.00001f)]public float referenceAmps=.1f;
        [Min(.000001f)]public float deadband=.00001f;
        [Min(.01f)]public float endpointTolerance=.3f;
        readonly Dictionary<SignalPath,Entry> entries=new Dictionary<SignalPath,Entry>();
        readonly HashSet<SignalPath> seen=new HashSet<SignalPath>();readonly List<SignalPath> remove=new List<SignalPath>();
        SparkWireRegistry bound;float next;
        sealed class Entry{public SignalPathMesh mesh;public SignalWireCurrentFeedback feedback;public SparkVFXWire overlay;public SparkWireRecord record;}
        private const int MaxRetainedOverlays=8;
        private readonly Stack<SparkVFXWire> visualPool=new Stack<SparkVFXWire>(MaxRetainedOverlays);
        public int OverlayCount=>entries.Count;
        public int PooledOverlayCount=>visualPool.Count;
        public int OverlayCreated{get;private set;}
        public int OverlayReused{get;private set;}

        SparkVFXWire AcquireOverlay()
        {
            SparkVFXWire fx=null;
            while(visualPool.Count>0 && !fx)fx=visualPool.Pop();
            if(!fx)
            {
                var g=new GameObject("Spark independent wire flow");
                g.transform.SetParent(transform,false);
                var lr=g.AddComponent<LineRenderer>();lr.enabled=false;lr.shadowCastingMode=ShadowCastingMode.Off;
                lr.receiveShadows=false;lr.alignment=LineAlignment.View;lr.numCornerVertices=2;lr.numCapVertices=2;
                fx=g.AddComponent<SparkVFXWire>();fx.overlay=lr;OverlayCreated++;
            }
            else OverlayReused++;
            fx.Clear();fx.material=service.database.wireMaterial;fx.trackMovingPath=false;
            fx.width=width;fx.referenceAmps=referenceAmps;fx.deadband=deadband;
            if(!fx.gameObject.activeSelf)fx.gameObject.SetActive(true);
            return fx;
        }
        void ReleaseOverlay(SparkVFXWire fx,bool retain)
        {
            if(!fx)return;
            fx.Clear();
            if(fx.overlay)fx.overlay.positionCount=0;
            fx.gameObject.SetActive(false);
            if(retain && visualPool.Count<MaxRetainedOverlays)visualPool.Push(fx);
            else Destroy(fx.gameObject);
        }
        void OnEnable(){bound=registry;if(bound)bound.WiresChanged+=Changed;next=0;}
        void OnDisable(){if(bound)bound.WiresChanged-=Changed;bound=null;ClearAll();}
        void Changed(){next=0;}
        void LateUpdate(){if(!enableOverlay||!bound||!bound.isActiveAndEnabled||!service||!service.isActiveAndEnabled||!service.database||!service.database.wireMaterial){if(entries.Count>0||visualPool.Count>0)ClearAll();return;}
            if(!solver||!solver.isActiveAndEnabled||solver.IsDirty||solver.IsSolving||solver.LatestSolveResult==null){foreach(var pair in entries)if(pair.Value.overlay)pair.Value.overlay.Clear();return;}
            // Reading validity is checked every frame; allocation-bearing route snapshots only at the interval.
            foreach(var pair in entries){var x=pair.Value;if(!x.overlay)continue;if(!Valid(x)||Mathf.Abs(x.feedback.SignedCurrentAmps)<=deadband)x.overlay.Clear();}
            if(Time.unscaledTime<next)return;int pressure=ProjectSpark.CircuitGate.SparkCircuitGate.PresentationPressure;
            next=Time.unscaledTime+Mathf.Max(.05f,refreshInterval)*(pressure==2?2f:pressure==1?1.5f:1f);Reconcile();
        }
        bool Valid(Entry x)=>x.record!=null&&x.record.IsElectricallyConnected&&x.record.TerminalA&&x.record.TerminalB&&x.mesh&&x.mesh.isActiveAndEnabled&&x.feedback&&x.feedback.isActiveAndEnabled&&x.feedback.IsBound&&x.feedback.ConnectionId==x.record.ConnectionId&&x.feedback.HasReading;
        void Reconcile(){seen.Clear();int limit=Mathf.Clamp(maxWires,1,128);if(service.quality)limit=Mathf.Min(limit,Mathf.Max(1,service.quality.maxEffects/2));
            int pressure=Mathf.Max(ProjectSpark.CircuitGate.SparkCircuitGate.PresentationPressure,ProjectSpark.CircuitGate.SparkCircuitGate.GpuPressure);
            // Only decorative independent flow overlays, never native electrical glow.
            if(pressure>0)limit=Mathf.Max(1,Mathf.FloorToInt(limit*(pressure==2 ? 0.50f : 0.75f)));
            var records=bound.Wires;for(int i=0;i<records.Count&&seen.Count<limit;i++){var record=records[i];if(record==null||!record.Path||!record.IsElectricallyConnected||!record.Path.gameObject.activeInHierarchy)continue;var path=record.Path;var nativeGlow=path.GetComponent<SignalWireElectricalGlow>();if(skipNativeGlow&&nativeGlow&&nativeGlow.isActiveAndEnabled)continue;var mesh=path.GetComponent<SignalPathMesh>();var fb=path.GetComponent<SignalWireCurrentFeedback>();if(!mesh||!fb||!fb.HasReading||!fb.IsBound||fb.ConnectionId!=record.ConnectionId||Mathf.Abs(fb.SignedCurrentAmps)<=deadband)continue;
                if(!entries.TryGetValue(path,out var x)||!x.overlay)
                {x=new Entry{mesh=mesh,feedback=fb,overlay=AcquireOverlay()};entries[path]=x;}
                x.record=record;x.mesh=mesh;x.feedback=fb;seen.Add(path);if(!Valid(x)){x.overlay.Clear();continue;}var points=mesh.GetRenderedCenterline();if(points==null||points.Length<2){x.overlay.Clear();continue;}
                // Orient the native rendered path to the circuit's A/B endpoints. Ambiguous or distant endpoints fail closed.
                Vector3 a=record.TerminalA.transform.position,b=record.TerminalB.transform.position;float tolerance=Mathf.Max(.01f,endpointTolerance);int last=points.Length-1;
                float f0=Vector3.Distance(points[0],a),f1=Vector3.Distance(points[last],b),r0=Vector3.Distance(points[0],b),r1=Vector3.Distance(points[last],a);
                bool forward=f0<=tolerance&&f1<=tolerance,reverse=r0<=tolerance&&r1<=tolerance;
                if(forward==reverse){x.overlay.Clear();continue;}if(reverse)System.Array.Reverse(points);x.overlay.SetPath(points);x.overlay.Publish(fb.SignedCurrentAmps,true);
            }
            remove.Clear();foreach(var pair in entries)if(!pair.Key||!seen.Contains(pair.Key))remove.Add(pair.Key);foreach(var key in remove){var x=entries[key];ReleaseOverlay(x.overlay,true);entries.Remove(key);}
        }
        void ClearAll()
        {
            foreach(var pair in entries)ReleaseOverlay(pair.Value.overlay,false);
            entries.Clear();seen.Clear();remove.Clear();
            while(visualPool.Count>0)ReleaseOverlay(visualPool.Pop(),false);
        }
    }
}
