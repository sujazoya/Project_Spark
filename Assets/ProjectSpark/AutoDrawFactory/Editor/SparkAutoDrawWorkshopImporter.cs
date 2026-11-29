#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using ProjectSpark.Gameplay;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal sealed class SparkAutoDrawWorkshopImporter : ISparkAutoDrawSourceImporter
    {
        public IEnumerable<SparkAutoDrawSource> Read(SparkAutoDrawFactoryBuilder.LevelCandidate level)
        {
            Type type = level.level switch
            {
                128 => typeof(ProjectSpark.Gameplay.AorusWorkshop.SparkL128Workshop),
                129 => typeof(ProjectSpark.Gameplay.SiliconWorkshop.SparkL129Workshop),
                130 => typeof(ProjectSpark.Gameplay.RecoveryLab.SparkL130Workshop),
                _ => null
            };
            if (type == null) yield break;
            var owners = level.layout.GetComponentsInChildren(type, true);
            if (owners.Length != 1 || owners[0] is not MonoBehaviour board) yield break;
            using var serialized = new SerializedObject(board);
            if (serialized.FindProperty("layout")?.objectReferenceValue != level.layout) yield break;
            var sites = serialized.FindProperty("service");
            if (sites == null || sites.arraySize == 0) yield break;
            string path = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(board));
            var source = new SparkAutoDrawSource
            {
                level = level.level, layout = level.layout.name, path = path, priority = 78,
                format = "Serialized native board service targets",
                evidence = path + "#ChooseSite,Seat,Secure|" + level.layoutPath + "#service",
                blocker = "Service targets are authored. Exact selection, mount, powered commissioning and fault-recovery adapters are required."
            };
            source.Append(source.Step("isolate-service", SparkAutoDrawActionKind.IsolatePower,
                "#Choice", "workshop supplies", "Service work must pass the native isolation interlock."));
            for (int i = 0; i < sites.arraySize; i++)
            {
                var site = sites.GetArrayElementAtIndex(i);
                var anchor = site.FindPropertyRelative("anchor")?.objectReferenceValue as Transform;
                string target = site.FindPropertyRelative("name")?.stringValue;
                string evidence = $"#service[{i}]";
                var fit = source.Step($"seat-{i + 1:D2}", SparkAutoDrawActionKind.FitBoardPart,
                    evidence, target, "Native Seat verifies the selected module, key and named footprint.");
                fit.dependsOn = "isolate-service";
                if (!anchor || !anchor.IsChildOf(level.layout.transform) || string.IsNullOrWhiteSpace(target))
                    fit.blockedReason = "A layout-owned service anchor and authored footprint identity are required.";
                else fit.parameters = GlobalObjectId.GetGlobalObjectIdSlow(anchor).ToString();
                source.steps.Add(fit);
                var secure = source.Step($"secure-{i + 1:D2}", SparkAutoDrawActionKind.OperateDevice,
                    evidence, target, "Native Secure verifies the site's contact and installed state.");
                secure.dependsOn = fit.id;
                source.steps.Add(secure);
            }
            yield return source;
        }
    }
}
#endif
