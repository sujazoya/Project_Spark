#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using UnityEngine;
namespace ProjectSpark.RuntimeOmega
{
    public sealed class OmegaSchedulerSelfTest : MonoBehaviour
    {
        private IEnumerator Start()
        {
            int single=0, multi=0, cancelled=0, dead=0, nested=0, lastFrame=-1;
            bool distinctFrames=true;
            bool a=OmegaFrameScheduler.TrySchedule(this,"single",OmegaPriority.Interactive,()=>{single++;return true;});
            bool b=OmegaFrameScheduler.TrySchedule(this,"single",OmegaPriority.Interactive,()=>{single+=100;return true;});
            bool c=OmegaFrameScheduler.TrySchedule(this,"multi",OmegaPriority.Normal,()=>{
                if(lastFrame==Time.frameCount)distinctFrames=false;lastFrame=Time.frameCount;return ++multi==3;
            });
            bool d=OmegaFrameScheduler.TrySchedule(this,"cancel",OmegaPriority.Background,()=>{cancelled++;return true;});
            OmegaFrameScheduler.Cancel(this,"cancel");
            var probe=new GameObject("Omega test disabled owner");
            var owner=probe.AddComponent<AudioSource>(); owner.playOnAwake=false;
            bool e=OmegaFrameScheduler.TrySchedule(owner,"disabled",OmegaPriority.Normal,()=>{dead++;return true;});
            owner.enabled=false;
            System.Func<bool> follow=null;
            follow=()=>{nested++;if(nested==1)OmegaFrameScheduler.TrySchedule(this,"follow",OmegaPriority.Normal,follow);return true;};
            bool f=OmegaFrameScheduler.TrySchedule(this,"follow",OmegaPriority.Normal,follow);
            for(int i=0;i<180 && (single!=1 || multi!=3 || nested!=2);i++)yield return null;
            yield return null;
            bool pass=a&&b&&c&&d&&e&&f&&single==1&&multi==3&&cancelled==0&&dead==0&&nested==2&&distinctFrames;
            string result=$"[SparkRuntimeOmegaV3] SELF_TEST {(pass?"PASS":"FAIL")} single={single} multi={multi} cancelledExecuted={cancelled} disabledExecuted={dead} reentrant={nested} distinctFrames={distinctFrames}";
            if(pass)Debug.Log(result);else Debug.LogError(result);
            Debug.Log(OmegaFrameScheduler.Snapshot());
            Destroy(probe);Destroy(gameObject);
        }
        private void OnDestroy(){OmegaFrameScheduler.CancelOwner(this);}
    }
}
#endif
