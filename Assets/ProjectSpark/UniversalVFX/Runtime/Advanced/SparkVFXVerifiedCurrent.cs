using System;using System.Reflection;using UnityEngine;
namespace ProjectSpark.UniversalVFX {
    /// <summary>Read-only adapter to the source-evidenced SparkElectricalSolver API. Sign is native, not reinterpreted.</summary>
    public sealed class SparkVFXVerifiedCurrent : MonoBehaviour {
        public MonoBehaviour solver,component;public SparkVFXService service;public Transform anchor;public string activeEffect="electrical.current_flow";
        [Min(.000001f)]public float referenceAmps=.1f, deadband=.00001f;
        public bool HasReading{get;private set;} public float Amps{get;private set;}public string Status{get;private set;}="Not bound";
        MonoBehaviour bound;EventInfo complete,fail;Delegate onComplete,onFail;MethodInfo read;readonly object[] args=new object[2];SparkVFXHandle effect;
        void OnEnable()=>Bind();
        public void Bind(){Unbind();if(!solver||!component)return;bound=solver;try{var type=solver.GetType();foreach(var m in type.GetMethods(BindingFlags.Public|BindingFlags.Instance)){if(m.Name!="TryCalculateComponentCurrent"||m.ReturnType!=typeof(bool))continue;var p=m.GetParameters();if(p.Length==2&&p[0].ParameterType.IsInstanceOfType(component)&&p[1].IsOut&&p[1].ParameterType==typeof(float).MakeByRefType()){read=m;break;}}complete=type.GetEvent("SolveCompleted");fail=type.GetEvent("SolveFailed");if(read==null||complete==null||fail==null)throw new InvalidOperationException("Compatible solver API not found");onComplete=Delegate.CreateDelegate(complete.EventHandlerType,this,GetType().GetMethod(nameof(Refresh),BindingFlags.NonPublic|BindingFlags.Instance));onFail=Delegate.CreateDelegate(fail.EventHandlerType,this,GetType().GetMethod(nameof(Clear),BindingFlags.NonPublic|BindingFlags.Instance));complete.AddEventHandler(bound,onComplete);fail.AddEventHandler(bound,onFail);Status="Bound";Refresh();}catch(Exception e){Unbind();Status=e.Message;Debug.LogWarning("[Spark VFX] "+Status,this);}}
        [UnityEngine.Scripting.Preserve]void Refresh(){if(!bound||!bound.isActiveAndEnabled||!component||!component.isActiveAndEnabled||read==null){Clear();return;}try{args[0]=component;args[1]=0f;bool ok=(bool)read.Invoke(bound,args);float value=ok?(float)args[1]:0;if(!ok||float.IsNaN(value)||float.IsInfinity(value)){Clear();return;}HasReading=true;Amps=value;if(Mathf.Abs(value)<=deadband){effect.Stop();return;}if(service){float intensity=Mathf.Clamp(Mathf.Abs(value)/Mathf.Max(referenceAmps,.000001f),0,4);if(!effect.IsAlive){var t=anchor?anchor:transform;effect=service.Play(activeEffect,t.position,t,intensity);}else effect.SetIntensity(intensity);}}catch(Exception e){Clear();Status=e.Message;}}
        [UnityEngine.Scripting.Preserve]void Clear(){HasReading=false;Amps=0;effect.Stop();}
        void LateUpdate(){if(!bound||!bound.isActiveAndEnabled||!component||!component.isActiveAndEnabled)Clear();}
        void Unbind(){if(bound){try{if(complete!=null&&onComplete!=null)complete.RemoveEventHandler(bound,onComplete);if(fail!=null&&onFail!=null)fail.RemoveEventHandler(bound,onFail);}catch(Exception e){Debug.LogWarning(e.Message,this);}}bound=null;complete=null;fail=null;onComplete=null;onFail=null;read=null;Clear();Status="Not bound";}
        void OnDisable()=>Unbind();
    }
}
