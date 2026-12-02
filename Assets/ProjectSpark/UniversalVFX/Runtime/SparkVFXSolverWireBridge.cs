using System;
using System.Reflection;
using UnityEngine;
namespace ProjectSpark.UniversalVFX
{
    /// <summary>Opt-in only: use the actual native wire electrical component and A-to-B path.</summary>
    public sealed class SparkVFXSolverWireBridge : MonoBehaviour
    {
        public MonoBehaviour solver,wireComponent;
        public SparkVFXWire visual;
        public bool reverseNativeSign;
        EventInfo completed,failed;Delegate completedHandler,failedHandler;MethodInfo current;MonoBehaviour bound;readonly object[] args=new object[2];
        void OnEnable(){Bind();}
        public void Bind(){Unbind();if(!solver||!wireComponent||!visual)return;bound=solver;try{var type=bound.GetType();foreach(var m in type.GetMethods(BindingFlags.Public|BindingFlags.Instance)){if(m.Name!="TryCalculateComponentCurrent"||m.ReturnType!=typeof(bool))continue;var p=m.GetParameters();if(p.Length==2&&p[0].ParameterType.IsInstanceOfType(wireComponent)&&p[1].IsOut&&p[1].ParameterType==typeof(float).MakeByRefType()){current=m;break;}}completed=type.GetEvent("SolveCompleted");failed=type.GetEvent("SolveFailed");if(current==null||completed==null||failed==null)throw new InvalidOperationException("Native solve/current API unavailable");completedHandler=Delegate.CreateDelegate(completed.EventHandlerType,this,GetType().GetMethod(nameof(Publish),BindingFlags.NonPublic|BindingFlags.Instance));failedHandler=Delegate.CreateDelegate(failed.EventHandlerType,this,GetType().GetMethod(nameof(Clear),BindingFlags.NonPublic|BindingFlags.Instance));completed.AddEventHandler(bound,completedHandler);failed.AddEventHandler(bound,failedHandler);Publish();}catch(Exception e){Unbind();Debug.LogWarning("[Spark VFX] Wire bridge not bound: "+e.Message,this);}}
        [UnityEngine.Scripting.Preserve] void Publish(){if(!bound||!bound.isActiveAndEnabled||!wireComponent||!wireComponent.isActiveAndEnabled||!visual||current==null){Clear();return;}try{args[0]=wireComponent;args[1]=0f;bool valid=(bool)current.Invoke(bound,args);float amps=valid?(float)args[1]:0;visual.RefreshPath();visual.Publish(reverseNativeSign?-amps:amps,valid);}catch(Exception e){Clear();Debug.LogWarning("[Spark VFX] Current unavailable: "+e.Message,this);}}
        [UnityEngine.Scripting.Preserve] void Clear(){if(visual)visual.Clear();}
        void Unbind(){if(bound){try{if(completed!=null&&completedHandler!=null)completed.RemoveEventHandler(bound,completedHandler);if(failed!=null&&failedHandler!=null)failed.RemoveEventHandler(bound,failedHandler);}catch(Exception e){Debug.LogWarning("[Spark VFX] Wire unbind: "+e.Message,this);}}bound=null;completed=null;failed=null;completedHandler=null;failedHandler=null;current=null;Clear();}
        void LateUpdate(){if(!bound||!bound.isActiveAndEnabled||!wireComponent||!wireComponent.isActiveAndEnabled)Clear();}
        void OnDisable()=>Unbind();
    }
}
