using UnityEngine;

namespace ProjectSpark.Gameplay.Flashlight
{
    // Preserves the old instance interaction gate through the native selectable object.
    // This prefab has no assigned compartment and does not own a removal tool.
    [RequireComponent(typeof(SparkBattery))]
    public sealed class BatteryInteractable : MonoBehaviour
    {
        [SerializeField] private bool interactable = true;

        private void OnEnable()
        {
            if (!interactable)
                GetComponent<SparkBattery>().SetInteractionsEnabled(false);
        }
    }
}
