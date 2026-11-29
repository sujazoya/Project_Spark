using UnityEngine;

namespace ProjectSpark.AdaptiveBody
{
    /// <summary>Optional holographic property-block pulse on existing renderers. No meshes or hands created.</summary>
    [DisallowMultipleComponent]
    public sealed class SparkAdaptiveBodyVisuals : MonoBehaviour
    {
        [SerializeField] private bool enableVisuals;
        [SerializeField] private SparkAdaptiveBodyOrchestrator orchestrator;
        [SerializeField] private Renderer[] originalArmRenderers = new Renderer[0];
        [SerializeField] private string shaderProperty = "_SelectedAmount";
        [SerializeField, Range(0,2f)] private float activeValue=.35f;
        [SerializeField, Range(0.1f,20f)] private float response=7f;
        private MaterialPropertyBlock propertyBlock;
        private int propertyId;
        private float value;
        private void Awake()
        {
            propertyId=Shader.PropertyToID(shaderProperty);
            propertyBlock=new MaterialPropertyBlock();
            if(!orchestrator) orchestrator=GetComponent<SparkAdaptiveBodyOrchestrator>();
        }
        private void LateUpdate()
        {
            if(!enableVisuals) return;
            float target=orchestrator && orchestrator.CurrentState==SparkAdaptiveBodyOrchestrator.State.NativeExecuting?activeValue:0f;
            value=Mathf.Lerp(value,target,1f-Mathf.Exp(-response*Time.deltaTime));
            for(int i=0;i<originalArmRenderers.Length;i++)
            {
                Renderer r=originalArmRenderers[i]; if(!r || !r.sharedMaterial || !r.sharedMaterial.HasProperty(propertyId)) continue;
                r.GetPropertyBlock(propertyBlock);
                propertyBlock.SetFloat(propertyId,value);
                r.SetPropertyBlock(propertyBlock);
            }
        }
        private void OnDisable()
        {
            if(propertyBlock==null) propertyBlock=new MaterialPropertyBlock();
            for(int i=0;i<originalArmRenderers.Length;i++)
            {
                Renderer r=originalArmRenderers[i]; if(!r) continue;
                r.GetPropertyBlock(propertyBlock); propertyBlock.SetFloat(propertyId,0f); r.SetPropertyBlock(propertyBlock);
            }
        }
    }
}
