using System.Collections.Generic;
using UnityEngine;
using AAAUI.VFX;
using ProjectSpark.UIManagement;

namespace ProjectSpark.AdaptiveUI
{
    public static class SparkNativeWindowBridge
    {
        internal sealed class Registration
        {
            public RectTransform root;
            public string key,label,nativeId;
            public SparkNativeGeometryMode mode;
            public bool modal;
        }
        private static readonly List<Registration> pending=new List<Registration>(32);
        internal static SparkNativeWindowHost Host;
        private static SparkNativeWindowSlot capture;
        private static readonly List<RectTransform> released=new List<RectTransform>(8);
        internal static bool IsReleased(RectTransform root)=>released.Contains(root);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){pending.Clear();released.Clear();Host=null;capture=null;}
        public static bool IsGestureActive=>capture&&capture.HasPointer;
        public static bool IsScreenPointOverChrome(Vector2 point)=>Host&&!SignalWireBuilder.AnyWireDrawing&&Host.HitChrome(point);
        public static bool IsPointerCaptured(int id)=>capture&&capture.Owns(id);
        internal static bool CanCapture(SparkNativeWindowSlot slot)
            =>(!capture||capture==slot)&&!SignalWireBuilder.AnyWireDrawing&&!SparkAdaptiveAuthority.IsAnyGestureActive;
        internal static void Capture(SparkNativeWindowSlot s){capture=s;}
        internal static void Release(SparkNativeWindowSlot s){if(capture==s)capture=null;}
        public static bool Register(RectTransform root,string stableKey,string label,string nativePanelId="",
            SparkNativeGeometryMode mode=SparkNativeGeometryMode.DirectRelative,bool allowModalInner=false)
        {
            if(!Application.isPlaying||!root||string.IsNullOrWhiteSpace(stableKey))return false;
            released.RemoveAll(x=>!x||x==root);
            var r=new Registration{root=root,key=stableKey,label=string.IsNullOrWhiteSpace(label)?root.name:label,
                nativeId=nativePanelId??"",mode=mode,modal=allowModalInner};
            pending.RemoveAll(x=>!x.root||x.root==root);
            if(pending.Count>=64)return false;
            pending.Add(r);if(Host&&Host.isActiveAndEnabled)Host.TryRegister(r);return true;
        }
        internal static void Flush(SparkNativeWindowHost host)
        {released.RemoveAll(x=>!x);pending.RemoveAll(x=>!x.root);for(int i=0;i<pending.Count;i++)host.TryRegister(pending[i]);}
        public static void Unregister(RectTransform root)
        {if(!root)return;if(!released.Contains(root))released.Add(root);pending.RemoveAll(x=>!x.root||x.root==root);if(Host)Host.ReleaseRoot(root);}
        internal static SparkUIPanel GetNative(string id)
            =>!string.IsNullOrEmpty(id)&&SparkUIManager.Instance?SparkUIManager.Instance.Find(id):null;
        internal static bool ModalAllows(string id,bool explicitlyAllowed)
        {
            var m=SparkUIManager.Instance;if(ProjectSpark.CircuitGate.SparkCircuitGate.IsBlockingGameplayInput||SparkUIMonitorDashboard.IsConsoleVisible)return false;
            if(!m||!m.IsModalOpen)return true;
            if(!explicitlyAllowed||string.IsNullOrEmpty(id))return false;
            var p=GetNative(id);if(!p||!p.IsVisible||p.Layer!=SparkUILayer.Modal)return false;
            foreach(var other in m.Panels)
                if(other&&other!=p&&other.IsVisible&&(other.Layer==SparkUILayer.Modal||other.Layer==SparkUILayer.Fullscreen))return false;
            return true;
        }
    }
}
