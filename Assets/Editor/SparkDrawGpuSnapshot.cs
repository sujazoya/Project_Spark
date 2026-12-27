using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UI;

namespace ProjectSpark.DrawGpuDiagnostics
{
    // Explicit snapshots only: no Update callback, no resource writes.
    internal static class SparkDrawGpuSnapshot
    {
        const int RowLimit = 1024;
        static string Csv(object value)
        {
            var s = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "";
            // Avoid spreadsheet formula interpretation of imported object names.
            if (s.Length > 0 && "=+-@".IndexOf(s[0]) >= 0) s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";
        }
        static void Row(StringBuilder b, params object[] fields)
        {
            for (int i = 0; i < fields.Length; i++)
            { if (i != 0) b.Append(','); b.Append(Csv(fields[i])); }
            b.AppendLine();
        }
        static string ObjectPath(Component c)
        {
            string path = c.name;
            var t = c.transform.parent;
            for (int i = 0; t && i < 32; i++, t = t.parent) path = t.name + "/" + path;
            return path;
        }
        static bool SceneObject(Component c) => c && c.gameObject.scene.IsValid() && c.gameObject.scene.isLoaded && !EditorUtility.IsPersistent(c);
        static int Target(Texture t) => t ? t.GetInstanceID() : 0;
        static float Alpha(Component c)
        {
            float alpha=1f;
            foreach (var group in c.GetComponentsInParent<CanvasGroup>(true))
            {
                if (!group.isActiveAndEnabled) continue;
                alpha *= group.alpha;
                if (group.ignoreParentGroups) break;
            }
            return alpha;
        }

        [MenuItem("Project Spark/Draw GPU Diagnostics/Capture resource snapshot")]
        static void Capture()
        {
            try
            {
                var dir=Path.Combine(Path.GetDirectoryName(Application.dataPath), "Reports", "SparkDrawGpuAudit");
                Directory.CreateDirectory(dir);
                var output=Path.Combine(dir, DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N") + ".csv");
                var b=new StringBuilder(32768);
                Row(b,"category","id","name/path","scene or format","active/created","enabled","target ID","details","native bytes estimate");
                Row(b,"session",0,DateTime.UtcNow.ToString("O"),SystemInfo.graphicsDeviceType,EditorApplication.isPlaying,"",0,SystemInfo.graphicsDeviceName,Profiler.GetTotalAllocatedMemoryLong());
                var rt=Resources.FindObjectsOfTypeAll<RenderTexture>();
                Row(b,"count",0,"RenderTexture","","","",0,rt.Length,"");
                int n=0;
                foreach(var x in rt)
                {
                    if (!x || n++>=RowLimit) continue;
                    Row(b,"RenderTexture",x.GetInstanceID(),x.name,x.graphicsFormat,x.IsCreated(),"",0,
                        $"{x.width}x{x.height}; depth={x.depth}; msaa={x.antiAliasing}; volume={x.volumeDepth}; persistent={EditorUtility.IsPersistent(x)}",
                        Profiler.GetRuntimeMemorySizeLong(x));
                }
                var cams=Resources.FindObjectsOfTypeAll<Camera>(); n=0; int count=0;
                foreach(var x in cams)
                {
                    if(!SceneObject(x))continue; count++;
                    if(n++>=RowLimit)continue;
                    Row(b,"Camera",x.GetInstanceID(),ObjectPath(x),x.gameObject.scene.name,x.gameObject.activeInHierarchy,x.enabled,Target(x.targetTexture),x.cameraType,"");
                }
                Row(b,"count",0,"Scene Camera","","","",0,count,"");
                var images=Resources.FindObjectsOfTypeAll<RawImage>(); n=0;count=0;
                foreach(var x in images)
                {
                    if(!SceneObject(x)||!(x.texture is RenderTexture))continue;count++;
                    if(n++>=RowLimit)continue;
                    Row(b,"RawImage RT reference",x.GetInstanceID(),ObjectPath(x),x.gameObject.scene.name,x.gameObject.activeInHierarchy,x.enabled,Target(x.texture),"CanvasGroup alpha="+Alpha(x),"");
                }
                Row(b,"count",0,"Scene RawImage RT references","","","",0,count,"");
                var canvases=Resources.FindObjectsOfTypeAll<Canvas>();n=0;count=0;
                foreach(var x in canvases)
                {
                    if(!SceneObject(x))continue;count++;
                    if(n++>=RowLimit)continue;
                    Row(b,"Canvas",x.GetInstanceID(),ObjectPath(x),x.gameObject.scene.name,x.gameObject.activeInHierarchy,x.enabled,0,x.renderMode+"; CanvasGroup alpha="+Alpha(x),"");
                }
                Row(b,"count",0,"Scene Canvas","","","",0,count,"");
                var lines=Resources.FindObjectsOfTypeAll<LineRenderer>();n=0;count=0;
                foreach(var x in lines)
                {
                    if(!SceneObject(x))continue;count++;
                    if(n++>=RowLimit)continue;
                    Row(b,"LineRenderer",x.GetInstanceID(),ObjectPath(x),x.gameObject.scene.name,x.gameObject.activeInHierarchy,x.enabled,0,"positions="+x.positionCount,"");
                }
                Row(b,"count",0,"Scene LineRenderer","","","",0,count,"");
                var meshes=Resources.FindObjectsOfTypeAll<Mesh>();n=0;count=0;
                foreach(var x in meshes)
                {
                    if(!x || EditorUtility.IsPersistent(x))continue;count++;
                    if(n++>=RowLimit)continue;
                    Row(b,"Nonpersistent Mesh",x.GetInstanceID(),x.name,"","","",0,"vertices="+x.vertexCount,Profiler.GetRuntimeMemorySizeLong(x));
                }
                Row(b,"count",0,"Nonpersistent Mesh","","","",0,count,"");
                File.WriteAllText(output,b.ToString(),Encoding.UTF8);
                Debug.Log("[Spark Draw GPU] Captured "+output);
            }
            catch(Exception e) { Debug.LogWarning("[Spark Draw GPU] Capture failed: "+e.Message); }
        }
    }
}
