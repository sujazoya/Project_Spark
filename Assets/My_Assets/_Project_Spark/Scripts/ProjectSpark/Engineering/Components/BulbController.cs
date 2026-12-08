using UnityEngine;

namespace ProjectSpark.Gameplay.Level01
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class BulbController : MonoBehaviour
    {
        [SerializeField] private MeshRenderer bulb;
        [SerializeField] private Light pointLight;
        [SerializeField, Min(0f)] private float intensity = 9f;
        [SerializeField] private AudioClip turnOn;
        [SerializeField] private SparkElectricalComponent electricalSource;

        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        private Material material;
        private Material originalMaterial;
        private AudioSource audioSource;
        private bool powered;

        private void Awake()
        {
            audioSource = GetComponent<AudioSource>();
            if (bulb && bulb.sharedMaterial)
            {
                originalMaterial = bulb.sharedMaterial;
                material = new Material(originalMaterial);
                bulb.sharedMaterial = material;
                material.EnableKeyword("_EMISSION");
            }
            SetPowered(false);
        }

        private void OnEnable()
        {
            if (!electricalSource) return;
            electricalSource.ElectricalStateChanged += ApplyElectricalState;
            ApplyElectricalState(electricalSource.ElectricalState);
        }

        private void OnDisable()
        {
            if (electricalSource) electricalSource.ElectricalStateChanged -= ApplyElectricalState;
            SetPowered(false);
        }

        private void OnDestroy()
        {
            if (!material) return;
            if (bulb && bulb.sharedMaterial == material) bulb.sharedMaterial = originalMaterial;
            Destroy(material);
        }

        private void ApplyElectricalState(SparkElectricalState state)
        {
            SetPowered(state.Conduction == SparkConductionState.Conducting && Mathf.Abs(state.Current) > 0.000001f);
        }

        public void SetPowered(bool value)
        {
            if (material) material.SetColor(Emission, value ? Color.yellow * intensity : Color.black);
            if (pointLight) pointLight.enabled = value;
            if (value && !powered && audioSource && turnOn) audioSource.PlayOneShot(turnOn);
            powered = value;
        }
    }
}
