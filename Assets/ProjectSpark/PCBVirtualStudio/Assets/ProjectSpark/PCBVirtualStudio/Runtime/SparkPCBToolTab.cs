using UnityEngine;
using UnityEngine.UI;

namespace ProjectSpark.PCBVirtualStudio
{
    public sealed class SparkPCBToolTab : MonoBehaviour
    {
        [SerializeField] private int tab;
        [SerializeField] private SparkVirtualPCBWorkstation workstation;
        [SerializeField] private SparkPCBRoundedPanelGraphic frame;
        [SerializeField] private Text label;

        public void Configure(int tabId, SparkVirtualPCBWorkstation owner, SparkPCBRoundedPanelGraphic panel, Text text)
        {
            tab = tabId;
            workstation = owner;
            frame = panel;
            label = text;
        }

        private void Awake()
        {
            // Older authored Scan tabs serialized the component without its child references.
            // The same workstation and controls are already present in that hierarchy.
            if (!workstation) workstation = GetComponentInParent<SparkVirtualPCBWorkstation>(true);
            if (!frame) frame = GetComponent<SparkPCBRoundedPanelGraphic>();
            if (!label) label = GetComponentInChildren<Text>(true);
            var button = GetComponent<Button>();
            if (button != null) button.onClick.AddListener(Select);
        }

        private void OnDestroy()
        {
            var button = GetComponent<Button>();
            if (button != null) button.onClick.RemoveListener(Select);
        }

        public void Select() { if (workstation != null) workstation.SelectToolGroup(tab); }

        public void Refresh(bool selected)
        {
            if (frame != null)
                frame.SetStyle(selected ? new Color(.13f,.35f,.43f) : new Color(.06f,.11f,.19f),
                    selected ? new Color(.28f,.91f,.97f) : new Color(.20f,.37f,.49f), 9f, selected ? 2 : 1);
            if (label != null) label.color = selected ? Color.white : new Color(.56f,.72f,.79f);
        }
    }
}
