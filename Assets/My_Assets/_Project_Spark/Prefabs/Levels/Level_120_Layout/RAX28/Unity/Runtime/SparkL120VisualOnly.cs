using UnityEngine;

namespace ProjectSpark.Level120
{
    [DisallowMultipleComponent]
    public sealed class SparkL120VisualOnly : MonoBehaviour
    {
        [TextArea(2, 4)] public string notice =
            "VISUAL ONLY / NOT CERTIFIABLE. Artwork is not verified power-phase wiring, torque feedback, STO qualification or objective authority.";
        public bool IsAuthoritative => false;
    }
}
