#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using ProjectSpark.Gameplay;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal sealed class SparkAutoDrawBoardControllerImporter : ISparkAutoDrawSourceImporter
    {
        public IEnumerable<SparkAutoDrawSource> Read(SparkAutoDrawFactoryBuilder.LevelCandidate level)
        {
            Type type = level.level switch
            {
                94 => typeof(SparkLevel94Process), 95 => typeof(SparkLevel95Process),
                96 => typeof(SparkLevel103Process), 97 => typeof(SparkLevel104Process), 106 => typeof(SparkLevel106Process),
                107 => typeof(SparkLevel107Process), 108 => typeof(SparkLevel108Process),
                110 => typeof(SparkLevel110Process), _ => null
            };
            bool multilayer = level.level is >= 120 and <= 127;
            if (type == null && !multilayer) yield break;
            var owners = level.layout.GetComponentsInChildren<MonoBehaviour>(true).Where(component =>
                component && (type != null ? component.GetType() == type :
                component.GetType().Name == $"SparkLevel{level.level}Process" &&
                (component.GetType().Namespace ?? "").StartsWith("ProjectSpark.Gameplay.", StringComparison.Ordinal))).ToArray();
            if (owners.Length != 1) yield break;
            var board = owners[0];
            using var serialized = new SerializedObject(board);
            if (serialized.FindProperty("layout")?.objectReferenceValue != level.layout) yield break;
            var parts = serialized.FindProperty("parts");
            var routes = serialized.FindProperty("routes");
            if (parts == null || routes == null || parts.arraySize == 0 || routes.arraySize == 0) yield break;
            string script = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(board));
            var source = new SparkAutoDrawSource
            {
                level = level.level, layout = level.layout.name, path = script, priority = 78,
                format = "Serialized native board operations",
                evidence = script + "#parts,routes|" + level.layoutPath + "#boardController",
                blocker = "Native assembly records require an autonomous board adapter, original-hand route binding and powered commissioning review."
            };
            source.Append(source.Step("isolate-bench", SparkAutoDrawActionKind.IsolatePower,
                "#layout", "board bench", "The board controller verifies isolation before assembly."));

            var references = serialized.FindProperty("references");
            var jumper = serialized.FindProperty("jumper");
            var splitVias = serialized.FindProperty("vias");
            bool inspectedAssembly = level.level is 94 or 95;
            if (inspectedAssembly)
                for (int index = 0; index < routes.arraySize - 1; index++)
                {
                    var route = routes.GetArrayElementAtIndex(index);
                    source.Append(source.Step($"inspect-{index + 1:D3}", SparkAutoDrawActionKind.Inspect,
                        $"#routes[{index}].net", String(route, "net"), "Native inspection is recorded for the selected route."));
                }

            for (int index = 0; index < parts.arraySize; index++)
            {
                var part = parts.GetArrayElementAtIndex(index);
                string target = inspectedAssembly && references != null && index < references.arraySize
                    ? references.GetArrayElementAtIndex(index).stringValue : String(part, "label") ?? String(part, "id");
                if (string.IsNullOrWhiteSpace(target))
                    target = ObjectId(part.FindPropertyRelative("target")?.objectReferenceValue);
                string citation = $"#parts[{index}]";
                var fit = source.Step($"fit-{index + 1:D3}", SparkAutoDrawActionKind.FitBoardPart, citation,
                    target, "The native board owns footprint, component presence and orientation.");
                if (string.IsNullOrEmpty(target))
                    fit.blockedReason = "No exact authored component/footprint identity was resolved for this indexed part.";
                source.Append(fit);
                if (level.level is 96 or 97)
                    source.Append(source.Step($"flux-{index + 1:D3}", SparkAutoDrawActionKind.OperateDevice,
                        citation, target, "The authored board requires flux before joining contacts."));
                if (multilayer)
                {
                    source.Append(source.Step($"inspect-fit-{index + 1:D3}", SparkAutoDrawActionKind.Inspect,
                        citation, target, "Check the board's footprint-specific contact inspection requirement."));
                    source.Append(source.Step($"secure-{index + 1:D3}", SparkAutoDrawActionKind.OperateDevice,
                        citation, target, "The native Secure command verifies contact and part identity."));
                }
                else source.Append(source.Step($"solder-{index + 1:D3}", SparkAutoDrawActionKind.SolderBoardPart, citation,
                    target, "The native board verifies its solder contacts."));
            }

            var plated = new HashSet<int>();
            for (int index = 0; index < routes.arraySize; index++)
            {
                var route = routes.GetArrayElementAtIndex(index);
                var segments = route.FindPropertyRelative("segments");
                if (segments == null)
                {
                    AddRoute(route, $"route-{index + 1:D3}", $"#routes[{index}]", inspectedAssembly && index == routes.arraySize - 1);
                    continue;
                }
                var viaIndices = route.FindPropertyRelative("vias");
                for (int offset = 0; viaIndices != null && offset < viaIndices.arraySize; offset++)
                {
                    int viaIndex = viaIndices.GetArrayElementAtIndex(offset).intValue;
                    if (!plated.Add(viaIndex)) continue;
                    var barrel = splitVias != null && viaIndex >= 0 && viaIndex < splitVias.arraySize
                        ? splitVias.GetArrayElementAtIndex(viaIndex).FindPropertyRelative("barrel") : null;
                    var via = source.Step($"plate-via-{viaIndex:D3}", SparkAutoDrawActionKind.PlateVia,
                        $"#vias[{viaIndex}]", ObjectId(barrel?.objectReferenceValue), "The authored split via must conduct before its route.");
                    if (barrel == null || !barrel.objectReferenceValue)
                        via.blockedReason = "The split via index does not resolve to a board-owned barrel switch.";
                    source.Append(via);
                }
                for (int segment = 0; segment < segments.arraySize; segment++)
                    AddRoute(segments.GetArrayElementAtIndex(segment), $"route-{index + 1:D3}-{segment + 1:D2}",
                        $"#routes[{index}].segments[{segment}]", false);
            }
            if (jumper != null) AddRoute(jumper, "jumper", "#jumper", true);
            yield return source;

            void AddRoute(SerializedProperty route, string id, string field, bool protectedJumper)
            {
                string target = String(route, "id") ?? String(route, "net") ?? field.Substring(1);
                var from = route.FindPropertyRelative("from")?.objectReferenceValue as SparkTerminal;
                var to = route.FindPropertyRelative("to")?.objectReferenceValue as SparkTerminal;
                var via = route.FindPropertyRelative("barrel") ?? route.FindPropertyRelative("via");
                if (via?.objectReferenceValue)
                {
                    string viaId = String(route, "viaId") ?? String(route, "viaName") ?? ObjectId(via.objectReferenceValue);
                    source.Append(source.Step("plate-" + id, SparkAutoDrawActionKind.PlateVia, field, viaId,
                        "The native via must conduct before route attachment."));
                }
                var wire = source.Step(id, protectedJumper ? SparkAutoDrawActionKind.InstallJumper :
                    SparkAutoDrawActionKind.RouteCopper, field, target, "Circuit and board must agree on the authored route.");
                if (!from || !to || from == to || !from.transform.IsChildOf(level.layout.transform) ||
                    !to.transform.IsChildOf(level.layout.transform))
                    wire.blockedReason = "The board route lacks two distinct serialized terminals owned by the authored layout.";
                else
                {
                    wire.fromId = ObjectId(from);
                    wire.toId = ObjectId(to);
                }
                source.Append(wire);
            }
        }

        private static string String(SerializedProperty property, string name)
        {
            var value = property.FindPropertyRelative(name);
            return value == null || string.IsNullOrWhiteSpace(value.stringValue) ? null : value.stringValue;
        }

        private static string ObjectId(UnityEngine.Object target) =>
            target ? GlobalObjectId.GetGlobalObjectIdSlow(target).ToString() : null;
    }
}
#endif
