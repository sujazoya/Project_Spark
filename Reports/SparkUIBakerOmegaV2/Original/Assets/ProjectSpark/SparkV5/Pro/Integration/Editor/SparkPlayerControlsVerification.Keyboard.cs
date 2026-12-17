#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkPlayerControlsVerification
    {
        private const string NativeKeyboardRequest = "Logs/SparkWorkbench/player-native-keyboard.request";

        private static async Task VerifyDesktopKeyboard(SparkProLivePanel panel, SparkProExecutive spark,
            SparkEngineeringControlHub hub, LevelGamePlayManager manager, Func<Button, bool, Task> click,
            Func<bool> checkpointPreserved, Action<string> log)
        {
            using var focus = FocusGameView();
            await Wait(() => Application.isFocused, "Unity's player input focus");
            await click(Find<Button>("Chat tab", panel.transform), false);
            var field = panel.GetComponentsInChildren<TMP_InputField>().Single(input => input.isActiveAndEnabled);
            var cases = new[]
            {
                (Id: "work.connections", Expected: "valid connections", Control: "Enter"),
                (Id: "session.chapter", Expected: "ProjectSpark Academy", Control: "Game View pointer Send")
            };
            var catalog = SparkNexusCatalog.Native().ToDictionary(command => command.Id);
            var previousMode = hub.Mode;
            int modeChanges = hub.ModeAcknowledgement, operation = hub.WiringOperationRevision;
            int topology = manager.CircuitSystem.TopologyVersion;
            foreach (var test in cases)
            {
                string phrase = catalog[test.Id].Aliases[0];
                string mistyped = phrase + "x";
                int before = spark.History.Count;
                Require(string.IsNullOrEmpty(field.text), "Spark Live did not clear the preceding submission.");
                field.Select();
                field.ActivateInputField();
                await Wait(() => field.isFocused, "production Spark Live input field");
                log($"KEYBOARD READY | {test.Id} | {mistyped} | focus={Application.isFocused} | {test.Control}");
                await Wait(() => field.text == mistyped && field.isFocused &&
                    EventSystem.current.currentSelectedGameObject == field.gameObject,
                    "Windows text input focused on the production Spark Live field", 130f);
                log($"KEYBOARD TYPED | {test.Id} | {field.text}");
                await Wait(() => field.text == phrase && field.isFocused, "editing with Backspace", 65f);
                log($"KEYBOARD EDITED | {test.Id} | {phrase} | submit with {test.Control}");
                if (test.Control != "Enter") await click(Find<Button>("Send", panel.transform), false);
                await Wait(() => spark.History.Skip(before).Any(turn => turn.Speaker == "You" && turn.Text == phrase) &&
                    spark.History.Skip(before).Any(turn => turn.Speaker == "Spark" && Contains(turn.Text, test.Expected)) &&
                    field.text.Length == 0, "live answer after " + test.Control, 65f);
                Require(hub.Mode == previousMode && hub.ModeAcknowledgement == modeChanges && !hub.IsExecuting &&
                    hub.WiringOperationRevision == operation && manager.CircuitSystem.TopologyVersion == topology &&
                    checkpointPreserved(), "A text readback changed control, the native circuit or the player checkpoint.");
                log($"PASS NATURAL INPUT | {test.Id} | {phrase} | Windows desktop typing, Backspace, {test.Control} | {spark.LastAnswer.Replace('\n', ' ')}");
            }
        }

        private static GameViewFocus FocusGameView()
        {
            var view = EditorWindow.focusedWindow;
            Require(view && view.GetType().FullName == "UnityEditor.GameView", "The Editor Game View did not own window focus.");
            var focus = view.GetType().GetMethod("SetFocus", BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { typeof(bool) }, null);
            Require(focus != null, "This Unity Editor does not expose Game View player focus.");
            return new GameViewFocus(view, focus);
        }

        private sealed class GameViewFocus : IDisposable
        {
            private readonly EditorWindow view;
            private readonly MethodInfo setFocus;
            private readonly bool previous = Application.isFocused;

            public GameViewFocus(EditorWindow view, MethodInfo setFocus)
            {
                this.view = view;
                this.setFocus = setFocus;
                if (!previous) setFocus.Invoke(view, new object[] { true });
            }

            public void Dispose()
            {
                if (view && Application.isFocused != previous) setFocus.Invoke(view, new object[] { previous });
            }
        }
    }
}
#endif
