using System.Collections.Generic;
using AAAUI.VFX;
using ProjectSpark.UIManagement;
using UnityEngine;

namespace ProjectSpark.AdaptiveUI
{
    /// <summary>Native UI focus is retained. Capture state is exposed for optional native input-gate integration.</summary>
    public static class SparkAdaptiveAuthority
    {
        private static readonly HashSet<SparkAdaptivePanel> captured = new HashSet<SparkAdaptivePanel>();
        private static readonly Dictionary<string,SparkAdaptivePanel> settingsOwners = new Dictionary<string,SparkAdaptivePanel>();
        private static bool dirty, flushedWhilePaused;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics(){captured.Clear();settingsOwners.Clear();dirty=false;flushedWhilePaused=false;}
        public static bool IsAnyGestureActive => captured.Count>0;
        public static bool IsPointerCaptured(int pointerId)
        {foreach(var p in captured)if(p && p.OwnsPointer(pointerId))return true;return false;}
        internal static bool CanAdjust(bool respectWorkbench)
        {
            if (!Application.isPlaying || !Application.isFocused) return false;
            if (!respectWorkbench) return true;
            // Do not use IsGameplayInputBlocked: the panel itself may intentionally block the world.
            return !SignalWireBuilder.AnyWireDrawing && (!SparkUIManager.Instance || !SparkUIManager.Instance.IsModalOpen);
        }
        internal static void Capture(SparkAdaptivePanel panel,bool take)
        {if(take)captured.Add(panel);else captured.Remove(panel);}
        internal static bool ClaimSettings(string key,SparkAdaptivePanel panel)
        {
            if (string.IsNullOrWhiteSpace(key)) return false;
            if(settingsOwners.TryGetValue(key,out var other)&&other&&other!=panel)return false;
            settingsOwners[key]=panel;return true;
        }
        internal static void ReleaseSettings(string key,SparkAdaptivePanel panel)
        {if(!string.IsNullOrEmpty(key)&&settingsOwners.TryGetValue(key,out var other)&&other==panel)settingsOwners.Remove(key);}
        internal static void Dirty(){dirty=true;}
        internal static void FlushOnPause(bool paused)
        {
            if(!paused){flushedWhilePaused=false;return;}
            if(!flushedWhilePaused&&dirty){PlayerPrefs.Save();dirty=false;}
            flushedWhilePaused=true;
        }
        internal static void FlushOnQuit(){if(dirty){PlayerPrefs.Save();dirty=false;}}
    }
}
