#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using ProjectSpark.UI.VisualTeaching;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

internal static class SparkTeachingWhiteboardV4Audit
{
    private const string Folder = "Reports/SparkTeachingWhiteboardV4";
    private const string MenuRoot = "Tools/Project Spark/Visual Teaching/";
    private static bool verifying;

    private static T[] Loaded<T>() where T : MonoBehaviour =>
        Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(c => c && c.gameObject.scene.IsValid() && c.gameObject.scene.isLoaded).ToArray();

    private static T Ref<T>(Object owner, string field) where T : Object
    {
        if (!owner) return null;
        using var serialized = new SerializedObject(owner);
        return serialized.FindProperty(field)?.objectReferenceValue as T;
    }

    private static string Quote(string value)
    {
        value = value ?? "";
        if (value.Length>0 && ("=+-@\t\r".IndexOf(value[0])>=0)) value="'"+value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    [MenuItem(MenuRoot + "V4 - Audit 130 native drawing pages (read only)")]
    private static void Audit()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
        { Debug.LogWarning("[Teaching V4] Run the registry audit in Edit Mode."); return; }
        Directory.CreateDirectory(Folder);
        var errors = new List<string>();
        var coverage = new List<string> {"Level,StableId,DrawingAsset,Pages,ValidPages,ContentReview,Result"};
        var details = new List<string> {"Level,Page,Title,Parts,Wires,OriginalExplanationChars,Result,Notes"};
        var controllers = Loaded<SparkDrawCurrentLevel>();
        if (controllers.Length != 1)
        {
            string issue = "Expected one loaded gameplay drawing controller; found " + controllers.Length;
            File.WriteAllText(Path.Combine(Folder,"AuditSummary.txt"), "BLOCKED: " + issue);
            Debug.LogWarning("[Teaching V4] " + issue + ". Open actual gameplay MainMenu in Edit Mode.");
            return;
        }
        var draw = controllers[0];
        var gameplay = Ref<LevelGamePlayManager>(draw, "levelGameplayManager");
        var teacher = Ref<SparkVisualTeachingManager>(draw, "teachingManager");
        var loader = Ref<SparkLevelLayoutLoader>(draw, "levelLoader");
        var schematic = Ref<SparkSchematicRenderer>(teacher, "schematicRenderer");
        if (!gameplay) errors.Add("Drawing controller has no serialized native gameplay manager.");
        if (!teacher) errors.Add("Drawing controller has no serialized teaching manager.");
        else if (!teacher.enabled || !teacher.gameObject.activeInHierarchy) errors.Add("Bound teaching manager is disabled in the loaded scene.");
        if (!draw.enabled || !draw.gameObject.activeInHierarchy) errors.Add("Drawing controller is disabled in the loaded scene.");
        if (!loader && (!gameplay || !gameplay.LayoutLoader)) errors.Add("Native layout loader is missing.");
        if (!schematic || !schematic.IsConfigured) errors.Add("Schematic renderer references missing (DiagramContent/lines).");
        if (!Ref<SparkWorldAnnotationRenderer>(teacher,"worldRenderer") || !Ref<GameObject>(teacher,"worldOverlay"))
            errors.Add("World annotation renderer/overlay reference missing.");
        if (!Ref<CanvasGroup>(teacher,"whiteboardGroup")) errors.Add("Whiteboard CanvasGroup reference missing.");
        int routeButtons = 0;
        if (teacher)
            foreach (var button in teacher.GetComponentsInChildren<Button>(true))
                for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                    if (button.onClick.GetPersistentTarget(i) == teacher &&
                        (button.onClick.GetPersistentMethodName(i) == nameof(SparkVisualTeachingManager.PlayDemoLesson) ||
                         button.onClick.GetPersistentMethodName(i) == nameof(SparkVisualTeachingManager.ShowActiveLevel)))
                        routeButtons++;
        if (routeButtons == 0) errors.Add("No persistent LEVEL DRAW button found under the bound teacher. Verify the actual UI binding.");

        var registry = new Dictionary<string,List<SparkLevelDrawingAsset>>(StringComparer.OrdinalIgnoreCase);
        int slots = 0, nullEntries = 0;
        using (var serialized = new SerializedObject(draw))
        {
            var list = serialized.FindProperty("drawings");
            slots = list != null && list.isArray ? list.arraySize : 0;
            for (int i = 0; i < slots; i++)
            {
                var asset = list.GetArrayElementAtIndex(i).objectReferenceValue as SparkLevelDrawingAsset;
                if (!asset) { nullEntries++; continue; }
                string id = SparkDrawCurrentLevel.NormalizeId(asset.levelId);
                if (!registry.TryGetValue(id, out var entries)) registry[id] = entries = new List<SparkLevelDrawingAsset>();
                entries.Add(asset);
            }
        }
        if (slots != 130 || nullEntries != 0 || registry.Count != 130) errors.Add("Registry must contain 130 unique, non-null slots; " + slots + " slots, " + registry.Count + " IDs, " + nullEntries + " null.");
        var campaign = gameplay ? gameplay.GetCampaignLevelIndices().Select(gameplay.GetLevel).Where(d => d)
            .GroupBy(d => d.LevelNumber).ToDictionary(g => g.Key, g => g.Distinct().ToArray()) :
            new Dictionary<int,SparkLevelDefinition[]>();
        if (!campaign.Keys.OrderBy(n=>n).SequenceEqual(Enumerable.Range(1,130)) || campaign.Values.Any(v=>v.Length!=1))
            errors.Add("Native campaign does not resolve exactly one definition for each level 1-130.");

        int goodLevels = 0, totalPages = 0, validPages = 0;
        for (int level = 1; level <= 130; level++)
        {
            string id = campaign.TryGetValue(level, out var defs) && defs.Length == 1 ?
                SparkDrawCurrentLevel.NormalizeId(defs[0].LevelId) : "level_" + level;
            if (!registry.TryGetValue(id,out var matches) || matches.Count != 1)
            {
                coverage.Add(level + "," + Quote(id) + ",,0,0,Unreviewed," + (matches == null ? "MISSING" : "AMBIGUOUS"));
                errors.Add("Level " + level + " missing or ambiguous registered drawing.");
                continue;
            }
            var asset = matches[0];
            int count = asset.PageCount, valid = 0;
            bool starter = false, clipped = false;
            for (int i = 0; i < count; i++)
            {
                var page = asset.pages[i];
                var plan = asset.BuildPlan(i);
                string reason = "";
                bool pass = plan != null && SparkTeachingValidator.Validate(plan, out reason);
                int parts = plan?.schematic?.parts?.Length ?? 0, wires = plan?.schematic?.wires?.Length ?? 0;
                if (pass && parts == 0 && wires == 0) { pass = false; reason = "Empty authored schematic"; }
                if (plan == null) reason = "Null page";
                string raw = page?.explanation ?? "";
                bool example = raw.IndexOf("STARTER EXAMPLE",StringComparison.OrdinalIgnoreCase) >= 0;
                // Render length constraint is separate from content review; no asset is changed.
                bool textClipped = raw.Length > 500 - "\nILLUSTRATIVE AUTHOR DRAWING — NOT A LIVE CIRCUIT VERIFICATION.".Length;
                starter |= example; clipped |= textClipped;
                if (pass) { valid++; validPages++; }
                totalPages++;
                details.Add(level+","+ (i+1)+","+Quote(page?.title)+","+parts+","+wires+","+raw.Length+","+
                    (pass?"VALID":"INVALID")+","+Quote(reason + (textClipped ? " | runtime text bounded" : "") + (example ? " | starter example" : "")));
            }
            bool good = count>0 && count==valid && asset.initialPage>=0 && asset.initialPage<count;
            if (good) goodLevels++; else errors.Add("Level "+level+" has empty/invalid authored pages or initial page.");
            coverage.Add(level+","+Quote(id)+","+Quote(AssetDatabase.GetAssetPath(asset))+","+count+","+valid+","+
                Quote(starter?"Starter example — review against native layout":clipped?"Reference text bounded — review full asset":"Authored reference — not electrically certified")+","+(good?"VALID":"REVIEW"));
        }
        File.WriteAllLines(Path.Combine(Folder,"RegistryCoverage.csv"),coverage);
        File.WriteAllLines(Path.Combine(Folder,"PageValidation.csv"),details);
        string summary = "V4 read-only audit\nValid levels: "+goodLevels+"/130\nValid pages: "+validPages+"/"+totalPages+
            "\nLEVEL DRAW button bindings: "+routeButtons+"\n"+(errors.Count==0?"PASS: registry, authored page schema and scene wiring checks.":"REVIEW:\n"+string.Join("\n",errors))+
            "\nDoes not certify electrical accuracy, Play Mode, world targets or mobile rendering.";
        File.WriteAllText(Path.Combine(Folder,"AuditSummary.txt"),summary);
        if (errors.Count==0) Debug.Log("[Teaching V4] "+summary); else Debug.LogWarning("[Teaching V4] "+summary);
    }

