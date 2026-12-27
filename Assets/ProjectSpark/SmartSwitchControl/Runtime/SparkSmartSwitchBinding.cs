using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.SmartSwitchControl
{
    /// <summary>Optional, deliberate authoring override. Never put this on an automatic contact,
    /// momentary button, multi-throw switch, relay, safety interlock or PCB continuity element.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Project Spark/Smart Switch/Latching Switch Binding")]
    public sealed class SparkSmartSwitchBinding : MonoBehaviour
    {
        public enum Permission { Exclude = 0, IncludePlayerLatchingSwitch = 1 }
        [SerializeField] private Permission permission = Permission.Exclude;
        [SerializeField] private Transform worldAnchor;
        [SerializeField] private string displayLabel;
        public Permission ControlPermission => permission;
        public Transform WorldAnchor => worldAnchor;
        public string DisplayLabel => displayLabel;

        /// <summary>Physical SPST auto-eligibility, or a deliberate explicit latching override.
        /// The marker must live on the native switch object; no name-based guesses.</summary>
        public static bool TryResolve(SparkSwitch source, out SwitchLeverController lever,
            out SparkInteractable interaction, out SparkSmartSwitchBinding binding)
        {
            lever = null;
            interaction = null;
            binding = null;
            if (!source || !source.InputTerminal || !source.OutputTerminal ||
                source.InputTerminal == source.OutputTerminal) return false;
            source.TryGetComponent(out lever);
            source.TryGetComponent(out interaction);
            source.TryGetComponent(out binding);
            if (binding && binding.ControlPermission == Permission.Exclude) return false;
            // A multi-position lever is never eligible for a generic two-state UI.
            if (lever && (lever.IndexedSwitch || lever.PositionCount != 2 || lever.Switch != source)) return false;
            if (binding && binding.ControlPermission == Permission.IncludePlayerLatchingSwitch)
                return true;
            // Require actual authoring evidence of player interaction and a native binary lever.
            return lever && interaction && interaction.Type.ToString() == "SwitchLever";
        }
    }
}
