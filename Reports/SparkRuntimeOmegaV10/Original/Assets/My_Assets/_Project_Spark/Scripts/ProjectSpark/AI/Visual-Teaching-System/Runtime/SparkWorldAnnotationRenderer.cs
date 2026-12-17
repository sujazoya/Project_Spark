using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectSpark.UI.VisualTeaching
{
    [DisallowMultipleComponent]
    public sealed class SparkWorldAnnotationRenderer : MonoBehaviour
    {
        [SerializeField] private RectTransform drawArea;
        [SerializeField] private SparkTeachingVectorGraphic vectorGraphic;
        [SerializeField] private Camera sceneCamera;
        [SerializeField] private Canvas canvas;
        [SerializeField, Range(8, 80)] private int maxVisibleAnnotations = 40;

        public sealed class Annotation
        {
            internal SparkVisualCommand command;
            internal TextMeshProUGUI label;
            internal Image badge;
            internal float progress;
            internal LineRenderer worldLine;
            internal SparkWorldAnnotationRenderer owner;
            internal Vector2[] points;
            internal SparkVisualStroke glowStroke, coreStroke;
        }

        private readonly List<Annotation> items = new List<Annotation>();
        private readonly List<SparkVisualStroke> strokes = new List<SparkVisualStroke>();
        private Material worldMaterial;
        // Retain only a small number of inactive visual objects; never retain a live command or target.
        private const int RetainedPerKind = 8;
        private readonly Stack<LineRenderer> ringPool = new Stack<LineRenderer>();
        private readonly Stack<TextMeshProUGUI> labelPool = new Stack<TextMeshProUGUI>();
        private readonly Stack<TextMeshProUGUI> badgeLabelPool = new Stack<TextMeshProUGUI>();
        public int WorldGeometryCount
        {
            get
            {
                int count = 0;
                foreach (var item in items)
                    if (item.worldLine && item.worldLine.enabled) count++;
                return count;
            }
        }

        private LineRenderer RentRing()
        {
            LineRenderer line = null;
            while (ringPool.Count > 0 && !line) line = ringPool.Pop();
            if (!line)
            {
                var node = new GameObject("Spark 3D teaching ring", typeof(LineRenderer));
                node.transform.SetParent(transform, false);
                line = node.GetComponent<LineRenderer>();
                line.widthMultiplier = .035f;
                line.positionCount = 33;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
            }
            line.enabled = false;
            line.sharedMaterial = worldMaterial;
            line.gameObject.SetActive(true);
            return line;
        }

        private void RentLabel(Annotation item, SparkVisualCommand command)
        {
            bool callout = command.from != null && command.from.liveTarget;
            var pool = callout ? badgeLabelPool : labelPool;
            TextMeshProUGUI label = null;
            while (pool.Count > 0 && !label) label = pool.Pop();
            if (label && callout && (!label.transform.parent || !label.transform.parent.GetComponent<Image>()))
            {
                Destroy(label.gameObject);
                label = null;
            }
            if (!label)
            {
                var labelGo = new GameObject("AI Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                label = labelGo.GetComponent<TextMeshProUGUI>();
                label.rectTransform.SetParent(drawArea, false);
                if (callout)
                {
                    var badgeObject = new GameObject("Workbench teaching callout", typeof(RectTransform), typeof(Image));
                    item.badge = badgeObject.GetComponent<Image>();
                    label.rectTransform.SetParent(item.badge.rectTransform, false);
                }
            }
            item.label = label;
            var rect = label.rectTransform;
            label.text = command.text;
            label.fontSize = command.fontSize;
            label.textWrappingMode = TMPro.TextWrappingModes.Normal;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            if (callout)
            {
                item.badge = rect.parent.GetComponent<Image>();
                item.badge.raycastTarget = false;
                var badge = item.badge.rectTransform;
                badge.SetParent(drawArea, false);
                badge.SetAsLastSibling();
                badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(.5f, .5f);
                badge.sizeDelta = new Vector2(320, 62);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.pivot = new Vector2(.5f, .5f);
                rect.offsetMin = new Vector2(12, 5);
                rect.offsetMax = new Vector2(-12, -5);
                label.fontStyle = FontStyles.Bold;
                label.enableAutoSizing = true;
                label.fontSizeMin = 13;
                label.fontSizeMax = command.fontSize;
                label.overflowMode = TextOverflowModes.Ellipsis;
                item.badge.gameObject.SetActive(true);
            }
            else
            {
                rect.SetParent(drawArea, false);
                rect.SetAsLastSibling();
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(360f, 110f);
            }
            label.gameObject.SetActive(true);
        }

        private void Release(Annotation item, bool retain)
        {
            if (item.worldLine)
            {
                var line = item.worldLine;
                line.enabled = false;
                line.gameObject.SetActive(false);
                line.sharedMaterial = null;
                if (retain && ringPool.Count < RetainedPerKind) ringPool.Push(line);
                else Destroy(line.gameObject);
            }
            if (item.label)
            {
                var pool = item.badge ? badgeLabelPool : labelPool;
                var node = item.badge ? item.badge.gameObject : item.label.gameObject;
                node.SetActive(false);
                item.label.text = string.Empty;
                if (retain && pool.Count < RetainedPerKind) pool.Push(item.label);
                else Destroy(node);
            }
            else if (item.badge)
            {
                item.badge.gameObject.SetActive(false);
                Destroy(item.badge.gameObject);
            }
            // Public handles are never recycled: an old animation cannot mutate a newly rented visual.
            item.owner = null;
            item.command = null;
            item.label = null;
            item.badge = null;
            item.worldLine = null;
            item.points = null;
            item.glowStroke = item.coreStroke = null;
        }

        private void Awake()
        {
            if (drawArea == null) drawArea = transform as RectTransform;
            if (vectorGraphic == null) vectorGraphic = GetComponent<SparkTeachingVectorGraphic>();
            if (canvas == null) canvas = GetComponentInParent<Canvas>();
            if (sceneCamera == null) sceneCamera = Camera.main;
        }

        public Annotation Add(SparkVisualCommand command)
        {
            if (command == null || items.Count >= maxVisibleAnnotations) return null;
            Annotation item = new Annotation { command = command, progress = 0f, owner = this };
            if (command.worldGeometry && command.shape == SparkVisualShape.Ring)
            {
                if (!worldMaterial)
                {
                    var shader = Shader.Find("Sprites/Default");
                    if (shader) worldMaterial = new Material(shader);
                }
                if (worldMaterial)
                {
                    item.worldLine = RentRing();
                    item.worldLine.startColor = item.worldLine.endColor = command.color;
                }
            }
            if (command.shape == SparkVisualShape.Label)
                RentLabel(item, command);
            items.Add(item);
            Redraw();
            return item;
        }

        public void SetProgress(Annotation annotation, float progress)
        {
            if (annotation == null || annotation.owner != this) return;
            annotation.progress = Mathf.Clamp01(progress);
            Redraw();
        }

        public void SetProgressBatch(IList<Annotation> annotations, float progress)
        {
            if (annotations == null) return;
            bool any = false;
            float value = Mathf.Clamp01(progress);
            for (int i = 0; i < annotations.Count; i++)
            {
                var item = annotations[i];
                if (item == null || item.owner != this) continue;
                item.progress = value;
                any = true;
            }
            if (any) Redraw();
        }

        public void Remove(Annotation annotation)
        {
            if (annotation == null || annotation.owner != this || !items.Remove(annotation)) return;
            Release(annotation, true);
            Redraw();
        }

        public void ClearAll()
        {
            foreach (var item in items) Release(item, true);
            items.Clear();
            strokes.Clear();
            if (vectorGraphic != null) vectorGraphic.Clear();
        }

        private void LateUpdate()
        {
            // Keep labels/arrows locked to world objects as they or the camera move.
            if (items.Count > 0) Redraw();
        }

        private void OnDestroy()
        {
            foreach (var item in items) Release(item, false);
            items.Clear();
            strokes.Clear();
            if (vectorGraphic) vectorGraphic.Clear();
            while (ringPool.Count > 0)
            {
                var line = ringPool.Pop();
                if (line) Destroy(line.gameObject);
            }
            while (labelPool.Count > 0)
            {
                var label = labelPool.Pop();
                if (label) Destroy(label.gameObject);
            }
            while (badgeLabelPool.Count > 0)
            {
                var label = badgeLabelPool.Pop();
                if (label)
                {
                    var badge = label.transform.parent;
                    if (badge && badge.GetComponent<Image>()) Destroy(badge.gameObject);
                    else Destroy(label.gameObject);
                }
            }
            if (worldMaterial) Destroy(worldMaterial);
        }

        private void Redraw()
        {
            if (drawArea == null || vectorGraphic == null) return;
            strokes.Clear();
            foreach (Annotation a in items)
            {
                SparkVisualCommand c = a.command;
                if (c == null) continue;
                if (a.worldLine)
                {
                    bool valid = TryWorldPosition(c.from, out var anchor);
                    a.worldLine.enabled = valid && a.progress > 0;
                    if (a.worldLine.enabled)
                        for (int i = 0; i < a.worldLine.positionCount; i++)
                        {
                            float angle = 2 * Mathf.PI * i * a.progress / (a.worldLine.positionCount - 1);
                            a.worldLine.SetPosition(i, anchor + new Vector3(.32f * Mathf.Cos(angle), .12f, .32f * Mathf.Sin(angle)));
                        }
                    continue;
                }
                bool good = TryPoint(c.from, out Vector2 start);
                bool endGood = TryPoint(c.to, out Vector2 end);
                if (a.label != null)
                {
                    if (a.badge)
                    {
                        a.badge.gameObject.SetActive(good);
                        if (!good) continue;
                        var rect = a.badge.rectTransform;
                        Vector2 half = rect.sizeDelta * .5f;
                        Rect area = drawArea.rect;
                        start.x = Mathf.Clamp(start.x, area.xMin + half.x + 12, area.xMax - half.x - 12);
                        start.y = Mathf.Clamp(start.y, area.yMin + half.y + 12, area.yMax - half.y - 12);
                        rect.anchoredPosition = start;
                        a.badge.color = new Color(.02f, .09f, .14f, .96f * a.progress);
                        a.label.color = new Color(.80f, .96f, 1, a.progress);
                        if (endGood)
                        {
                            var points = Points(a, 2);
                            points[0] = end;
                            points[1] = start - new Vector2(0, half.y);
                            Stroke(a, points, c, a.progress, false, false);
                        }
                    }
                    else
                    {
                        a.label.gameObject.SetActive(good);
                        if (!good) continue;
                        a.label.rectTransform.anchoredPosition = start;
                        Color labelColor = c.color;
                        labelColor.a *= a.progress;
                        a.label.color = labelColor;
                    }
                    continue;
                }
                if (!good || !endGood) continue; // Never point at a guessed location.
                if (c.shape == SparkVisualShape.Line || c.shape == SparkVisualShape.Arrow)
                {
                    var points = Points(a, 2);
                    points[0] = start;
                    points[1] = end;
                    Stroke(a, points, c, a.progress, false, c.shape == SparkVisualShape.Arrow);
                }
                else if (c.shape == SparkVisualShape.Rectangle)
                {
                    Vector2 half = Vector2.Scale(c.normalizedSize, drawArea.rect.size) * .5f;
                    var points = Points(a, 4);
                    points[0] = start + new Vector2(-half.x, -half.y);
                    points[1] = start + new Vector2(-half.x, half.y);
                    points[2] = start + new Vector2(half.x, half.y);
                    points[3] = start + new Vector2(half.x, -half.y);
                    Stroke(a, points, c, a.progress, true, false);
                }
                else if (c.shape == SparkVisualShape.Ring)
                {
                    Vector2 half = Vector2.Scale(c.normalizedSize, drawArea.rect.size) * .5f;
                    Vector2[] points = Points(a, 48);
                    for (int i = 0; i < points.Length; i++)
                    {
                        float theta = i * Mathf.PI * 2f / points.Length;
                        points[i] = start + new Vector2(Mathf.Cos(theta) * half.x, Mathf.Sin(theta) * half.y);
                    }
                    Stroke(a, points, c, a.progress, true, false);
                }
            }
            vectorGraphic.SetStrokes(strokes);
        }

        private static Vector2[] Points(Annotation item, int count)
        {
            if (item.points == null || item.points.Length != count)
                item.points = new Vector2[count];
            return item.points;
        }

        private static void BindStroke(SparkVisualStroke stroke, Vector2[] points, Color color,
            float width, float progress, bool closed, bool arrow)
        {
            stroke.points = points;
            stroke.color = color;
            stroke.width = width;
            stroke.progress = progress;
            stroke.closed = closed;
            stroke.arrow = arrow;
        }

        private void Stroke(Annotation item, Vector2[] points, SparkVisualCommand c, float progress, bool closed, bool arrow)
        {
            Color glow = c.color;
            glow.a *= .17f;
            item.glowStroke ??= new SparkVisualStroke();
            item.coreStroke ??= new SparkVisualStroke();
            BindStroke(item.glowStroke, points, glow, c.thickness + 8f, progress, closed, arrow);
            BindStroke(item.coreStroke, points, c.color, c.thickness, progress, closed, arrow);
            strokes.Add(item.glowStroke);
            strokes.Add(item.coreStroke);
        }

        private bool TryPoint(SparkVisualPoint point, out Vector2 local)
        {
            local = Vector2.zero;
            if (point == null || drawArea == null) return false;
            if (point.space == SparkPointSpace.NormalizedScreen)
            {
                local = new Vector2(drawArea.rect.xMin + drawArea.rect.width * point.normalized.x,
                                    drawArea.rect.yMin + drawArea.rect.height * point.normalized.y) + point.pixelOffset;
                return true;
            }
            if (!TryWorldPosition(point, out Vector3 position)) return false;
            if (sceneCamera == null) sceneCamera = Camera.main;
            if (sceneCamera == null) return false;
            Vector3 view = sceneCamera.WorldToViewportPoint(position);
            if (view.z <= 0f || view.x < 0f || view.x > 1f || view.y < 0f || view.y > 1f) return false;
            Vector2 screen = sceneCamera.WorldToScreenPoint(position);
            Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? (canvas.worldCamera != null ? canvas.worldCamera : sceneCamera) : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(drawArea, screen, uiCamera, out local))
                return false;
            local += point.pixelOffset;
            return true;
        }

        private static bool TryWorldPosition(SparkVisualPoint point, out Vector3 position)
        {
            position = default;
            if (point == null) return false;
            if (point.liveTarget && point.liveTarget.gameObject.activeInHierarchy)
            {
                position = point.liveTarget.position;
                return true;
            }
            if (point.liveTarget != null || point.anchorId == "loaded-target") return false;
            if (!SparkTeachingAnchor.TryFind(point.anchorId, out var anchor)) return false;
            position = anchor.WorldPosition;
            return true;
        }
    }
}
