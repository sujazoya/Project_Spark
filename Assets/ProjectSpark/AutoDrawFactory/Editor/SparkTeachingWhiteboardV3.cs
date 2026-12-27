#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ProjectSpark.Gameplay;
using ProjectSpark.UI.VisualTeaching;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    // Editor-only, teaching data. Never creates connections, executes native actions,
    // changes objectives, or approves the separate AI construction plans.
    internal static class SparkTeachingWhiteboardV3
    {
        const string Folder = "Assets/ProjectSpark/TeachingDrawingsV3";
        const string Reports = "Reports/SparkTeachingWhiteboardV3";
        static readonly Color Cyan = new(.18f,.86f,.94f);
        static readonly Color Amber = new(1f,.71f,.31f);
        static readonly Color Green = new(.32f,.86f,.65f);

        sealed class Route
        {
            internal string id, from, to, detail;
            internal bool resolved;
        }
        sealed class Staged
        {
            internal int level, goals, routeCount, resolvedCount, preservedPages;
            internal string name, path, state;
            internal SparkLevelDrawingAsset asset;
            internal List<Route> routes;
        }

        [MenuItem("Tools/Project Spark/Visual Teaching/V3 - Generate missing 88-130 drawings")]
        static void Generate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            { Debug.LogWarning("[Teaching V3] Stop Play Mode and wait for compilation."); return; }
            for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++)
                if(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                { Debug.LogWarning("[Teaching V3] Save or close unsaved scenes before campaign discovery."); return; }
            var staged = new List<Staged>();
            var created = new List<string>();
            try
            {
                // The existing native campaign discovery resolves actual definition and authored layout.
                var levels = SparkAutoDrawFactoryBuilder.Discover();
                if (!levels.Select(x => x.level).SequenceEqual(Enumerable.Range(1,130)))
                    throw new InvalidOperationException("Native campaign is not exactly 1-130. No drawings generated.");
                var existing = AssetDatabase.FindAssets("t:SparkLevelDrawingAsset")
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Select(AssetDatabase.LoadAssetAtPath<SparkLevelDrawingAsset>)
                    .Where(a => a).GroupBy(a => Number(a.levelId)).ToDictionary(g => g.Key, g => g.ToArray());
                foreach (var level in levels.Where(x => x.level >= 88))
                {
                    int n = level.level;
                    if (existing.TryGetValue(n, out var assets))
                    {
                        if (assets.Length != 1 || assets[0].pages == null || assets[0].pages.Length == 0)
                            throw new InvalidOperationException("Level " + n + " has ambiguous or empty drawing data. Preserve and review manually.");
                        staged.Add(new Staged { level=n, name=level.definition.DisplayName, state="Preserve existing",
                            path=AssetDatabase.GetAssetPath(assets[0]), preservedPages=assets[0].pages.Length });
                        continue;
                    }
                    if (!level.definition || !level.layout || level.layout.LevelDefinition != level.definition ||
                        level.bindingIssue != null || !level.layout.SceneBindings)
                        throw new InvalidOperationException("Level " + n + " exact definition/layout unresolved: " + level.bindingIssue);
                    string path = Folder + "/Level_" + n + "_Drawing.asset";
                    if (AssetDatabase.LoadMainAssetAtPath(path) || File.Exists(path))
                        throw new InvalidOperationException("Output collision: " + path);
                    staged.Add(Build(level, path));
                }
                if (staged.Count != 43) throw new InvalidOperationException("Expected 43 distinct levels.");
                int count=staged.Count(s=>s.asset);
                WriteReport(staged, "Preflight.csv");
                if (count==0) { Debug.Log("[Teaching V3] All 43 already have authored assets. Run registry audit."); return; }
                if (!EditorUtility.DisplayDialog("Generate teaching-only whiteboard drawings",
                    "Create "+count+" missing assets for Levels 88-130? Existing assets stay unchanged. These are reference diagrams, not approved AI solutions. No scene will be saved.",
                    "Generate", "Cancel")) return;
                if (!AssetDatabase.IsValidFolder(Folder))
                    AssetDatabase.CreateFolder("Assets/ProjectSpark", "TeachingDrawingsV3");
                foreach (var entry in staged.Where(s=>s.asset))
                {
                    if (AssetDatabase.LoadMainAssetAtPath(entry.path) || File.Exists(entry.path))
                        throw new InvalidOperationException("Output changed during generation: "+entry.path);
                    AssetDatabase.CreateAsset(entry.asset,entry.path);
                    created.Add(entry.path);
                    AssetDatabase.SaveAssetIfDirty(entry.asset);
                    entry.state="Created; not runtime validated";
                }
                foreach (var entry in staged.Where(s=>s.asset))
                {
                    var saved=AssetDatabase.LoadAssetAtPath<SparkLevelDrawingAsset>(entry.path);
                    if (!saved || Number(saved.levelId)!=entry.level || saved.pages==null || saved.pages.Length!=entry.asset.pages.Length)
                        throw new InvalidOperationException("Saved asset verification failed: "+entry.path);
                }
                WriteReport(staged,"Generation.csv");
                Debug.Log("[Teaching V3] Created "+created.Count+" native drawing assets. Run existing Audit and repair level drawing registry, then save the scene manually after review. Report: "+Reports+"/Generation.csv");
            }
            catch (Exception ex)
            {
                // Roll back only files created by this invocation, never pre-existing assets.
                foreach (string path in created) AssetDatabase.DeleteAsset(path);
                Debug.LogError("[Teaching V3] Generation stopped; new assets rolled back: "+ex);
            }
            finally
            {
                foreach (var entry in staged)
                    if (entry.asset && !AssetDatabase.Contains(entry.asset)) Object.DestroyImmediate(entry.asset);
            }
        }

        static int Number(string id) =>
            !string.IsNullOrWhiteSpace(id) && id.StartsWith("level_",StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(id.Substring(6),out int n) ? n : 0;

        static Staged Build(SparkAutoDrawFactoryBuilder.LevelCandidate level,string path)
        {
            int n=level.level;
            var entry=new Staged { level=n, name=level.definition.DisplayName, path=path, state="Proposed" };
            var pages=new List<SparkLevelDrawingPage>();
            var plan=SparkAutoDrawFactoryBuilder.GetPlan(n);
            bool planMatches=false;
            if(plan && plan.LevelNumber==n && plan.LayoutName==level.layout.name)
            {
                using var so=new SerializedObject(plan);
                planMatches=so.FindProperty("definition")?.objectReferenceValue==level.definition &&
                    so.FindProperty("layout")?.objectReferenceValue==level.layout;
            }
            var steps=planMatches && plan.Steps!=null ? plan.Steps.Where(x=>x!=null).ToArray() : Array.Empty<SparkAutoDrawStep>();
            var routes=new List<Route>();
            if(n<=93)
            {
                // Exact authored pairs from the matching Factory record, not verified gameplay.
                var bindings=level.layout.SceneBindings;
                foreach(var step in steps.Where(x=>x.action==SparkAutoDrawActionKind.NativeWire))
                {
                    bool valid=!string.IsNullOrWhiteSpace(step.fromId) && !string.IsNullOrWhiteSpace(step.toId) &&
                        bindings.IsTerminalIdDeclared(step.fromId) && bindings.IsTerminalIdDeclared(step.toId) &&
                        bindings.TryGetTerminal(step.fromId,out var a) && a && bindings.TryGetTerminal(step.toId,out var b) && b && a!=b;
                    routes.Add(new Route {id=step.id,from=step.fromId,to=step.toId,resolved=valid,
                        detail=string.IsNullOrEmpty(step.blockedReason) ? "Authored direct-wire reference" : "Blocked: "+step.blockedReason});
                }
            }
            else if(n<=127) ReadBoardRoutes(level,routes);
            entry.routes=routes;
            entry.routeCount=routes.Count;
            entry.resolvedCount=routes.Count(r=>r.resolved);

            var def=new SerializedObject(level.definition);
            var targets=def.FindProperty("targets");
            if(targets==null || !targets.isArray || targets.arraySize==0)
                throw new InvalidOperationException("Missing authored goals for level "+n);
            entry.goals=targets.arraySize;
            pages.Add(InfoPage("Level "+n+" | "+entry.name,
                "MISSION OVERVIEW | "+entry.goals+" official objectives",
                level.definition.Description+"\nRead-only teaching reference. Native objectives decide completion.",
                new[]{"LEVEL "+n, entry.goals+" OBJECTIVES", n<=93?"CONTROL NETWORK":n<=127?"BOARD ASSEMBLY":"WORKSHOP SERVICE"}));
            for(int i=0;i<targets.arraySize;i++)
            {
                var t=targets.GetArrayElementAtIndex(i);
                string title=Text(t,"displayName"), description=Text(t,"description"), proof=Text(t,"targetComponentId");
                if(string.IsNullOrWhiteSpace(title)) throw new InvalidOperationException("Missing objective name at L"+n+" objective "+(i+1));
                string explanation=description;
                if(!string.IsNullOrWhiteSpace(proof)) explanation+="\nNative objective binding: "+proof+".";
                explanation+="\nComplete and verify with the original level controller.";
                pages.Add(InfoPage("Objective "+(i+1)+" | "+title,"AUTHORED OBJECTIVE "+(i+1)+"/"+entry.goals,
                    explanation,new[]{"GOAL "+(i+1),Short(title,32),string.IsNullOrEmpty(proof)?"NATIVE CHECK":Short(proof,32)}));
            }
            def.Dispose();

            // Action inventory helps students locate native tasks without presenting an unsafe execution sequence.
            var groups=steps.GroupBy(x=>x.action).OrderBy(g=>(int)g.Key).ToArray();
            for(int i=0;i<groups.Length;i+=4)
            {
                var chunk=groups.Skip(i).Take(4).ToArray();
                string details=string.Join("\n",chunk.Select(g=>g.Key+": "+g.Count()+" authored records; "+g.Count(x=>!string.IsNullOrEmpty(x.blockedReason))+" blocked."));
                pages.Add(InfoPage("Procedure reference "+(i/4+1),"FACTORY RECORDS | "+(planMatches?plan.State.ToString():"unavailable"),
                    details+"\nReference only; not an approved automated procedure.",chunk.Select(g=>g.Key+" ("+g.Count()+")").ToArray()));
            }
            if(n>=128)
            {
                // Workshops have keyed service tasks, not arbitrary electrical wire pairs.
                var items=steps.Where(s=>s.action==SparkAutoDrawActionKind.FitBoardPart || s.action==SparkAutoDrawActionKind.OperateDevice ||
                    s.action==SparkAutoDrawActionKind.Inspect).Select(s=>s.targetId).Where(s=>!string.IsNullOrWhiteSpace(s)).Distinct().ToArray();
                for(int i=0;i<items.Length;i+=4)
                {
                    var chunk=items.Skip(i).Take(4).ToArray();
                    pages.Add(InfoPage("Service reference "+(i/4+1),"AUTHORED WORKSHOP ITEMS",
                        string.Join("\n",chunk)+"\nUse the native inspection and service mechanisms. No artificial circuit wires.",chunk));
                }
            }
            if(routes.Count==0 && n<=127)
                pages.Add(InfoPage("Route reference unavailable","NO EXACT ROUTE DATA FOUND",
                    "Use the native board/controller. No route geometry is inferred from incomplete data.",new[]{"NATIVE CONTROLLER","ROUTES UNAVAILABLE"}));
            for(int i=0;i<routes.Count;i+=4)
                pages.Add(RoutePage(routes.Skip(i).Take(4).ToArray(),i+1,routes.Count,n<=93));
            pages.Add(InfoPage("Review and verify","NATIVE EVALUATION ONLY",
                "Check each authored objective using the original game controls. No page energizes a circuit, sets a proof flag, or declares victory.",
                new[]{"INSPECT","NATIVE TEST","OBJECTIVES"}));

            // Reuse the actual teaching renderer's validation contract before persisting.
            foreach(var page in pages)
            {
                var visual=new SparkVisualTeachingPlan {title=page.title,explanation=page.explanation,
                    schematic=new SparkSchematicData {caption=page.caption,parts=page.parts,wires=page.wires}};
                if(!SparkTeachingValidator.Validate(visual,out string reason))
                    throw new InvalidOperationException("Level "+n+" teaching page rejected: "+reason);
            }
            var asset=ScriptableObject.CreateInstance<SparkLevelDrawingAsset>();
            asset.levelId="level_"+n;
            asset.levelTitle=entry.name;
            asset.initialPage=0;
            asset.pages=pages.ToArray();
            entry.asset=asset;
            return entry;
        }

        static string Text(SerializedProperty p,string name)
        {
            var f=p?.FindPropertyRelative(name);
            return f!=null && f.propertyType==SerializedPropertyType.String ? f.stringValue : "";
        }

        static void ReadBoardRoutes(SparkAutoDrawFactoryBuilder.LevelCandidate level,List<Route> output)
        {
            // The board controller's serialized route endpoints are stronger evidence than generated step names.
            var candidates=level.layout.GetComponentsInChildren<MonoBehaviour>(true)
                .Where(c=>c && c.GetType().Name=="SparkLevel"+level.level+"Process").ToArray();
            if(candidates.Length!=1) return;
            using var so=new SerializedObject(candidates[0]);
            var routes=so.FindProperty("routes");
            if(routes==null || !routes.isArray) return;
            for(int i=0;i<routes.arraySize;i++)
                output.Add(BoardRoute(level,routes.GetArrayElementAtIndex(i),"Route array #"+(i+1)));
            var jumper=so.FindProperty("jumper");
            if(jumper!=null && jumper.FindPropertyRelative("from")!=null)
                output.Add(BoardRoute(level,jumper,"Authored jumper"));
        }

        static Route BoardRoute(SparkAutoDrawFactoryBuilder.LevelCandidate level,SerializedProperty p,string fallback)
        {
            string id=Text(p,"id");
            if(string.IsNullOrEmpty(id)) id=fallback;
            var a=p.FindPropertyRelative("from")?.objectReferenceValue as SparkTerminal;
            var b=p.FindPropertyRelative("to")?.objectReferenceValue as SparkTerminal;
            bool valid=a && b && a!=b && a.transform.IsChildOf(level.layout.transform) && b.transform.IsChildOf(level.layout.transform);
            string net=Text(p,"net"), group=Text(p,"group"), via=Text(p,"viaId");
            if(string.IsNullOrEmpty(via)) via=Text(p,"viaName");
            var layer=p.FindPropertyRelative("layer");
            var exit=p.FindPropertyRelative("exitLayer");
            var details=new List<string>();
            if(!string.IsNullOrEmpty(net)) details.Add("net "+net);
            if(!string.IsNullOrEmpty(group)) details.Add("group "+group);
            if(layer!=null && layer.propertyType==SerializedPropertyType.Integer)
                details.Add("authored layer index "+layer.intValue+(exit!=null && exit.propertyType==SerializedPropertyType.Integer?" → "+exit.intValue:""));
            if(!string.IsNullOrEmpty(via)) details.Add("via "+via);
            if(!valid) details.Add("endpoint not resolved");
            return new Route {id=id,from=Endpoint(level,a),to=Endpoint(level,b),resolved=valid,
                detail=details.Count==0?"Authored PCB route reference":string.Join("; ",details)};
        }

        static string Endpoint(SparkAutoDrawFactoryBuilder.LevelCandidate level,SparkTerminal pin)
        {
            if(!pin) return "(unresolved)";
            if(level.layout.SceneBindings.TryGetTerminalId(pin,out string id)) return id;
            // Use actual hierarchy path when no unique semantic terminal ID is bound.
            var names=new List<string>();
            for(Transform t=pin.transform;t && t!=level.layout.transform;t=t.parent) names.Add(t.name);
            names.Reverse();
            return string.Join("/",names);
        }

        static string Short(string value,int max)
        {
            if(string.IsNullOrEmpty(value))return "(unspecified)";
            return value.Length<=max?value:value.Substring(0,max-1)+"…";
        }

        static SparkSchematicPart Part(string id,string label,float x,float y,Color color)
            => new() {id=id,kind=SparkSchematicKind.Generic,position=new Vector2(x,y),label=Short(label,42),color=color};

        static SparkLevelDrawingPage InfoPage(string title,string caption,string explanation,string[] labels)
        {
            var parts=new List<SparkSchematicPart>();
            for(int i=0;i<labels.Length;i++)
                parts.Add(Part("info-"+i,labels[i],(i+1f)/(labels.Length+1f),.65f,i==labels.Length-1?Green:Cyan));
            // No electrical lines between conceptual information nodes.
            return new SparkLevelDrawingPage {title=Short(title,100),caption=Short(caption,150),explanation=Short(explanation,500),
                parts=parts.ToArray(),wires=Array.Empty<SparkSchematicWire>()};
        }

        static SparkLevelDrawingPage RoutePage(Route[] routes,int start,int total,bool direct)
        {
            var parts=new List<SparkSchematicPart>();
            var wires=new List<SparkSchematicWire>();
            var text=new StringBuilder();
            for(int i=0;i<routes.Length;i++)
            {
                var r=routes[i];
                float y=.86f-i*.22f;
                parts.Add(Part("a-"+i,r.from,.22f,y,Cyan));
                parts.Add(Part("b-"+i,r.to,.78f,y,r.resolved?Cyan:Amber));
                if(r.resolved)
                {
                    // Schematic relationship only, not physical copper geometry or simulated current.
                    wires.Add(new SparkSchematicWire {color=direct?Cyan:Amber,energized=false,
                        points=new[]{new Vector2(.27f,y),new Vector2(.73f,y)}});
                }
                text.Append(Short(r.id,26)).Append(": ").Append(Short(r.from,28)).Append(" → ").Append(Short(r.to,28))
                    .Append(" | ").Append(Short(r.detail,28)).AppendLine();
            }
            return new SparkLevelDrawingPage {
                title=(direct?"Direct wire references ":"PCB route references ")+start+"–"+(start+routes.Length-1),
                caption=(direct?"AUTHORED PAIRS":"AUTHORED PCB ROUTES")+" | "+start+"–"+(start+routes.Length-1)+"/"+total,
                explanation=Short(text.ToString(),385)+"\nReference only. Amber links are PCB route relations, not direct jumpers. Full endpoint IDs: Routes.csv.",
                parts=parts.ToArray(),wires=wires.ToArray()
            };
        }

        static string Csv(string value)=>"\""+(value??"").Replace("\"","\"\"")+"\"";
        static void WriteRoutes(List<Staged> entries)
        {
            Directory.CreateDirectory(Reports);
            var lines=new List<string>{"Level,RouteId,From,To,Resolved,Detail"};
            foreach(var e in entries.Where(x=>x.routes!=null))
                foreach(var route in e.routes)
                    lines.Add(e.level+","+Csv(route.id)+","+Csv(route.from)+","+Csv(route.to)+","+route.resolved+","+Csv(route.detail));
            File.WriteAllLines(Reports+"/Routes.csv",lines);
        }

        static void WriteReport(List<Staged> entries,string file)
        {
            Directory.CreateDirectory(Reports);
            var lines=new List<string>{"Level,Name,State,AuthoredObjectives,Routes,ResolvedRoutes,Pages,AssetPath"};
            foreach(var e in entries)
                lines.Add(e.level+","+Csv(e.name)+","+Csv(e.state)+","+e.goals+","+e.routeCount+","+e.resolvedCount+","+
                    (e.asset?e.asset.pages.Length:e.preservedPages)+","+Csv(e.path));
            File.WriteAllLines(Reports+"/"+file,lines);
        }
    }
}
#endif