    [MenuItem(MenuRoot + "V4 - Verify active level drawing (Play Mode)")]
    private static async void VerifyActive()
    {
        if (!EditorApplication.isPlaying || verifying) { Debug.LogWarning("[Teaching V4] Enter Play Mode, load the level normally, then run this test."); return; }
        verifying = true;
        Directory.CreateDirectory(Folder);
        var result = new List<string>();
        try
        {
            var draws = Loaded<SparkDrawCurrentLevel>().Where(x=>x.isActiveAndEnabled).ToArray();
            Require(draws.Length==1,"Expected one active drawing controller.");
            var draw=draws[0];
            var teacher=Ref<SparkVisualTeachingManager>(draw,"teachingManager");
            var manager=Ref<LevelGamePlayManager>(draw,"levelGameplayManager");
            Require(teacher && manager && manager.ActiveLevel,"Active native level and teacher required.");
            string id=SparkDrawCurrentLevel.NormalizeId(manager.ActiveLevel.LevelId);
            var layout=manager.LayoutLoader ? manager.LayoutLoader.ActiveLayout : null;
            Require(layout && layout.LevelDefinition==manager.ActiveLevel,"Wait for matching native layout.");
            int before=manager.SatisfiedTargetCount;
            result.Add("Level: "+id);
            // Calls the exact persistent LEVEL DRAW handler. No level start, wire, objective or progression mutation.
            teacher.PlayDemoLesson();
            await Until(()=>teacher.PanelOpen && draw.PresentedLevelId==id && teacher.HasRenderedSchematic,"authored schematic");
            Require(teacher.ActiveDrawingSource=="Authored","Expected authored page, got "+teacher.ActiveDrawingSource);
            int page=draw.CurrentPage, pages=draw.PageCount;
            Require(pages>0,"No authored pages.");
            result.Add("PASS LEVEL DRAW uses "+id+" authored page "+(page+1)+"/"+pages+" and renderer content is present.");
            teacher.ViewWhiteboard(); Require(teacher.View==SparkTeachingView.WhiteboardOnly,"Whiteboard mode failed.");
            if(page+1<pages)
            {
                teacher.NextStep(); Require(draw.CurrentPage==page+1 && teacher.ActiveDrawingSource=="Authored","Next page failed.");
                teacher.PreviousStep(); Require(draw.CurrentPage==page,"Previous page failed.");
            }
            else if(page>0)
            {
                teacher.PreviousStep(); Require(draw.CurrentPage==page-1,"Previous page failed.");
                teacher.NextStep(); Require(draw.CurrentPage==page,"Next page failed.");
            }
            teacher.ReplayStep(); Require(draw.CurrentPage==page && teacher.HasRenderedSchematic,"Replay failed.");
            teacher.ViewBoth(); Require(teacher.View==SparkTeachingView.Both && teacher.HasRenderedSchematic,"Both view failed.");
            result.Add("PASS Whiteboard/Both/next/previous/replay preserve authored page.");
            teacher.ViewWorld();
            if (teacher.View==SparkTeachingView.WorldOnly)
            {
                var world=Ref<SparkWorldAnnotationRenderer>(teacher,"worldRenderer");
                await Until(()=>world && world.WorldGeometryCount>0,"live world marker");
                result.Add("PASS Native world marker generated from the loaded target.");
                teacher.OpenTeachingBoard();
                Require(teacher.View==SparkTeachingView.WhiteboardOnly && draw.CurrentPage==page && teacher.HasRenderedSchematic,"Board reopen lost authored page.");
            }
            else result.Add("SKIP world mode: no verified physical focus available; whiteboard retained.");
            Require(manager.ActiveLevel && SparkDrawCurrentLevel.NormalizeId(manager.ActiveLevel.LevelId)==id &&
                manager.LayoutLoader.ActiveLayout==layout,"Level changed during the verification; rerun on a stable level.");
            Require(manager.SatisfiedTargetCount==before,"Objective count changed during test; rerun without interacting with the circuit.");
            result.Add("PASS Objective count unchanged. No native gameplay action issued.");
            teacher.ViewWhiteboard();
            teacher.ClosePanel(); Require(!teacher.PanelOpen,"Close failed.");
            teacher.OpenTeachingBoard(); Require(teacher.PanelOpen && teacher.HasRenderedSchematic,"Reopen failed.");
            result.Add("PASS Close/reopen preserves drawing.");
            teacher.ClearEverything();
            Require(!teacher.HasRenderedSchematic,"Clear did not release rendered content.");
            teacher.PlayDemoLesson(); Require(teacher.ActiveDrawingSource=="Authored" && teacher.HasRenderedSchematic,"Redraw after CLEAR failed.");
            result.Add("PASS Clear and redraw.");
            Debug.Log("[Teaching V4] Active level verification passed. Inspect the actual visual layout and screenshot separately.");
        }
        catch(Exception ex) { result.Add("FAIL "+ex); Debug.LogWarning("[Teaching V4] "+ex.Message); }
        finally
        {
            File.WriteAllLines(Path.Combine(Folder,"ActiveLevelVerification_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".txt"),result);
            verifying=false;
        }
    }

    private static async Task Until(Func<bool> condition,string label)
    {
        var deadline=DateTime.UtcNow.AddSeconds(8);
        while (!condition())
        {
            Require(EditorApplication.isPlaying && DateTime.UtcNow<deadline,"Timed out: "+label);
            await Task.Yield();
        }
    }
    private static void Require(bool condition,string message) { if(!condition) throw new InvalidOperationException(message); }
}
#endif
