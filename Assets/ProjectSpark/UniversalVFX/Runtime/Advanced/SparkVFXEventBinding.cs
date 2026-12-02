using System;using System.Reflection;using UnityEngine;
namespace ProjectSpark.UniversalVFX {
    /// <summary>Explicit public native event subscription. Only supported signatures bind. No native method is invoked.</summary>
    public sealed class SparkVFXEventBinding:MonoBehaviour {
        public MonoBehaviour source;public string eventName;public SparkVFXEventRouter router;public SparkVFXStateChannel stateChannel;public string fixedState;public bool useStringPayloadAsState=true;
        public string Status{get;private set;}="Not bound";MonoBehaviour bound;EventInfo info;Delegate callback;
        void OnEnable()=>Bind();
        public void Bind(){Unbind();if(!source||string.IsNullOrEmpty(eventName))return;try{bound=source;info=bound.GetType().GetEvent(eventName,BindingFlags.Public|BindingFlags.Instance);if(info==null)throw new InvalidOperationException("Public event not found");foreach(var name in new[]{nameof(NoArgs),nameof(StringArg),nameof(BoolArg),nameof(FloatArg),nameof(ComponentArg),nameof(ComponentPair)}){var method=GetType().GetMethod(name,BindingFlags.NonPublic|BindingFlags.Instance);callback=Delegate.CreateDelegate(info.EventHandlerType,this,method,false);if(callback!=null)break;}if(callback==null)throw new InvalidOperationException("Unsupported event signature; use explicit UnityEvent or typed adapter");info.AddEventHandler(bound,callback);Status="Bound: "+info.EventHandlerType;}catch(Exception e){Unbind();Status=e.Message;Debug.LogWarning("[Spark VFX] "+Status,this);}}
        bool Ready=>isActiveAndEnabled&&bound&&bound.isActiveAndEnabled;
        void Fire(string payload=null){if(!Ready)return;if(router)router.Trigger();if(stateChannel){string value=useStringPayloadAsState&&!string.IsNullOrEmpty(payload)?payload:fixedState;if(!string.IsNullOrEmpty(value))stateChannel.Publish(value);}}
        [UnityEngine.Scripting.Preserve]void NoArgs()=>Fire();[UnityEngine.Scripting.Preserve]void StringArg(string s)=>Fire(s);[UnityEngine.Scripting.Preserve]void BoolArg(bool value)=>Fire();[UnityEngine.Scripting.Preserve]void FloatArg(float value)=>Fire();[UnityEngine.Scripting.Preserve]void ComponentArg(Component value)=>Fire();[UnityEngine.Scripting.Preserve]void ComponentPair(Component a,Component b)=>Fire();
        void Unbind(){if(bound&&info!=null&&callback!=null){try{info.RemoveEventHandler(bound,callback);}catch(Exception e){Debug.LogWarning(e.Message,this);}}bound=null;info=null;callback=null;Status="Not bound";}
        void OnDisable(){Unbind();if(router)router.Stop();if(stateChannel)stateChannel.ResetState();}
    }
}
