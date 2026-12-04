using UnityEngine;
namespace ProjectSpark.FinalCharacter
{
    [DisallowMultipleComponent] public sealed class SparkFinalFaceSignals:MonoBehaviour
    {
        public enum Signal{None,Working,Measurement,Question,Blocked,Warning,Critical,VerifiedSuccess}
        public Signal Current{get;private set;} public string Source{get;private set;} public int Priority{get;private set;}
        float expiry;Object owner;
        public bool Publish(Object authoritativeOwner,Signal signal,int priority,float duration){if(!authoritativeOwner||signal==Signal.None||duration<=0)return false;if(owner&&Time.unscaledTime<expiry&&priority<Priority)return false;owner=authoritativeOwner;Source=owner.name;Current=signal;Priority=priority;expiry=Time.unscaledTime+duration;return true;}
        public void Clear(Object authoritativeOwner){if(owner==authoritativeOwner){owner=null;Current=Signal.None;Priority=0;Source=null;}}
        void Update(){if(Current!=Signal.None&&(!owner||Time.unscaledTime>=expiry)){owner=null;Current=Signal.None;Priority=0;Source=null;}}
    }
}
