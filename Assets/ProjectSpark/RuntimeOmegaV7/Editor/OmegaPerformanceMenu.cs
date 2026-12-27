#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace ProjectSpark.RuntimeOmega.Editor
{
    public static class OmegaPerformanceMenu
    {
        private const string Menu="Tools/Project Spark/Runtime Omega V7/";
        [MenuItem("Project Spark/Adaptive Runtime/V5 - Start 180s Gameplay Capture")]
        private static void StartV5()=>OmegaPerformanceProbe.Launch(false,180);
        [MenuItem("Project Spark/Adaptive Runtime/V5 - Stop and Export Capture")]
        private static void StopV5(){if(OmegaPerformanceProbe.Current)OmegaPerformanceProbe.Current.Finish("manual_stop");}
        [MenuItem("Project Spark/Adaptive Runtime/V5 - Open Reports")]
        private static void ReportsV5(){string p=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"../Reports/SparkAdaptiveRuntimeV5"));System.IO.Directory.CreateDirectory(p);EditorUtility.RevealInFinder(p);}

        [MenuItem(Menu+"01 Start gameplay capture (180 seconds)")]
        private static void Start()=>OmegaPerformanceProbe.Launch(false,180);
        [MenuItem(Menu+"02 Mark gameplay checkpoint")]
        private static void Mark(){if(OmegaPerformanceProbe.Current)OmegaPerformanceProbe.Current.Mark("manual_checkpoint");}
        [MenuItem(Menu+"03 Stop and export capture")]
        private static void Stop(){if(OmegaPerformanceProbe.Current)OmegaPerformanceProbe.Current.Finish("manual_stop");}
        [MenuItem(Menu+"04 Run isolated synthetic stress")]
        private static void Stress()=>OmegaPerformanceProbe.Launch(true,45);
        [MenuItem(Menu+"05 Open reports")]
        private static void Reports(){string p=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"../Reports/SparkAdaptiveRuntimeV5"));System.IO.Directory.CreateDirectory(p);EditorUtility.RevealInFinder(p);}
    }
}
#endif
