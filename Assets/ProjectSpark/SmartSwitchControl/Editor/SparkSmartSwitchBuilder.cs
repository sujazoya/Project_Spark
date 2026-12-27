#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ProjectSpark.Gameplay;

namespace ProjectSpark.SmartSwitchControl.Editor
{
    public static class SparkSmartSwitchBuilder
    {
        private const string Menu = "Tools/Project Spark/Smart Switch/";
        private const string Parent = "Assets/ProjectSpark/SmartSwitchControl";
        private const string Folder = Parent + "/Generated";
        private const string PrefabPath = Folder + "/SparkSmartSwitchHUD.prefab";
        private const int PoolSize = 16;

        [MenuItem(Menu + "1. Build baked HUD prefab")]
        public static void BuildMenu()
        {
            if (Application.isPlaying) { Debug.LogWarning("[SmartSwitch] Exit Play Mode first."); return; }
            GameObject prefab = BuildPrefab();
            if (prefab) { Selection.activeObject = prefab; EditorGUIUtility.PingObject(prefab); }
        }

        private static GameObject BuildPrefab()
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing)
            {
                var existingHud = existing.GetComponent<SparkSmartSwitchHud>();
                if (existingHud && existingHud.Views != null && Array.Exists(existingHud.Views, v => v && !v.HasCorner))
                    Debug.LogWarning("[SmartSwitch] Existing V1 prefab preserved. Run menu 9 to add minimize/maximize and adjustment controls.", existing);
                else if (existingHud && existingHud.Views != null && Array.Exists(existingHud.Views, v => v && !v.HasAdjustment))
                    Debug.LogWarning("[SmartSwitch] Existing V2 prefab preserved. Run menu 9 for movable and adjustable controls.", existing);
                else Debug.Log("[SmartSwitch] Using existing prefab; customization preserved.", existing);
                return existing;
            }
            SparkSmartSwitchSelfTest.RunOrThrow();
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Parent, "Generated");
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!font) throw new InvalidOperationException("Unity built-in UI font unavailable.");

            GameObject root = new GameObject("Spark Smart Switch HUD", typeof(RectTransform), typeof(LayoutElement));
            root.layer = 5;
            try
            {
                RectTransform rect = (RectTransform)root.transform;
                Stretch(rect);
                root.GetComponent<LayoutElement>().ignoreLayout = true;
                SparkSmartSwitchHud hud = root.AddComponent<SparkSmartSwitchHud>();
                var pool = new SparkSmartSwitchView[PoolSize];
                for (int i = 0; i < pool.Length; i++) pool[i] = BuildView(rect, font, i);
                hud.Configure(null, null, null, pool);
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (!prefab) throw new InvalidOperationException("Prefab save failed.");
                AssetDatabase.SaveAssets();
                Debug.Log("[SmartSwitch] Baked " + PoolSize + " inactive controls at " + PrefabPath, prefab);
                return prefab;
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static SparkSmartSwitchView BuildView(RectTransform root, Font font, int index)
        {
            GameObject go = new GameObject("Switch View " + index.ToString("00"),
                typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(Outline), typeof(Button));
            go.layer = 5;
            go.transform.SetParent(root, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(226, 102);
            rect.anchoredPosition = Vector2.zero;
            var face = go.GetComponent<Image>();
            face.color = new Color32(14, 25, 43, 252);
            face.raycastTarget = true;
            var border = go.GetComponent<Outline>();
            border.effectColor = new Color32(72, 184, 222, 190);
            border.effectDistance = new Vector2(1.5f, 1.5f);

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = face;
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.interactable = false;

            var group = go.GetComponent<CanvasGroup>();
            group.interactable = false; group.blocksRaycasts = false;

            // Slim live state rail, plus two legible lines. Decorative graphics never receive raycasts.
            var lamp = MakeImage(rect, "State Rail", new Vector2(0, 0), new Vector2(0, 1),
                new Vector2(5, 8), new Vector2(11, -8), new Color32(255, 170, 79, 255));
            var title = MakeText(rect, "Switch Identity", font, 17, FontStyle.Bold,
                new Vector2(0, .52f), new Vector2(1, 1), new Vector2(22, 0), new Vector2(-10, -6),
                new Color32(177, 207, 222, 255), "SWITCH 1");
            var action = MakeText(rect, "State and Action", font, 28, FontStyle.Bold,
                new Vector2(0, 0), new Vector2(1, .57f), new Vector2(22, 5), new Vector2(-10, 0),
                Color.white, "OFF  ·  CLOSE");
            action.resizeTextForBestFit = true;
            action.resizeTextMinSize = 17;
            action.resizeTextMaxSize = 28;
            var view = go.AddComponent<SparkSmartSwitchView>();
            view.Configure(btn, group, face, lamp, title, action);
            AddCorner(view, font, false);
            AddAdjustmentHandles(view, font, false);
            go.SetActive(false);
            return view;
        }

        private static void AddCorner(SparkSmartSwitchView view, Font font, bool sceneUndo)
        {
            if (!view || !view.IsConfigured) throw new InvalidOperationException("Incomplete switch view.");
            if (view.HasCorner) return;
            if (view.GetComponentInChildren<SparkSmartSwitchCorner>(true))
                throw new InvalidOperationException("An unbound corner already exists on " + view.name +
                    ". Repair its references instead of creating a duplicate.");
            Vector2 originalSize = view.Rect.sizeDelta;
            if (originalSize.x < 100 || originalSize.y < 60)
                throw new InvalidOperationException("Unexpected authored switch dimensions on " + view.name);
            if (sceneUndo)
            {
                Undo.RecordObject(view, "Bind switch corner");
                Undo.RecordObject(view.TitleRect, "Reserve corner space");
            }
            // Reserve the upper-right corner without replacing the original title or action.
            Vector2 titleMax = view.TitleRect.offsetMax;
            titleMax.x = Mathf.Min(titleMax.x, -62);
            view.TitleRect.offsetMax = titleMax;
            var go = new GameObject("Minimize Maximize Corner", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            go.layer = view.gameObject.layer;
            go.transform.SetParent(view.Rect, false);
            go.transform.SetAsLastSibling();
            var image = go.GetComponent<Image>();
            image.color = new Color32(18, 31, 47, 255);
            image.raycastTarget = true;
            var outline = go.GetComponent<Outline>();
            outline.effectColor = new Color32(94, 181, 213, 180);
            outline.effectDistance = new Vector2(1, 1);
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.interactable = false;
            Text glyph = MakeText(go.transform, "Minimize Restore Glyph", font, 31, FontStyle.Bold,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.white, "−");
            glyph.gameObject.layer = go.layer;
            glyph.alignment = TextAnchor.MiddleCenter;
            glyph.horizontalOverflow = HorizontalWrapMode.Overflow;
            glyph.verticalOverflow = VerticalWrapMode.Overflow;
            var corner = go.AddComponent<SparkSmartSwitchCorner>();
            corner.Configure(view, button, image, glyph);
            corner.SetLayout(false);
            view.ConfigureCorner(corner, originalSize);
            if (sceneUndo)
            {
                Undo.RegisterCreatedObjectUndo(go, "Add switch corner");
                PrefabUtility.RecordPrefabInstancePropertyModifications(view);
                PrefabUtility.RecordPrefabInstancePropertyModifications(view.TitleRect);
            }
        }

        private static int UpgradeCorners(SparkSmartSwitchHud hud, bool sceneUndo)
        {
            if (!hud || hud.Views == null || hud.Views.Length == 0)
                throw new InvalidOperationException("Existing HUD pool unavailable.");
            var unique = new HashSet<SparkSmartSwitchView>();
            int missing = 0;
            foreach (var v in hud.Views)
            {
                if (!v || !v.IsConfigured || v.transform.parent != hud.transform || !unique.Add(v))
                    throw new InvalidOperationException("Invalid baked HUD pool; no upgrade applied.");
                if (!v.HasCorner)
                {
                    if (v.GetComponentInChildren<SparkSmartSwitchCorner>(true) ||
                        v.Rect.sizeDelta.x < 100 || v.Rect.sizeDelta.y < 60)
                        throw new InvalidOperationException("Inspect the existing corner or dimensions of " + v.name);
                    missing++;
                }
            }
            if (missing == 0) return 0;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!font) throw new InvalidOperationException("Built-in UI font unavailable.");
            foreach (var v in hud.Views) if (!v.HasCorner) AddCorner(v, font, sceneUndo);
            return missing;
        }

        [MenuItem(Menu + "6. Upgrade existing prefab - minimize maximize")]
        public static void UpgradePrefab()
        {
            if (Application.isPlaying || PrefabStageUtility.GetCurrentPrefabStage() != null)
            { Debug.LogWarning("[SmartSwitch] Exit Play Mode and Prefab Mode first."); return; }
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (!prefab) { BuildMenu(); return; }
            if (!EditorUtility.DisplayDialog("Upgrade Smart Switch HUD",
                "Add missing minimize/restore corners to the existing prefab? Its asset path, existing controls and scene prefab instance references are preserved.",
                "Upgrade", "Cancel")) return;
            string guid = AssetDatabase.AssetPathToGUID(PrefabPath);
            GameObject contents = null;
            try
            {
                contents = PrefabUtility.LoadPrefabContents(PrefabPath);
                var hud = contents.GetComponent<SparkSmartSwitchHud>();
                int count = UpgradeCorners(hud, false);
                if (count > 0)
                {
                    if (!PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath))
                        throw new InvalidOperationException("Prefab upgrade save failed.");
                    AssetDatabase.SaveAssets();
                    if (AssetDatabase.AssetPathToGUID(PrefabPath) != guid)
                        throw new InvalidOperationException("Unexpected prefab GUID change.");
                }
                Debug.Log("[SmartSwitch] Upgrade complete: " + count + " corners added. Existing prefab identity retained.");
            }
            catch (Exception ex) { Debug.LogError("[SmartSwitch] Upgrade stopped: " + ex.Message); }
            finally { if (contents) PrefabUtility.UnloadPrefabContents(contents); }
        }

        [MenuItem(Menu + "7. Upgrade selected scene HUD if unpacked")]
        public static void UpgradeSceneHud()
        {
            if (Application.isPlaying || PrefabStageUtility.GetCurrentPrefabStage() != null) return;
            GameObject selected = Selection.activeGameObject;
            var hud = selected ? selected.GetComponentInChildren<SparkSmartSwitchHud>(true) : null;
            if (!hud || EditorUtility.IsPersistent(hud) || !hud.gameObject.scene.IsValid())
            { Debug.LogWarning("[SmartSwitch] Select the installed scene HUD or its Canvas."); return; }
            if (!EditorUtility.DisplayDialog("Upgrade selected scene HUD",
                "Add missing corners to this scene instance. Undo is supported; the scene is not saved automatically.",
                "Upgrade", "Cancel")) return;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Upgrade Smart Switch HUD corners");
            try
            {
                int count = UpgradeCorners(hud, true);
                if (count > 0) EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
                Undo.CollapseUndoOperations(group);
                Debug.Log("[SmartSwitch] " + count + " scene corners added. Save the scene manually.", hud);
            }
            catch (Exception ex)
            {
                Undo.RevertAllDownToGroup(group);
                Debug.LogError("[SmartSwitch] Scene upgrade reverted: " + ex.Message, hud);
            }
        }

        [MenuItem(Menu + "8. Test minimize maximize prefab (read-only)")]
        public static void TestMinimizeMaximize()
        {
            if (Application.isPlaying || PrefabStageUtility.GetCurrentPrefabStage() != null) return;
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath))
            { Debug.LogWarning("[SmartSwitch] Build the HUD prefab first."); return; }
            GameObject contents = null;
            int passed = 0;
            try
            {
                contents = PrefabUtility.LoadPrefabContents(PrefabPath);
                SparkSmartSwitchHud hud = contents.GetComponent<SparkSmartSwitchHud>();
                if (!hud || hud.Views == null || hud.Views.Length == 0)
                    throw new InvalidOperationException("Pool not found.");
                foreach (var view in hud.Views)
                {
                    if (!view || !view.HasCorner) throw new InvalidOperationException("Missing upgraded corner.");
                    Vector2 expanded = view.Rect.sizeDelta;
                    var body = view.GetComponent<Button>();
                    var corner = view.GetComponentInChildren<SparkSmartSwitchCorner>(true);
                    var cornerButton = corner.GetComponent<Button>();
                    var glyph = corner.GetComponentInChildren<Text>(true);

                    view.SetPresentation(true);
                    view.Draw(false, true);
                    if (!view.IsCompact || body.interactable || !cornerButton.interactable ||
                        glyph.text != "+" || view.Rect.sizeDelta.x >= expanded.x ||
                        view.TitleRect.gameObject.activeSelf)
                        throw new InvalidOperationException("Collapse invariant failed for " + view.name);
                    passed++;

                    view.SetPresentation(false);
                    view.Draw(true, true);
                    if (view.IsCompact || !body.interactable || !cornerButton.interactable ||
                        glyph.text != "−" || view.Rect.sizeDelta != expanded ||
                        !view.TitleRect.gameObject.activeSelf)
                        throw new InvalidOperationException("Restore invariant failed for " + view.name);
                    passed++;

                    view.Draw(true, false);
                    if (body.interactable || cornerButton.interactable)
                        throw new InvalidOperationException("Blocked input invariant failed for " + view.name);
                    passed++;
                }
                Debug.Log("[SmartSwitch] PASS " + passed + " minimize/maximize prefab assertions; asset not modified.");
            }
            catch (Exception ex) { Debug.LogError("[SmartSwitch] Test failed: " + ex.Message); }
            finally { if (contents) PrefabUtility.UnloadPrefabContents(contents); }
        }

        // All grip graphics and event targets are baked here, never created during gameplay.
        private static SparkSmartSwitchAdjustmentHandle MakeAdjustmentHandle(SparkSmartSwitchView view,
            Font font, bool resize, bool sceneUndo)
        {
            var go = new GameObject(resize ? "Resize Grip" : "Move Header", typeof(RectTransform), typeof(Image));
            go.layer = view.gameObject.layer;
            go.transform.SetParent(view.Rect, false);
            var rect = (RectTransform)go.transform;
            rect.pivot = new Vector2(.5f, .5f);
            if (resize)
            {
                rect.anchorMin = rect.anchorMax = new Vector2(1, 0);
                rect.sizeDelta = new Vector2(44, 44);
                rect.anchoredPosition = new Vector2(-27, 24);
            }
            else
            {
                rect.anchorMin = new Vector2(0, 1); rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(14, -50); rect.offsetMax = new Vector2(-60, -4);
            }
            var hit = go.GetComponent<Image>();
            hit.color = resize ? new Color32(9, 27, 43, 210) : new Color32(18, 86, 111, 14);
            hit.raycastTarget = false;
            if (resize)
            {
                var outline = go.AddComponent<Outline>();
                outline.effectColor = new Color32(62, 169, 203, 185);
                outline.effectDistance = new Vector2(1, 1);
            }
            Text glyph = MakeText(rect, resize ? "Diagonal Resize Glyph" : "Drag Grip Glyph", font,
                resize ? 25 : 23, FontStyle.Bold, Vector2.zero,
                resize ? Vector2.one : new Vector2(0, 1), Vector2.zero,
                resize ? Vector2.zero : new Vector2(29, 0),
                new Color32(110, 219, 244, 255), resize ? "↘" : "≡");
            glyph.gameObject.layer = go.layer;
            glyph.alignment = TextAnchor.MiddleCenter;
            glyph.horizontalOverflow = HorizontalWrapMode.Overflow;
            glyph.verticalOverflow = VerticalWrapMode.Overflow;
            // A quiet cyan top keyline and a soft shadow make the grip readable over the workshop.
            if (!resize)
            {
                var line = MakeImage(rect, "Cyan Header Keyline", new Vector2(0, 1), Vector2.one,
                    new Vector2(2, -2), new Vector2(-2, 0), new Color32(65, 192, 228, 145));
                line.gameObject.layer = go.layer;
            }
            var shadow = glyph.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color32(0, 15, 25, 210);
            shadow.effectDistance = new Vector2(1, -1);
            var handle = go.AddComponent<SparkSmartSwitchAdjustmentHandle>();
            handle.Configure(view, hit, glyph, resize);
            if (sceneUndo) Undo.RegisterCreatedObjectUndo(go, "Add switch adjustment grip");
            return handle;
        }

        private static void AddAdjustmentHandles(SparkSmartSwitchView view, Font font, bool sceneUndo)
        {
            if (!view || !view.IsConfigured || !view.HasCorner)
                throw new InvalidOperationException("Switch requires a configured minimize/restore corner.");
            if (view.HasAdjustment) return;
            if (view.GetComponentInChildren<SparkSmartSwitchAdjustmentHandle>(true))
                throw new InvalidOperationException("An unbound adjustment grip exists on " + view.name +
                    ". Repair its references rather than creating duplicates.");
            if (sceneUndo)
            {
                Undo.RecordObject(view, "Bind switch adjustment grips");
                Undo.RecordObject(view.TitleRect, "Reserve drag grip space");
                Undo.RecordObject(view.ActionRect, "Reserve resize grip space");
                Undo.RecordObject(view.TitleRect.GetComponent<Text>(), "Fit switch identity");
            }
            Vector2 titleMin = view.TitleRect.offsetMin;
            titleMin.x = Mathf.Max(titleMin.x, 44);
            view.TitleRect.offsetMin = titleMin;
            var title = view.TitleRect.GetComponent<Text>();
            title.color = new Color32(163, 226, 242, 255);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 12;
            title.resizeTextMaxSize = Mathf.Max(12, title.fontSize);
            Vector2 actionMax = view.ActionRect.offsetMax;
            actionMax.x = Mathf.Min(actionMax.x, -53);
            view.ActionRect.offsetMax = actionMax;
            var corner = view.GetComponentInChildren<SparkSmartSwitchCorner>(true);
            if (!corner.HasCompactStatus)
            {
                if (sceneUndo) Undo.RecordObject(corner, "Bind compact switch state label");
                var status = MakeText(corner.transform, "Compact State Label", font, 14, FontStyle.Bold,
                    Vector2.zero, new Vector2(1, .32f), new Vector2(3, 2), new Vector2(-3, -2),
                    new Color32(255, 170, 79, 255), "OFF");
                status.gameObject.layer = corner.gameObject.layer;
                status.alignment = TextAnchor.MiddleCenter;
                status.gameObject.SetActive(false);
                corner.ConfigureCompactStatus(status);
                if (sceneUndo)
                {
                    Undo.RegisterCreatedObjectUndo(status.gameObject, "Add compact switch state label");
                    PrefabUtility.RecordPrefabInstancePropertyModifications(corner);
                }
            }
            var move = MakeAdjustmentHandle(view, font, false, sceneUndo);
            var resize = MakeAdjustmentHandle(view, font, true, sceneUndo);
            view.ConfigureAdjustments(move, resize);
            if (sceneUndo)
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(view);
                PrefabUtility.RecordPrefabInstancePropertyModifications(view.TitleRect);
                PrefabUtility.RecordPrefabInstancePropertyModifications(view.ActionRect);
                PrefabUtility.RecordPrefabInstancePropertyModifications(title);
            }
        }

        private static int UpgradeAdjustments(SparkSmartSwitchHud hud, bool sceneUndo)
        {
            if (!hud || hud.Views == null || hud.Views.Length == 0)
                throw new InvalidOperationException("Existing HUD pool unavailable.");
            var seen = new HashSet<SparkSmartSwitchView>();
            int count = 0;
            foreach (var v in hud.Views)
            {
                if (!v || !seen.Add(v) || !v.IsConfigured || !v.HasCorner || v.transform.parent != hud.transform)
                    throw new InvalidOperationException("Invalid baked HUD pool; no adjustment upgrade applied.");
                if (v.HasAdjustment) continue;
                if (v.GetComponentInChildren<SparkSmartSwitchAdjustmentHandle>(true))
                    throw new InvalidOperationException("Inspect incomplete adjustment handles on " + v.name);
                count++;
            }
            if (count == 0) return 0;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!font) throw new InvalidOperationException("Built-in UI font unavailable.");
            foreach (var v in hud.Views) if (!v.HasAdjustment) AddAdjustmentHandles(v, font, sceneUndo);
            return count;
        }

        [MenuItem(Menu + "9. Upgrade prefab - movable adjustable")]
        public static void UpgradeMovablePrefab()
        {
            if (Application.isPlaying || PrefabStageUtility.GetCurrentPrefabStage() != null)
            { Debug.LogWarning("[SmartSwitch] Exit Play Mode and Prefab Mode first."); return; }
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)) { BuildMenu(); return; }
            if (!EditorUtility.DisplayDialog("Upgrade Smart Switch HUD V3",
                "Bake the move header and resize grip into the existing prefab. Existing prefab identity, native switch binding, and scene instance references are preserved.",
                "Upgrade", "Cancel")) return;
            string guid = AssetDatabase.AssetPathToGUID(PrefabPath);
            GameObject contents = null;
            try
            {
                contents = PrefabUtility.LoadPrefabContents(PrefabPath);
                var hud = contents.GetComponent<SparkSmartSwitchHud>();
                int corners = UpgradeCorners(hud, false);
                int count = UpgradeAdjustments(hud, false);
                if (corners + count > 0)
                {
                    if (!PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath))
                        throw new InvalidOperationException("Prefab upgrade save failed.");
                    AssetDatabase.SaveAssets();
                    if (AssetDatabase.AssetPathToGUID(PrefabPath) != guid)
                        throw new InvalidOperationException("Unexpected prefab GUID change.");
                }
                Debug.Log("[SmartSwitch] V3 upgrade: " + count + " adjustable views, " + corners +
                    " missing corners added. Existing prefab identity retained.");
            }
            catch (Exception ex) { Debug.LogError("[SmartSwitch] V3 upgrade stopped: " + ex.Message); }
            finally { if (contents) PrefabUtility.UnloadPrefabContents(contents); }
        }

        [MenuItem(Menu + "10. Upgrade selected scene HUD V3 if unpacked")]
        public static void UpgradeMovableSceneHud()
        {
            if (Application.isPlaying || PrefabStageUtility.GetCurrentPrefabStage() != null) return;
            GameObject selected = Selection.activeGameObject;
            var hud = selected ? selected.GetComponentInChildren<SparkSmartSwitchHud>(true) : null;
            if (!hud || EditorUtility.IsPersistent(hud) || !hud.gameObject.scene.IsValid())
            { Debug.LogWarning("[SmartSwitch] Select the installed scene HUD or its Canvas."); return; }
            if (!EditorUtility.DisplayDialog("Upgrade scene HUD V3",
                "Add missing adjustment grips to this scene HUD only. Undo is supported; the scene is not saved automatically.",
                "Upgrade", "Cancel")) return;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Upgrade Smart Switch HUD V3");
            try
            {
                int corners = UpgradeCorners(hud, true);
                int count = UpgradeAdjustments(hud, true);
                if (corners + count > 0) EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
                Undo.CollapseUndoOperations(group);
                Debug.Log("[SmartSwitch] V3: " + count + " scene views upgraded. Save the scene manually.", hud);
            }
            catch (Exception ex)
            {
                Undo.RevertAllDownToGroup(group);
                Debug.LogError("[SmartSwitch] V3 scene upgrade reverted: " + ex.Message, hud);
            }
        }

        [MenuItem(Menu + "11. Test movable adjustable prefab (read-only)")]
        public static void TestMovableAdjustable()
        {
            if (Application.isPlaying || PrefabStageUtility.GetCurrentPrefabStage() != null) return;
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath))
            { Debug.LogWarning("[SmartSwitch] Build the HUD prefab first."); return; }
            GameObject contents = null;
            int passed = 0;
            try
            {
                passed += SparkSmartSwitchSelfTest.RunOrThrow();
                contents = PrefabUtility.LoadPrefabContents(PrefabPath);
                var hud = contents.GetComponent<SparkSmartSwitchHud>();
                if (!hud || hud.Views == null || hud.Views.Length == 0)
                    throw new InvalidOperationException("Pool not found.");
                foreach (var v in hud.Views)
                {
                    if (!v || !v.HasAdjustment) throw new InvalidOperationException("Missing V3 grips.");
                    var compactCorner = v.GetComponentInChildren<SparkSmartSwitchCorner>(true);
                    if (!compactCorner || !compactCorner.HasCompactStatus)
                        throw new InvalidOperationException("Missing compact state label.");
                    var handles = v.GetComponentsInChildren<SparkSmartSwitchAdjustmentHandle>(true);
                    if (handles.Length != 2 || handles[0].IsResize == handles[1].IsResize)
                        throw new InvalidOperationException("Expected exactly one move and one resize grip on " + v.name);
                    passed++;
                    v.SetPresentation(false);
                    v.Draw(false, true);
                    foreach (var handle in handles)
                        if (!handle.gameObject.activeSelf || !handle.InputEnabled)
                            throw new InvalidOperationException("Expanded grip not enabled.");
                    passed++;
                    Vector2 baseSize = v.ApplyTouchScale(56, 1f);
                    Vector2 large = v.ApplyTouchScale(56, 1.6f);
                    Vector2 small = v.ApplyTouchScale(56, .75f);
                    if (large.x <= baseSize.x || small.x > baseSize.x || small.y < 56 - .001f)
                        throw new InvalidOperationException("Scale bounds failed.");
                    passed++;
                    v.SetPresentation(true);
                    v.Draw(true, true);
                    foreach (var handle in handles)
                        if (handle.gameObject.activeSelf || handle.InputEnabled)
                            throw new InvalidOperationException("Compact grip was not suppressed.");
                    passed++;
                    if (v.GetComponent<Button>().interactable)
                        throw new InvalidOperationException("Compact tile can trigger power.");
                    var status = compactCorner.transform.Find("Compact State Label");
                    if (!status || !status.gameObject.activeSelf || status.GetComponent<Text>().text != "ON")
                        throw new InvalidOperationException("Compact native state label failed.");
                    passed++;
                    v.SetPresentation(false);
                    v.Draw(true, false);
                    foreach (var handle in handles)
                        if (handle.InputEnabled) throw new InvalidOperationException("Blocked grip is enabled.");
                    passed++;
                }
                Debug.Log("[SmartSwitch] PASS " + passed + " V3 rule and baked prefab assertions; asset not modified. Play Mode gesture checks still required.");
            }
            catch (Exception ex) { Debug.LogError("[SmartSwitch] V3 test failed: " + ex.Message); }
            finally { if (contents) PrefabUtility.UnloadPrefabContents(contents); }
        }

        private static Image MakeImage(Transform parent, string name, Vector2 amin,
            Vector2 amax, Vector2 min, Vector2 max, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var t = (RectTransform)go.transform;
            t.anchorMin = amin; t.anchorMax = amax; t.offsetMin = min; t.offsetMax = max;
            var img = go.GetComponent<Image>();
            img.color = color; img.raycastTarget = false;
            return img;
        }

        private static Text MakeText(Transform parent, string name, Font font, int size, FontStyle style,
            Vector2 amin, Vector2 amax, Vector2 min, Vector2 max, Color color, string content)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.layer = 5; go.transform.SetParent(parent, false);
            var t = (RectTransform)go.transform;
            t.anchorMin = amin; t.anchorMax = amax; t.offsetMin = min; t.offsetMax = max;
            var text = go.GetComponent<Text>();
            text.font = font; text.fontSize = size; text.fontStyle = style; text.color = color;
            text.alignment = TextAnchor.MiddleLeft; text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.text = content;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
        }

        [MenuItem(Menu + "2. Install under selected gameplay Canvas")]
        public static void Install()
        {
            if (Application.isPlaying) { Debug.LogWarning("[SmartSwitch] Exit Play Mode first."); return; }
            GameObject selected = Selection.activeGameObject;
            Canvas canvas = selected ? selected.GetComponent<Canvas>() : null;
            if (!canvas || EditorUtility.IsPersistent(canvas) || !canvas.gameObject.scene.IsValid() ||
                PrefabStageUtility.GetCurrentPrefabStage() != null ||
                canvas.rootCanvas.renderMode == RenderMode.WorldSpace || !canvas.GetComponent<GraphicRaycaster>() ||
                (canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceCamera && !canvas.rootCanvas.worldCamera))
            {
                Debug.LogWarning("[SmartSwitch] Select the existing screen-space Gameplay HUD Canvas in the open gameplay scene (not a prefab asset). It needs a GraphicRaycaster and, if camera-rendered, its UI camera.");
                return;
            }

            foreach (var existing in UnityEngine.Object.FindObjectsByType<SparkSmartSwitchHud>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (existing && existing.gameObject.scene == canvas.gameObject.scene)
                { Selection.activeGameObject = existing.gameObject; Debug.Log("[SmartSwitch] Existing HUD found; no duplicate created.", existing); return; }

            GameObject prefab = BuildPrefab();
            if (!prefab) return;
            if (!EditorUtility.DisplayDialog("Install Smart Switch HUD",
                "Add one prefab instance under " + canvas.name + " in " + canvas.gameObject.scene.name +
                "? Existing level layouts and circuit scripts remain untouched. The scene will not be saved automatically.",
                "Install", "Cancel")) return;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Install Spark Smart Switch HUD");
            GameObject obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
            Undo.RegisterCreatedObjectUndo(obj, "Install Smart Switch HUD");
            var hud = obj.GetComponent<SparkSmartSwitchHud>();
            Stretch((RectTransform)obj.transform);
            // Respect the existing Canvas's render layer. Record prefab overrides.
            foreach (Transform t in obj.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = canvas.gameObject.layer;
                PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
            }
            Undo.RecordObject(hud, "Configure Smart Switch HUD");
            hud.Configure(canvas, UniqueInScene<LevelGamePlayManager>(canvas.gameObject.scene),
                UniqueInScene<SparkGameplayController>(canvas.gameObject.scene), hud.Views);
            PrefabUtility.RecordPrefabInstancePropertyModifications(hud);
            PrefabUtility.RecordPrefabInstancePropertyModifications(obj.transform);
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            Undo.CollapseUndoOperations(group);
            Selection.activeGameObject = obj;
            if (!hud.ValidateConfiguration(out string reason))
                Debug.LogWarning("[SmartSwitch] Check HUD configuration: " + reason, hud);
            else Debug.Log("[SmartSwitch] Installed. Save the intended scene manually, enter Play Mode, and verify wired switches.", hud);
        }

        private static T UniqueInScene<T>(UnityEngine.SceneManagement.Scene scene) where T : MonoBehaviour
        {
            T result = null;
            foreach (var item in UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!item || item.gameObject.scene != scene) continue;
                if (result) return null;
                result = item;
            }
            return result;
        }

        [MenuItem(Menu + "3. Audit selected level layout (read-only)")]
        public static void AuditSelected()
        {
            GameObject selected = Selection.activeGameObject;
            if (!selected) { Debug.LogWarning("[SmartSwitch] Select a level layout prefab or its root GameObject."); return; }
            SparkLevelLayout layout = selected.GetComponentInParent<SparkLevelLayout>(true) ??
                                      selected.GetComponentInChildren<SparkLevelLayout>(true);
            if (!layout) { Debug.LogWarning("[SmartSwitch] No native level layout found in selection."); return; }
            var all = layout.GetComponentsInChildren<SparkSwitch>(true);
            var eligible = new List<SparkSwitch>();
            foreach (var sw in all)
                if (SparkSmartSwitchBinding.TryResolve(sw, out _, out _, out _)) eligible.Add(sw);
            Debug.Log("[SmartSwitch] " + layout.name + ": " + all.Length + " native switch components; " +
                eligible.Count + " eligible latching switch candidates. Others remain native internal controls.", layout);
            foreach (var sw in eligible)
                Debug.Log("[SmartSwitch] Candidate: " + sw.name + " | native object ID " + sw.ObjectId, sw);
        }

        [MenuItem(Menu + "4. Validate selected installed HUD")]
        public static void ValidateSelected()
        {
            GameObject selected = Selection.activeGameObject;
            SparkSmartSwitchHud hud = selected ? selected.GetComponentInChildren<SparkSmartSwitchHud>(true) : null;
            if (!hud) { Debug.LogWarning("[SmartSwitch] Select the installed HUD or its Canvas."); return; }
            if (EditorUtility.IsPersistent(hud))
            {
                if (hud.Views == null || hud.Views.Length == 0 ||
                    Array.Exists(hud.Views, v => !v || !v.IsConfigured || v.transform.parent != hud.transform))
                    Debug.LogError("[SmartSwitch] Prefab pool is incomplete.", hud);
                else Debug.Log("[SmartSwitch] Prefab pool valid. Select the installed HUD in the scene to validate Canvas ownership.", hud);
            }
            else if (!hud.ValidateConfiguration(out string reason)) Debug.LogError("[SmartSwitch] " + reason, hud);
            else Debug.Log("[SmartSwitch] HUD structure valid; " + hud.Views.Length + " prebuilt reusable controls.", hud);
            if (hud.Views != null && Array.Exists(hud.Views, v => v && !v.HasAdjustment))
                Debug.LogWarning("[SmartSwitch] Older controls detected: run menu 9 to upgrade the prefab, then menu 10 only if the scene HUD is unpacked.", hud);
        }
    }
}
#endif
