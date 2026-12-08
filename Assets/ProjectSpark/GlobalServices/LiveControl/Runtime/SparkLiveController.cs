using UnityEngine;
namespace ProjectSpark.GlobalServices.LiveControl {
 [DisallowMultipleComponent] public sealed class SparkLiveController:MonoBehaviour {
  public TextAsset localCandidate; public bool isolatedPreview; public int buildCode=1;
  public SparkLiveSession Session{get;}=new SparkLiveSession();
  public bool StageLocal(){return localCandidate!=null&&Session.Stage(localCandidate.text,SparkLivePolicy.Now);}
  public bool ApplyPreview()=>Session.Apply(SparkLivePolicy.Now,isolatedPreview&&Application.isEditor);
  public bool RollbackPreview()=>Session.Rollback(SparkLivePolicy.Now,isolatedPreview&&Application.isEditor);
  public SparkLiveConfig Effective=>Session.Effective(SparkLivePolicy.Now);
 }
}
