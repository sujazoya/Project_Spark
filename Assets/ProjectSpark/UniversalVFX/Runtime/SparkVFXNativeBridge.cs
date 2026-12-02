using System;
using System.Reflection;
using UnityEngine;
namespace ProjectSpark.UniversalVFX
{
    /// <summary>Optional guarded bindings; no compile-time dependency on native Spark assemblies.</summary>
    public sealed class SparkVFXNativeBridge : MonoBehaviour
    {
        public SparkVFXService service;public MonoBehaviour selectionController,solver;
        public bool selectionPulse=true,solverStatusPulse=false;
        public Transform diagnosticAnchor;
        EventInfo selectEvent,completedEvent,failedEvent;Delegate selectHandler,completedHandler,failedHandler;
        MonoBehaviour boundSelection,boundSolver;SparkVFXHandle selection,diagnostic;
        public string BindingStatus{get;private set;}="Not bound";
        void OnEnable()=>Bind();
        public void Bind(){Unbind();boundSelection=selectionController;boundSolver=solver;
            bool a=TryBind(boundSelection,"SelectionChanged",nameof(OnSelection),out selectEvent,out selectHandler);
            bool b=TryBind(boundSolver,"SolveCompleted",nameof(OnCompleted),out completedEvent,out completedHandler);
            bool c=TryBind(boundSolver,"SolveFailed",nameof(OnFailed),out failedEvent,out failedHandler);
            BindingStatus=$"Selection={a}; SolveCompleted={b}; SolveFailed={c}";}
        bool TryBind(MonoBehaviour src,string name,string callback,out EventInfo ev,out Delegate handler){ev=null;handler=null;if(!src)return false;try{ev=src.GetType().GetEvent(name,BindingFlags.Public|BindingFlags.Instance);if(ev==null)return false;var method=GetType().GetMethod(callback,BindingFlags.NonPublic|BindingFlags.Instance);handler=Delegate.CreateDelegate(ev.EventHandlerType,this,method,false);if(handler==null)return false;ev.AddEventHandler(src,handler);return true;}catch(Exception e){Debug.LogWarning("[Spark VFX] Binding skipped: "+name+" "+e.Message,this);ev=null;handler=null;return false;}}
        [UnityEngine.Scripting.Preserve] void OnSelection(Component previous,Component next){selection.Stop();if(selectionPulse && service && next)selection=service.Play("interaction.select",next.transform.position,next.transform);}
        [UnityEngine.Scripting.Preserve] void OnCompleted(){diagnostic.Stop();if(solverStatusPulse && service && diagnosticAnchor)diagnostic=service.Play("electrical.solve_completed",diagnosticAnchor.position,diagnosticAnchor);}
        [UnityEngine.Scripting.Preserve] void OnFailed(){diagnostic.Stop();if(solverStatusPulse && service && diagnosticAnchor)diagnostic=service.Play("electrical.solve_failed",diagnosticAnchor.position,diagnosticAnchor);}
        static void Remove(MonoBehaviour src,EventInfo ev,Delegate handler){if(src && ev!=null && handler!=null)try{ev.RemoveEventHandler(src,handler);}catch(Exception e){Debug.LogWarning("[Spark VFX] Unbind: "+e.Message);}}
        public void Unbind(){Remove(boundSelection,selectEvent,selectHandler);Remove(boundSolver,completedEvent,completedHandler);Remove(boundSolver,failedEvent,failedHandler);boundSelection=null;boundSolver=null;selectHandler=completedHandler=failedHandler=null;selectEvent=completedEvent=failedEvent=null;selection.Stop();diagnostic.Stop();BindingStatus="Not bound";}
        void OnDisable()=>Unbind();
    }
}
