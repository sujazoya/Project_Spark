using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectSpark.UI
{
    /// <summary>Hover-only tooltip, configured by the Editor builder.</summary>
    [DisallowMultipleComponent]
    public sealed class SparkAILearningHoverHint : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private SparkAILearningPanel owner;
        [SerializeField] private string actionId;

        public void Configure(SparkAILearningPanel panel, string id)
        {
            owner = panel;
            actionId = id;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner != null) owner.ShowIconHint(actionId, transform as RectTransform);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (owner != null) owner.HideIconHint();
        }

        private void OnDisable()
        {
            if (owner != null) owner.HideIconHint();
        }
    }
}
