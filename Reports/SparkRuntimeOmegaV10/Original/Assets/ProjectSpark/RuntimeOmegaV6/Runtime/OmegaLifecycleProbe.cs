#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using ProjectSpark.AI.Tutorial;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.RuntimeOmega;
namespace ProjectSpark.RuntimeOmega
{
    public sealed class OmegaLifecycleProbe : MonoBehaviour
    {
        private IEnumerator Start()
        {
            var original = SceneManager.GetActiveScene();
            var ghostRoot = new GameObject("Omega V6 tutorial visual probe");
            var ghost = ghostRoot.AddComponent<SparkTutorialGhostDemonstrator>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var show = typeof(SparkTutorialGhostDemonstrator).GetMethod("Show",flags);
            var hide = typeof(SparkTutorialGhostDemonstrator).GetMethod("Hide",flags);
            var canvasField = typeof(SparkTutorialGhostDemonstrator).GetField("canvas",flags);
            bool lazy = canvasField.GetValue(ghost)==null;
            show.Invoke(ghost,null);
            var first = canvasField.GetValue(ghost) as Canvas;
            hide.Invoke(ghost,null);
            show.Invoke(ghost,null);
            bool reused = first && ReferenceEquals(first,canvasField.GetValue(ghost));
            var next = SceneManager.CreateScene("OmegaV6Temporary");
            int scoped=0, owner=0, fresh=0;
            bool a=OmegaFrameScheduler.TrySchedule(this,"scoped",OmegaPriority.Normal,()=>{scoped++;return true;},OmegaWorkScope.ActiveScene);
            bool b=OmegaFrameScheduler.TrySchedule(this,"owner",OmegaPriority.Normal,()=>{owner++;return true;});
            bool mismatch=!OmegaFrameScheduler.TrySchedule(this,"owner",OmegaPriority.Normal,()=>true,OmegaWorkScope.ActiveScene);
            bool changed=SceneManager.SetActiveScene(next);
            bool ghostReleased = canvasField.GetValue(ghost)==null;
            Destroy(ghostRoot);
            bool c=OmegaFrameScheduler.TrySchedule(this,"fresh",OmegaPriority.Normal,()=>{fresh++;return true;},OmegaWorkScope.ActiveScene);
            for(int i=0;i<12;i++)yield return null;
            bool restored=SceneManager.SetActiveScene(original);
            var unload=SceneManager.UnloadSceneAsync(next);
            if(unload!=null)yield return unload;
            bool ok=a&&b&&c&&mismatch&&changed&&restored&&scoped==0&&owner==1&&fresh==1&&lazy&&reused&&ghostReleased;
            if(ok)Debug.Log("[SparkRuntimeOmegaV6] SELF_TEST PASS scopedCancelled=0 ownerExecuted=1 newContextExecuted=1 scopeMismatchRejected=True ghostLazy=True ghostReused=True ghostReleased=True");
            else Debug.LogError($"[SparkRuntimeOmegaV6] SELF_TEST FAIL a={a} b={b} c={c} mismatch={mismatch} changed={changed} restored={restored} scoped={scoped} owner={owner} fresh={fresh} lazy={lazy} reused={reused} ghostReleased={ghostReleased}");
            Destroy(gameObject);
        }
        private void OnDestroy(){OmegaFrameScheduler.CancelOwner(this);}
    }
}
#endif
