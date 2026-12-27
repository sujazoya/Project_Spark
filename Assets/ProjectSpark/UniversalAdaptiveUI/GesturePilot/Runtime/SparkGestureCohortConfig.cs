using System;
using UnityEngine;

namespace ProjectSpark.AdaptiveUI.GesturePilot
{
    // Editor-authored allowlist, on the existing Wire Manager owner. No visuals or Update.
    [DisallowMultipleComponent]
    public sealed class SparkGestureCohortConfig : MonoBehaviour
    {
        [Serializable] public sealed class Route
        {
            public string key;
            public RectTransform reviewedVisual;
            public bool nativeGenerated;
            [Tooltip("Enable only after verifying the existing native launcher restores this minimized panel.")]
            public bool minimizeVerified;
            public SparkAdaptivePanel legacy;
            public bool legacyWasEnabled;
            public GameObject toolbar, resize;
            public bool toolbarWasActive, resizeWasActive;
        }
        public static bool LegacyRetired => true;
        public Route[] routes = Array.Empty<Route>();
        public bool MinimizeAllowed(string key,RectTransform actual)
        {
            if(!Allows(key,actual))return false;
            foreach(var route in routes)if(route!=null && route.key==key)return route.minimizeVerified;
            return false;
        }

        public bool Allows(string key,RectTransform actual)
        {
            if(!actual || routes==null)return false;
            foreach(var route in routes)
                if(route!=null && route.key==key &&
                    (route.nativeGenerated || route.reviewedVisual==actual))return true;
            return false;
        }
    }
}
