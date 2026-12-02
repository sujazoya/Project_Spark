using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace ProjectSpark.UniversalVFX.Editor {
public static class SparkVFXChecks {
[MenuItem("Tools/Project Spark/Universal VFX/Run Catalog Checks")]
public static void Check(){var ids=new HashSet<string>();int count=0;foreach(var row in SparkVFXCatalog.Rows){if(!ids.Add(row.id)||row.duration<=0||row.radius<=0||row.priority<0||row.priority>100||row.particles<0||row.particles>128)throw new Exception("Invalid catalog row "+row.id);count++;}foreach(var id in new[]{"interaction.select","electrical.solve_completed","electrical.solve_failed","environment.ambient_dust"})if(!ids.Contains(id))throw new Exception("Missing integration preset "+id);foreach(var s in new[]{"ProceduralSurface","Particle","WireFlow"}){var shader=Shader.Find("ProjectSpark/UniversalVFX/"+s);if(!shader||!shader.isSupported)throw new Exception("Missing/unsupported shader "+s);}Debug.Log("[Spark VFX] Catalog checks passed: "+count+" rows. Run Play Mode lifecycle tests separately.");}
}}
