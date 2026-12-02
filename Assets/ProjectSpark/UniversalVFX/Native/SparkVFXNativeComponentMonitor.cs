using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.Electrical;
namespace ProjectSpark.UniversalVFX.Native
{
    /// <summary>Selected-component instrumentation only. Does not add effects to every powered component.</summary>
    [DisallowMultipleComponent]
    public sealed class SparkVFXNativeComponentMonitor:MonoBehaviour
    {
        public SparkVFXService service;public SparkElectricalSolver solver;public SparkSelectionController selection;
        public bool showCurrent=false,showFault=false;
        [Min(.00001f)]public float referenceAmps=.1f;
        [Min(.000001f)]public float deadband=.00001f;
        public bool HasCurrent{get;private set;} public float CurrentAmps{get;private set;}
        SparkElectricalSolver e;SparkSelectionController s;SparkElectricalComponent component;SparkVFXHandle current,fault;
        void OnEnable(){e=solver;s=selection;if(e){e.SolveCompleted+=Refresh;e.SolveFailed+=Clear;}if(s){s.SelectionChanged+=Select;Select(null,s.SelectedObject);}}
        void OnDisable(){if(e){e.SolveCompleted-=Refresh;e.SolveFailed-=Clear;}if(s)s.SelectionChanged-=Select;BindComponent(null);Clear();}
        void Select(SparkSelectable previous,SparkSelectable next){BindComponent(next?next.GetComponentInParent<SparkElectricalComponent>():null);Refresh();}
        void BindComponent(SparkElectricalComponent c){if(component)component.OperationalStateChanged-=Operational;Clear();fault.Stop();component=c;if(component){component.OperationalStateChanged+=Operational;Operational(component.OperationalState);}}
        void Operational(SparkOperationalState state){fault.Stop();if(showFault&&component&&state==SparkOperationalState.Fault&&service)fault=service.Play("component.warning",component.transform.position,component.transform);}
        void Refresh(){if(!e||!e.isActiveAndEnabled||e.IsDirty||!component||!component.isActiveAndEnabled||!e.TryCalculateComponentCurrent(component,out float amps)||float.IsNaN(amps)||float.IsInfinity(amps)){Clear();return;}
            HasCurrent=true;CurrentAmps=amps;if(!showCurrent||Mathf.Abs(amps)<=deadband||!service){current.Stop();return;}float intensity=Mathf.Clamp(Mathf.Abs(amps)/Mathf.Max(referenceAmps,.00001f),0,4);if(!current.IsAlive)current=service.Play("electrical.current_flow",component.transform.position,component.transform,intensity);else current.SetIntensity(intensity);}
        void Clear(){HasCurrent=false;CurrentAmps=0;current.Stop();}
        void LateUpdate(){if(!e||!e.isActiveAndEnabled||e.IsDirty||!component||!component.isActiveAndEnabled)Clear();if(!component||!component.isActiveAndEnabled||!showFault)fault.Stop();if(!showCurrent)current.Stop();}
    }
}
