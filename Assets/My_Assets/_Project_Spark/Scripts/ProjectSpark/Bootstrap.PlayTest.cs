#if UNITY_ANDROID || UNITY_EDITOR
using System;
using System.Collections;
using ProjectSpark.Circuit;
using ProjectSpark.Electrical;
using ProjectSpark.Gameplay;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace ProjectSpark.Bootstrap
{
    public sealed partial class Bootstrap
    {
        // Only the build copy of Bootstrap gets these references. No campaign manager,
        // profile, progression events, plan authorization or online submissions are used.
        [SerializeField, HideInInspector] private SparkLevelLayout loopLayout;
        [SerializeField, HideInInspector] private SparkElectricalSolver loopSolver;

#if UNITY_EDITOR
        [UnityEditor.Callbacks.PostProcessScene]
        static void PreparePlayTest()
        {
            if (!BuildPipeline.isBuildingPlayer || EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android) return;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != "Assets/My_Assets/_Project_Spark/Scenes/Boot/Bootstrap.unity") return;
            foreach (var root in scene.GetRootGameObjects())
                if (root.TryGetComponent<Bootstrap>(out var boot)) { boot.BindLoop(); return; }
            throw new UnityEditor.Build.BuildFailedException("No Bootstrap for Android pre-launch loop.");
        }

        internal void BindLoop()
        {
            loopLayout = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/My_Assets/_Project_Spark/Prefabs/Levels/Chapter_01/Level_01_Layout/Level_01_Layout.prefab")
                .GetComponent<SparkLevelLayout>();
            var registry = AssetDatabase.LoadAssetAtPath<SparkElectricalSolverRegistry>(
                AssetDatabase.GUIDToAssetPath("4cc61f3ccd37b7a40b098b3f1b83561f"));
            if (!loopLayout || !registry) throw new InvalidOperationException("Level 1 or native solver registry missing.");
            var host = new GameObject("Play Test Lab | isolated circuit");
            host.SetActive(false);
            host.transform.SetParent(transform, false);
            var circuit = host.AddComponent<SparkCircuitSystem>();
            loopSolver = host.AddComponent<SparkElectricalSolver>();
            var settings = new SerializedObject(loopSolver);
            settings.FindProperty("circuit").objectReferenceValue = circuit;
            settings.FindProperty("solverRegistry").objectReferenceValue = registry;
            settings.FindProperty("componentSearchRoot").objectReferenceValue = host.transform;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
#endif
#if UNITY_ANDROID && !UNITY_EDITOR
        static bool IsPlayTestLoop()
        {
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var intent = activity.Call<AndroidJavaObject>("getIntent");
                if (intent.Call<string>("getAction") != "com.google.intent.action.TEST_LOOP" ||
                    intent.Call<string>("getType") != "application/javascript" ||
                    intent.Call<int>("getIntExtra", "scenario", 1) != 1) return false;
                using var settings = new AndroidJavaClass("android.provider.Settings$System");
                using var resolver = activity.Call<AndroidJavaObject>("getContentResolver");
                return settings.CallStatic<string>("getString", resolver, "firebase.test.lab") == "true";
            }
            catch (AndroidJavaException error)
            {
                Debug.LogWarning("Test Lab marker unavailable: " + error.GetType().Name);
                return false;
            }
        }

        IEnumerator RunOnTestDevice()
        {
            bool success = false;
            using (var loop = RunCircuit())
            {
                while (true)
                {
                    try { if (!loop.MoveNext()) { success = true; break; } }
                    catch (Exception error) { Debug.LogException(error); break; }
                    yield return loop.Current;
                }
            }
            Debug.Log("SPARK_TEST_LOOP scenario=1 " + (success ? "PASS" : "FAIL"));
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            activity.Call("finish");
        }
#endif
        internal System.Collections.Generic.IEnumerator<object> RunCircuit()
        {
            if (!loopSolver || !loopLayout || loopSolver.gameObject.activeSelf ||
                FindAnyObjectByType<LevelGamePlayManager>(FindObjectsInactive.Include))
                throw new InvalidOperationException("Test requires an isolated bootstrap scene.");
            var host = loopSolver.gameObject;
            var layout = Instantiate(loopLayout, host.transform, false);
            var circuit = host.GetComponent<SparkCircuitSystem>();
            host.SetActive(true);
            try
            {
                yield return null;
                var bindings = layout.SceneBindings;
                var camera = Camera.main;
                if (camera)
                {
                    var bounds = new Bounds(layout.transform.position, Vector3.zero);
                    foreach (var renderer in layout.GetComponentsInChildren<MeshRenderer>())
                        bounds.Encapsulate(renderer.bounds);
                    Vector3 direction = new Vector3(0, 1, -.45f).normalized;
                    camera.orthographic = true;
                    camera.orthographicSize = Mathf.Max(.2f, bounds.extents.magnitude * 1.08f / Mathf.Min(camera.aspect, 1));
                    camera.transform.SetPositionAndRotation(bounds.center + direction * (bounds.size.magnitude + 1),
                        Quaternion.LookRotation(-direction));
                }
                var evaluator = new SparkLevelEvaluator(circuit, bindings);
                if (!bindings.TryGetComponent("PowerSupply_01", out var component) ||
                    !(component is SparkPowerSupply supply) || !circuit.IsEmpty)
                    throw new InvalidOperationException("Unexpected Level 1 initial state.");
                var use = new SparkInteractionContext(this, supply, SparkInteractionType.Toggle,
                    SparkToolType.Select, supply.transform.position, Vector3.up, default, supply.gameObject);
                void Power(bool on)
                {
                    if (!supply.SetOutput(on, use).Succeeded || supply.IsOutputActive != on)
                        throw new InvalidOperationException("Power control rejected.");
                }
                SparkTerminal Pin(string id) => bindings.TryGetTerminal(id, out var pin) ? pin :
                    throw new InvalidOperationException("Missing pin " + id);
                ulong Wire(string a, string b)
                {
                    if (supply.IsOutputActive || !circuit.TryCreateConnection(Pin(a), Pin(b),
                        SparkConnectionKind.Wire, SparkConnectionDirection.Bidirectional, out var link))
                        throw new InvalidOperationException("Connection rejected: " + a + " / " + b);
                    return link.Id;
                }
                Power(false);
                if (evaluator.Evaluate(layout.LevelDefinition).IsCompleted)
                    throw new InvalidOperationException("Unwired level already completed.");
                var first = Wire("Battery_positive", "Register_Input");
                yield return new WaitForSecondsRealtime(.4f);
                var second = Wire("Register_Output", "LED_Anode");
                yield return new WaitForSecondsRealtime(.4f);
                var third = Wire("LED_Cathode", "Battery_negative");
                Power(true);
                if (!loopSolver.SolveNow()) throw new InvalidOperationException(loopSolver.LastSolveDiagnostic);
                yield return new WaitForSecondsRealtime(.5f);
                for (int sample=1; sample<=3; sample++)
                {
                    if (sample>1 && !loopSolver.SolveNow()) throw new InvalidOperationException(loopSolver.LastSolveDiagnostic);
                    var result = evaluator.Evaluate(layout.LevelDefinition);
                    float voltage = Pin("Battery_positive").Voltage - Pin("Battery_negative").Voltage;
                    if (circuit.ConnectionCount != 3 || !result.IsCompleted || !result.ClosedReturn ||
                        result.SatisfiedTargetCount != 1 || result.TotalTargetCount != 1 ||
                        result.SourceShorted || result.TargetShorted || !(Mathf.Abs(voltage - 5f) < .0005f))
                        throw new InvalidOperationException($"Level 1 {result.Status}, {result.Message}, source {voltage} V");
                    Debug.Log($"SPARK_TEST_LOOP Level 1 {result.SatisfiedTargetCount}/{result.TotalTargetCount}, {voltage:F3} V, three wires. Sample {sample}/3.");
                    if (sample<3) yield return new WaitForSecondsRealtime(.5f);
                }
                Power(false);
                foreach (ulong id in new[] { third, second, first })
                    if (!circuit.TryRemoveConnection(id, out _)) throw new InvalidOperationException("Wire removal failed.");
                if (!circuit.IsEmpty || !loopSolver.SolveNow() || evaluator.Evaluate(layout.LevelDefinition).IsCompleted)
                    throw new InvalidOperationException("Power-off and disconnect failed.");
            }
            finally { host.SetActive(false); Destroy(host); }
        }
    }
}
#endif
