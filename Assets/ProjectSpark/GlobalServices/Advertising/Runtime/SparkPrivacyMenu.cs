#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectSpark.GlobalServices.Advertising
{
    // A small main-menu entry point. The overlay is hidden during active levels.
    sealed class SparkPrivacyMenu : MonoBehaviour
    {
        SparkPrivacyConsent consent;
        RectTransform safe, panel, rows;
        TMP_Text status;
        Button privacyOptions, refresh, adult, restricted;
        GameObject root;
        float nextCheck;
        Rect lastArea;
        Vector2Int lastSize;

        void Start()
        {
            consent = SparkPrivacyConsent.Active;
            if (!consent) { enabled = false; return; }
            consent.Changed += UpdateStatus;
            Build();
            UpdateStatus();
            Update();
        }

        void OnDestroy() { if (consent) consent.Changed -= UpdateStatus; }

        void Update()
        {
            if (!root || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + .25f;
            bool visible = SparkPrivacyConsent.SafeToShow();
            if (!visible) panel.gameObject.SetActive(false);
            if (root.activeSelf != visible) root.SetActive(visible);
            if (!visible) return;
            var area = Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size.x <= 0 || size.y <= 0 || (area == lastArea && size == lastSize)) return;
            lastArea = area;
            lastSize = size;
            safe.anchorMin = new Vector2(area.xMin / size.x, area.yMin / size.y);
            safe.anchorMax = new Vector2(area.xMax / size.x, area.yMax / size.y);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
        }

        void UpdateStatus()
        {
            if (!status) return;
            status.text = consent.Status;
            privacyOptions.gameObject.SetActive(consent.HasPrivacyOptions);
            privacyOptions.interactable = !consent.Busy;
            refresh.interactable = !consent.Busy;
            adult.interactable = !consent.Adult && !consent.Busy;
            restricted.interactable = consent.Adult;
        }

        void Build()
        {
            var canvasRoot = new GameObject("Privacy menu canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasRoot.transform.SetParent(transform, false);
            root = canvasRoot;
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960, 540);
            scaler.matchWidthOrHeight = .5f;
            safe = Rect("Safe area", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var corner = new Vector2(1, 0);
            Control(safe, "Privacy Settings", corner, corner, new Vector2(-204, 14), new Vector2(-14, 62),
                () => panel.gameObject.SetActive(!panel.gameObject.activeSelf));

            panel = Rect("Privacy choices", safe, new Vector2(.10f, .11f), new Vector2(.90f, .91f), Vector2.zero, Vector2.zero);
            panel.gameObject.AddComponent<Image>().color = new Color(.035f, .09f, .13f, .98f);
            var viewport = Rect("Viewport", panel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            viewport.gameObject.AddComponent<RectMask2D>();
            rows = Rect("Choices", viewport, new Vector2(0, 1), Vector2.one, Vector2.zero, Vector2.zero);
            rows.pivot = new Vector2(.5f, 1);
            var scroll = panel.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = rows;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var layout = rows.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 12, 12);
            layout.spacing = 5;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.UpperCenter;
            rows.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Label(Rect("Title", rows, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), "Privacy Settings", 24, 36);
            status = Label(Rect("Status", rows, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), "", 19, 37);
            adult = Row("I am 18 or older", () => consent.SetAdult(true));
            restricted = Row("Under 18 or prefer not to say", () => consent.SetAdult(false));
            privacyOptions = Row("Advertising privacy choices", consent.OpenPrivacyOptions);
            refresh = Row("Refresh privacy status", consent.Refresh);
            Row("Privacy Policy", () => Application.OpenURL(SparkPrivacyConsent.Website + "privacy-policy"));
            Row("Terms of Service", () => Application.OpenURL(SparkPrivacyConsent.Website + "terms-of-service"));
            Row("Request account and data deletion", () => Application.OpenURL(SparkPrivacyConsent.AccountDeletionUrl));
            Row("Support", () => Application.OpenURL(SparkPrivacyConsent.Website + "support"));
            if (Application.identifier == AbsoluteV13.SparkV13RemoteClient.StagingPackage && Debug.isDebugBuild)
            {
                Row("Allow Android notifications", RequestNotificationPermission);
                Row("Enable staging notifications", () => SetStagingNotifications(true));
                Row("Disable staging notifications", () => SetStagingNotifications(false));
#if DEVELOPMENT_BUILD && SPARK_V13_TELEMETRY_TEST
                var telemetry = gameObject.AddComponent<SparkStagingTelemetry>();
                Row("Opt in and send a staging Analytics event", () => { telemetry.SendStagingAnalyticsEvent(); status.text = telemetry.Status; });
                Row("Record a staging Crashlytics sample", () => { telemetry.RecordStagingCrashSample(); status.text = telemetry.Status; });
                Row("Upload pending staging crash reports once", () => { telemetry.UploadPendingStagingCrashes(); status.text = telemetry.Status; });
                Row("Turn off staging telemetry", () => { telemetry.Withdraw(); status.text = telemetry.Status; });
#endif
            }
            if (Debug.isDebugBuild) Row("Copy consent diagnostics", consent.CopyDiagnostics);
            Row("Close", () => panel.gameObject.SetActive(false));
            panel.gameObject.SetActive(false);
        }

        void RequestNotificationPermission()
        {
            var client = AbsoluteV13.SparkV13RemoteClient.Active;
            if (!client) { status.text = "Staging notifications are unavailable in this scene."; return; }
            client.RequestNativePushPermission();
            status.text = "Allow notifications in Android, then choose Enable staging notifications.";
        }

        void SetStagingNotifications(bool enabled)
        {
            var client = AbsoluteV13.SparkV13RemoteClient.Active;
            if (!client) { status.text = "Staging notifications are unavailable in this scene."; return; }
            if (!client.SetNativePushOptIn(enabled))
            {
                status.text = enabled ? "Could not enable notifications. Check Android permission and staging setup." :
                    "Could not confirm staging notification shutdown.";
                return;
            }
            status.text = enabled ? "Staging notifications enabled. Delivery requires an active signed campaign." :
                "Staging notifications disabled.";
        }

        Button Row(string text, Action action)
        {
            var button = Control(rows, text, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, action);
            var size = button.gameObject.AddComponent<LayoutElement>();
            size.preferredHeight = 48;
            size.minHeight = 48;
            return button;
        }

        static Button Control(Transform parent, string text, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax, Action action)
        {
            var rect = Rect(text, parent, min, max, offsetMin, offsetMax);
            var bg = rect.gameObject.AddComponent<Image>();
            bg.color = new Color(.11f, .27f, .34f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.onClick.AddListener(() => action());
            Label(Rect("Label", rect, Vector2.zero, Vector2.one, new Vector2(4, 1), new Vector2(-4, -1)), text, 21, 0);
            return button;
        }

        static TMP_Text Label(RectTransform rect, string text, int size, int preferredHeight)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = TMP_Settings.defaultFontAsset;
            label.text = text;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = 13;
            label.fontSizeMax = size;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            if (preferredHeight > 0) rect.gameObject.AddComponent<LayoutElement>().preferredHeight = preferredHeight;
            return label;
        }

        static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return rect;
        }
    }
}
#endif
