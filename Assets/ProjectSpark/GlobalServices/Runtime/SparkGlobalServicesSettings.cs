using System;
using UnityEngine;
namespace ProjectSpark.GlobalServices
{
    [CreateAssetMenu(menuName="Project Spark/Global Services Settings")]
    public sealed class SparkGlobalServicesSettings : ScriptableObject
    {
        [Serializable] public sealed class Entry { public ServiceId id; public ServiceMode mode; }
        public SparkEnvironment environment = SparkEnvironment.Development;
        public bool autoStartInEditor = false;
        public Entry[] services = Array.Empty<Entry>();
        public ServiceMode ModeFor(ServiceId id)
        {
            ServiceMode result=ServiceMode.Disabled; bool found=false;
            foreach(var entry in services ?? Array.Empty<Entry>()) if(entry!=null && entry.id==id) {
                if(found) return ServiceMode.Disabled; found=true; result=entry.mode;
            }
            return result;
        }
    }
}
