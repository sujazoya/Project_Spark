using UnityEngine;
namespace ProjectSpark.UniversalVFX
{
    /// <summary>Isolated authored preview. Does not use or modify the electrical solver.</summary>
    public sealed class SparkVFXShowcase : MonoBehaviour
    {
        public SparkVFXService service;public Transform anchor;public string category="All";
        int qualityIndex;public SparkVFXRuntimeChecks checks;float intensity=1;SparkVFXHandle handle;Vector2 scroll;
        void OnGUI(){if(!service||!service.database||service.database.effects==null)return;var db=service.database;GUILayout.BeginArea(new Rect(12,12,Mathf.Min(370,Screen.width-24),Mathf.Min(610,Screen.height-24)),GUI.skin.box);GUILayout.Label("PROJECT SPARK | VFX LAB — authored preview only");GUILayout.Label(category+" | active: "+service.ActiveCount+" | particles reserved: "+service.ReservedParticles);intensity=GUILayout.HorizontalSlider(intensity,0,4);GUILayout.Label("Visual intensity: "+intensity.ToString("F2"));if(db.qualities!=null&&db.qualities.Length>0){if(GUILayout.Button("Quality: "+(service.quality?service.quality.name:"Default"))){qualityIndex=(qualityIndex+1)%db.qualities.Length;service.SetQuality(db.qualities[qualityIndex]);}}if(checks){GUILayout.Label(checks.LastResult);if(GUILayout.Button("Run isolated lifecycle checks"))checks.Run();}if(GUILayout.Button("Burst stress: 100 requests")){for(int k=0;k<100;k++){var pos=(anchor?anchor.position:Vector3.zero)+new Vector3((k%10-4.5f)*.18f,(k/10-4.5f)*.18f,0);service.Play("interaction.select",pos,null,intensity);}}if(GUILayout.Button("Stop all")){service.StopAll();}scroll=GUILayout.BeginScrollView(scroll);for(int i=0;i<db.effects.Length;i++){var e=db.effects[i];if(!e || (category!="All" && e.category!=category))continue;if(GUILayout.Button(e.id)){handle.Stop();handle=service.Play(e,anchor?anchor.position:Vector3.zero,null,intensity);}}GUILayout.EndScrollView();GUILayout.EndArea();}
        void OnDisable()=>handle.Stop();
    }
}
