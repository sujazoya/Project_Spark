#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.Profiling;
namespace ProjectSpark.UIBakerOmega.Editor
{
    internal static class SparkUIOmegaSnapshot
    {
        [MenuItem("Tools/Project Spark/UI Baker Omega/01 Capture UI snapshot (Play Mode)")]
        static void Capture()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[SparkUIOmega] Enter Play Mode before capturing."); return; }
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var rows = new StringBuilder("scene,canvas_path,active,rects,graphics,buttons,raycasters\n");
            int count=0, active=0;
            foreach (var canvas in Resources.FindObjectsOfTypeAll<Canvas>())
            {
                if (!canvas || !canvas.gameObject.scene.IsValid() || !canvas.gameObject.scene.isLoaded) continue;
                count++; if (canvas.isActiveAndEnabled) active++;
                // Nested canvases counted independently; subtree component totals may overlap.
                var path = canvas.name;
                for (var t=canvas.transform.parent; t; t=t.parent) path=t.name+"/"+path;
                rows.Append(Q(canvas.gameObject.scene.name)).Append(',').Append(Q(path)).Append(',')
                    .Append(canvas.isActiveAndEnabled).Append(',')
                    .Append(canvas.GetComponentsInChildren<RectTransform>(true).Length).Append(',')
                    .Append(canvas.GetComponentsInChildren<Graphic>(true).Length).Append(',')
                    .Append(canvas.GetComponentsInChildren<Button>(true).Length).Append(',')
                    .Append(canvas.GetComponentsInChildren<GraphicRaycaster>(true).Length).Append('\n');
            }
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../Reports/SparkUIBakerOmega/Snapshots"));
            Directory.CreateDirectory(folder);
            var stem=DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            File.WriteAllText(Path.Combine(folder,stem+"_Canvases.csv"),rows.ToString());
            File.WriteAllText(Path.Combine(folder,stem+"_Summary.txt"),$"scene={SceneManager.GetActiveScene().name}\ncanvas_count={count}\nactive_canvas_count={active}\nallocated_bytes={Profiler.GetTotalAllocatedMemoryLong()}\nreserved_bytes={Profiler.GetTotalReservedMemoryLong()}\nsnapshot_ms={timer.Elapsed.TotalMilliseconds:F3}\nEditor only; nested canvas subtree counts overlap. Memory is process-wide Unity allocator data, not Android PSS.\n");
            Debug.Log("[SparkUIOmega] Snapshot saved: "+folder+"/"+stem);
        }
        static string Q(string s) => "\""+s.Replace("\"","\"\"")+"\"";
    }
}
#endif
