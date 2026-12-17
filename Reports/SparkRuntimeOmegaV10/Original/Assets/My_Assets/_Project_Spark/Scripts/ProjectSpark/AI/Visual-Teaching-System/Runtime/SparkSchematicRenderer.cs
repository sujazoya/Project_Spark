using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectSpark.UI.VisualTeaching
{
    [DisallowMultipleComponent]
    public sealed class SparkSchematicRenderer : MonoBehaviour, IScrollHandler, IDragHandler
    {
        [Header("Builder assigns these")]
        [SerializeField] private RectTransform viewport;
        [SerializeField] private RectTransform diagramContent;
        [SerializeField] private SparkTeachingVectorGraphic lines;
        [SerializeField] private TMP_Text captionText;
        [Header("Interaction")]
        [SerializeField, Range(.5f, 4f)] private float zoom = 1f;
        [SerializeField, Range(1f, 50f)] private float zoomSpeed = 15f;
        [SerializeField] private bool allowPan = true;
        private SparkSchematicData data;
        private readonly List<SparkVisualStroke> graphics = new List<SparkVisualStroke>();
        private readonly List<GameObject> labels = new List<GameObject>();
        private Vector2 lastSize;
        private const int SymbolRetention = 32, CardRetention = 16;
        private readonly Stack<GameObject> idleSymbols = new Stack<GameObject>();
        private readonly Stack<GameObject> idleCards = new Stack<GameObject>();
        private readonly HashSet<GameObject> activeCards = new HashSet<GameObject>();

        private void OnEnable() => Application.lowMemory += TrimAllIdle;
        private void OnDisable()
        {
            Application.lowMemory -= TrimAllIdle;
            TrimAllIdle();
        }
        private void OnDestroy()
        {
            Application.lowMemory -= TrimAllIdle;
            foreach (var item in labels) if (item) Destroy(item);
            labels.Clear();
            activeCards.Clear();
            TrimAllIdle();
        }
        private static void Trim(Stack<GameObject> pool, int keep)
        {
            while (pool.Count > keep)
            {
                var item = pool.Pop();
                if (item) Destroy(item);
            }
        }
        private void TrimAllIdle() { Trim(idleSymbols, 0); Trim(idleCards, 0); }
        private static GameObject PopValid(Stack<GameObject> pool)
        {
            while (pool.Count > 0)
            {
                var item = pool.Pop();
                if (item) return item;
            }
            return null;
        }
        private void ReleaseLabels()
        {
            for (int i = labels.Count - 1; i >= 0; i--)
            {
                var item = labels[i];
                if (!item) continue;
                item.SetActive(false);
                if (activeCards.Contains(item))
                {
                    for (int j = 1; j < 4; j++) item.transform.GetChild(j).GetComponent<TextMeshProUGUI>().text = "";
                    idleCards.Push(item);
                }
                else
                {
                    item.GetComponent<TextMeshProUGUI>().text = "";
                    idleSymbols.Push(item);
                }
            }
            labels.Clear();
            activeCards.Clear();
        }
        private GameObject AcquireCard()
        {
            var card = PopValid(idleCards);
            if (!card)
            {
                card = new GameObject("Objective", typeof(RectTransform), typeof(Image));
                card.SetActive(false);
                var stripe = new GameObject("Accent", typeof(RectTransform), typeof(Image));
                stripe.transform.SetParent(card.transform, false);
                for (int i = 0; i < 3; i++)
                {
                    var label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    label.transform.SetParent(card.transform, false);
                }
            }
            card.transform.SetParent(diagramContent, false);
            card.transform.SetAsLastSibling();
            labels.Add(card);
            activeCards.Add(card);
            return card;
        }

        private void Awake()
        {
            if (viewport == null) viewport = transform as RectTransform;
            if (diagramContent != null) diagramContent.localScale = Vector3.one * zoom;
        }

        public void Display(SparkSchematicData schematic)
        {
            data = schematic;
            Rebuild();
        }

        public void Clear()
        {
            data = null;
            Rebuild();
        }

        public void ZoomIn() => SetZoom(zoom + .2f);
        public void ZoomOut() => SetZoom(zoom - .2f);
        public void ResetView()
        {
            SetZoom(1f);
            if (diagramContent != null) diagramContent.anchoredPosition = Vector2.zero;
        }

        public void SetZoom(float value)
        {
            zoom = Mathf.Clamp(value, .65f, 2.5f);
            if (diagramContent != null) diagramContent.localScale = Vector3.one * zoom;
        }

        public void OnScroll(PointerEventData eventData)
        {
            SetZoom(zoom + Mathf.Sign(eventData.scrollDelta.y) * zoomSpeed * .01f);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!allowPan || diagramContent == null) return;
            float canvasScale = 1f;
            Canvas c = GetComponentInParent<Canvas>();
            if (c != null) canvasScale = Mathf.Max(.01f, c.scaleFactor);
            diagramContent.anchoredPosition += eventData.delta / canvasScale;
        }

        private void LateUpdate()
        {
            if (diagramContent != null && (diagramContent.rect.size - lastSize).sqrMagnitude > .01f)
                Rebuild();
        }

        public void Rebuild()
        {
            // Keep the previous set available for immediate reuse, then bound idle retention.
            try { RebuildCore(); }
            finally { Trim(idleSymbols, SymbolRetention); Trim(idleCards, CardRetention); }
        }

        private void RebuildCore()
        {
            ReleaseLabels();
            graphics.Clear();
            if (lines == null || diagramContent == null) return;
            Vector2 size = diagramContent.rect.size;
            lastSize = size;
            if (data == null)
            {
                lines.Clear();
                if (captionText != null) captionText.text = "No verified schematic loaded";
                return;
            }
            if (captionText != null) captionText.text = data.caption;
            if (data.objectiveCards != null)
            {
                DrawObjectiveCards(data.objectiveCards, size);
                lines.Clear();
                return;
            }
            if (data.wires != null)
                foreach (SparkSchematicWire wire in data.wires)
                {
                    if (wire == null || wire.points == null || wire.points.Length < 2) continue;
                    Vector2[] pts = new Vector2[wire.points.Length];
                    for (int i = 0; i < pts.Length; i++) pts[i] = Local(wire.points[i], size);
                    Add(pts, wire.energized ? new Color(.98f, .72f, .23f, 1f) : wire.color, 3f);
                }
            if (data.parts != null)
                foreach (SparkSchematicPart part in data.parts)
                    if (part != null) DrawPart(part, size);
            lines.SetStrokes(graphics);
        }

        private static Vector2 Local(Vector2 normalized, Vector2 size) =>
            new Vector2((normalized.x - .5f) * size.x, (normalized.y - .5f) * size.y);

        private void DrawObjectiveCards(SparkObjectiveCard[] cards, Vector2 size)
        {
            if (cards.Length == 0)
            {
                MakeLabel("No configured objectives", Vector2.zero, Color.white, size.x * .8f, 20);
                return;
            }
            int columns = size.x >= 460 && cards.Length > 1 ? 2 : 1;
            int rows = Mathf.CeilToInt(cards.Length / (float)columns);
            const float gutter = 10f;
            float width = (size.x - gutter * (columns + 1)) / columns;
            float height = Mathf.Clamp((size.y - gutter * (rows + 1)) / rows, 54f, 115f);
            for (int i = 0; i < cards.Length; i++)
            {
                var item = cards[i];
                var card = AcquireCard();
                card.name = "Objective " + (i + 1);
                var rect = (RectTransform)card.transform;
                rect.SetParent(diagramContent, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                rect.anchoredPosition = new Vector2(gutter + (i % columns) * (width + gutter),
                    -gutter - (i / columns) * (height + gutter));
                rect.sizeDelta = new Vector2(width, height);
                var background = card.GetComponent<Image>();
                background.color = new Color(.037f, .095f, .137f);
                background.raycastTarget = false;

                var stripe = rect.GetChild(0).GetComponent<Image>();
                stripe.rectTransform.anchorMin = new Vector2(0, 0);
                stripe.rectTransform.anchorMax = new Vector2(0, 1);
                stripe.rectTransform.offsetMin = Vector2.zero;
                stripe.rectTransform.offsetMax = new Vector2(3, 0);
                stripe.color = item.Accent;
                stripe.raycastTarget = false;

                CardLabel(rect.GetChild(1).GetComponent<TextMeshProUGUI>(), item.Status, item.Accent, 8, 18, 12, true);
                CardLabel(rect.GetChild(2).GetComponent<TextMeshProUGUI>(), item.Title, new Color(.90f, .96f, .99f), 27, Mathf.Min(32, height - 29), 19, true);
                var description = rect.GetChild(3).GetComponent<TextMeshProUGUI>();
                bool showDescription = height >= 85 && !string.IsNullOrWhiteSpace(item.Description);
                description.gameObject.SetActive(showDescription);
                if (showDescription)
                    CardLabel(description, item.Description, new Color(.68f, .80f, .87f), 61, height - 64, 14, false);
                card.SetActive(true);
            }
        }

        private static void CardLabel(TextMeshProUGUI text, string content, Color color, float top, float height, int size, bool bold)
        {
            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = rect.pivot = new Vector2(1, 1);
            rect.offsetMin = new Vector2(13, -top - height);
            rect.offsetMax = new Vector2(-8, -top);
            text.text = content;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text.enableAutoSizing = true;
            text.fontSizeMin = 11;
            text.fontSizeMax = size;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.color = color;
            text.raycastTarget = false;
        }

        private void Add(Vector2[] points, Color color, float width = 3f, bool closed = false)
        {
            Color glow = color;
            glow.a *= .14f;
            graphics.Add(new SparkVisualStroke { points = points, color = glow, width = width + 6f, closed = closed });
            graphics.Add(new SparkVisualStroke { points = points, color = color, width = width, closed = closed });
        }

        private void DrawPart(SparkSchematicPart part, Vector2 size)
        {
            Vector2 p = Local(part.position, size);
            Color c = part.color;
            const float w = 32f;
            switch (part.kind)
            {
                case SparkSchematicKind.Resistor:
                    Add(new [] { p + new Vector2(-w,0), p + new Vector2(-23,0), p + new Vector2(-17,11),
                        p + new Vector2(-9,-11), p + new Vector2(-1,11), p + new Vector2(7,-11),
                        p + new Vector2(15,11), p + new Vector2(23,0), p + new Vector2(w,0) }, c);
                    break;
                case SparkSchematicKind.Battery:
                    Add(new [] {p + new Vector2(-12,-22),p + new Vector2(-12,22)}, c, 4f);
                    Add(new [] {p + new Vector2(12,-12),p + new Vector2(12,12)}, c, 4f);
                    Add(new [] {p + new Vector2(-w,0),p + new Vector2(-12,0)}, c);
                    Add(new [] {p + new Vector2(12,0),p + new Vector2(w,0)}, c);
                    break;
                case SparkSchematicKind.Capacitor:
                    Add(new [] {p + new Vector2(-7,-18),p + new Vector2(-7,18)}, c, 4);
                    Add(new [] {p + new Vector2(7,-18),p + new Vector2(7,18)}, c, 4);
                    Add(new [] {p + new Vector2(-w,0),p + new Vector2(-7,0)}, c);
                    Add(new [] {p + new Vector2(7,0),p + new Vector2(w,0)}, c);
                    break;
                case SparkSchematicKind.LED:
                case SparkSchematicKind.Diode:
                    Add(new [] {p + new Vector2(-w,0),p + new Vector2(-14,0)}, c);
                    Add(new [] {p + new Vector2(14,0),p + new Vector2(w,0)}, c);
                    Add(new [] {p + new Vector2(-14,-13),p + new Vector2(-14,13),p + new Vector2(13,0)}, c, 3, true);
                    Add(new [] {p + new Vector2(14,-15),p + new Vector2(14,15)}, c, 4);
                    if (part.kind == SparkSchematicKind.LED)
                    {
                        Add(new [] {p + new Vector2(6,19),p + new Vector2(20,33)}, c, 2);
                        Add(new [] {p + new Vector2(17,19),p + new Vector2(31,33)}, c, 2);
                    }
                    break;
                case SparkSchematicKind.Switch:
                    Add(new [] {p + new Vector2(-w,0),p + new Vector2(-14,0)}, c);
                    Add(new [] {p + new Vector2(14,0),p + new Vector2(w,0)}, c);
                    Add(new [] {p + new Vector2(-14,0),p + new Vector2(12,17)}, c);
                    break;
                case SparkSchematicKind.Ground:
                    Add(new [] {p + new Vector2(0,18), p + new Vector2(0,0)}, c);
                    Add(new [] {p + new Vector2(-20,0),p + new Vector2(20,0)}, c);
                    Add(new [] {p + new Vector2(-13,-7),p + new Vector2(13,-7)}, c);
                    Add(new [] {p + new Vector2(-6,-14),p + new Vector2(6,-14)}, c);
                    break;
                case SparkSchematicKind.Meter:
                    // Compact LCD body with two sensing terminals, A and B.
                    Add(new [] {p + new Vector2(-34,-23),p + new Vector2(34,-23),
                        p + new Vector2(34,23),p + new Vector2(-34,23)}, c, 3, true);
                    Add(new [] {p + new Vector2(-26,-14),p + new Vector2(26,-14),
                        p + new Vector2(26,14),p + new Vector2(-26,14)}, c, 1.7f, true);
                    MakeLabel("LCD", p + new Vector2(0,0), c, 56, 13);
                    MakeLabel("A+", p + new Vector2(-48,10), c, 34, 12);
                    MakeLabel("B-", p + new Vector2(48,-10), c, 34, 12);
                    break;
                case SparkSchematicKind.Generic:
                    // Junction dots are small rather than large obstructive rings.
                    Vector2[] dot = new Vector2[20];
                    for (int i = 0; i < dot.Length; i++)
                    {
                        float a = i * Mathf.PI * 2f / dot.Length;
                        dot[i] = p + new Vector2(Mathf.Cos(a)*5f, Mathf.Sin(a)*5f);
                    }
                    Add(dot, c, 3f, true);
                    break;
                default:
                    Vector2[] ring = new Vector2[32];
                    for (int i = 0; i < ring.Length; i++)
                    {
                        float a = i * Mathf.PI * 2 / ring.Length;
                        ring[i] = p + new Vector2(Mathf.Cos(a) * 22, Mathf.Sin(a) * 22);
                    }
                    Add(ring, c, 3, true);
                    break;
            }
            if (!string.IsNullOrWhiteSpace(part.label))
            {
                float labelOffset = part.kind == SparkSchematicKind.Meter ? -47f : -40f;
                MakeLabel(part.label, p + new Vector2(0,labelOffset), c, 116, 14);
            }
        }

        private void MakeLabel(string content, Vector2 at, Color color, float width, int fontSize)
        {
            if (string.IsNullOrWhiteSpace(content)) return;
            GameObject go = PopValid(idleSymbols);
            if (!go)
            {
                go = new GameObject("Symbol Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                go.SetActive(false);
            }
            go.transform.SetParent(diagramContent, false);
            go.transform.SetAsLastSibling();
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f,.5f);
            rt.sizeDelta = new Vector2(width, 25f);
            rt.anchoredPosition = at;
            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
            text.text = content;
            text.fontSize = fontSize;
            text.enableAutoSizing = true;
            text.fontSizeMin = 10;
            text.fontSizeMax = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.raycastTarget = false;
            labels.Add(go);
            go.SetActive(true);
        }

    }
}
