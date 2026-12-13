using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.Gameplay;
using ProjectSpark.Electrical;
namespace ProjectSpark.UniversalVFX.Native {
    // A read-only reconciler: never adds components to the actual electrical devices.
    [DisallowMultipleComponent]
    public sealed class SparkVFXAutoDevices : MonoBehaviour {
        public SparkVFXService service; public SparkVFXAutoSettings settings;
        sealed class Device {public SparkOperationalState state; public SparkVFXHandle fault;}
        sealed class Burn {public SparkResistorBurn.BurnState state; public bool native; public SparkVFXHandle smoke;}
        readonly Dictionary<SparkElectricalComponent,Device> devices=new Dictionary<SparkElectricalComponent,Device>();
        readonly Dictionary<SparkResistorBurn,Burn> burns=new Dictionary<SparkResistorBurn,Burn>();
        readonly HashSet<SparkElectricalComponent> seen=new HashSet<SparkElectricalComponent>();
        readonly HashSet<SparkResistorBurn> seenBurns=new HashSet<SparkResistorBurn>();
        readonly List<SparkElectricalComponent> dead=new List<SparkElectricalComponent>();
        readonly List<SparkResistorBurn> deadBurns=new List<SparkResistorBurn>();
        readonly List<SparkResistorBurn> discoveredBurns = new();
        float next;
        public int TrackedCount=>devices.Count+burns.Count;
        public void Reconcile(SparkElectricalSolver solver,SparkLevelLayout layout,Scene scene){
            seen.Clear();seenBurns.Clear();
            if(solver&&solver.ElectricalComponents!=null)foreach(var component in solver.ElectricalComponents)if(component&&component.isActiveAndEnabled&&component.ElectricalEnabled){seen.Add(component);if(!devices.ContainsKey(component))devices.Add(component,new Device{state=component.OperationalState});}
            if (layout)
            {
                layout.GetComponentsInChildren(false, discoveredBurns);
                foreach (var b in discoveredBurns)
                {
                    if (!b || !b.isActiveAndEnabled) continue;
                    seenBurns.Add(b);
                    if (!burns.ContainsKey(b))
                        burns.Add(b, new Burn { state = SparkResistorBurn.BurnState.Normal, native = HasNativeVisual(b) });
                }
                discoveredBurns.Clear();
            }
            dead.Clear();foreach(var p in devices)if(!p.Key||!seen.Contains(p.Key)){p.Value.fault.Stop();dead.Add(p.Key);}foreach(var d in dead)devices.Remove(d);
            deadBurns.Clear();foreach(var p in burns)if(!p.Key||!seenBurns.Contains(p.Key)){p.Value.smoke.Stop();deadBurns.Add(p.Key);}foreach(var b in deadBurns)burns.Remove(b);
        }
        static bool HasNativeVisual(SparkResistorBurn b){foreach(var p in b.GetComponentsInChildren<ParticleSystem>(true))if(p)return true;foreach(var c in b.GetComponentsInChildren<Component>(true))if(c&&c.GetType().FullName=="UnityEngine.VFX.VisualEffect")return true;return false;}
        void LateUpdate(){if(!settings||!service||Time.unscaledTime<next)return;next=Time.unscaledTime+.16f;
            foreach(var p in devices){var c=p.Key;var d=p.Value;if(!c||!c.isActiveAndEnabled||!c.ElectricalEnabled){d.fault.Stop();continue;}var state=c.OperationalState;if(settings.faultIndicators&&state==SparkOperationalState.Fault&&d.state!=state){d.fault.Stop();d.fault=service.Play("natural.fault",c.transform.position,c.transform);}if(!settings.faultIndicators||state!=SparkOperationalState.Fault)d.fault.Stop();d.state=state;}
            foreach(var p in burns){var b=p.Key;var d=p.Value;if(!b||!b.isActiveAndEnabled||!settings.burnFallback||d.native){d.smoke.Stop();continue;}var state=b.State;if(state==SparkResistorBurn.BurnState.Smoking){if(!d.smoke.IsAlive)d.smoke=service.Play("natural.smoke",b.transform.position,b.transform);}else d.smoke.Stop();if(state==SparkResistorBurn.BurnState.Failed&&d.state!=state)service.Play("natural.ember",b.transform.position);d.state=state;}
        }
        public void Clear(){foreach(var d in devices.Values)d.fault.Stop();foreach(var b in burns.Values)b.smoke.Stop();devices.Clear();burns.Clear();}
        void OnDisable()=>Clear();
    }
}
