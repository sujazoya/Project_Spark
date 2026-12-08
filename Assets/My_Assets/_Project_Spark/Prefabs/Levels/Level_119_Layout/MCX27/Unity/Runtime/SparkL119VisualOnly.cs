using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectSpark.Level119
{
    [DisallowMultipleComponent]
    public sealed class SparkL119VisualOnly : MonoBehaviour
    {
        [TextArea(2, 4)] public string notice =
            "VISUAL ONLY / NOT CERTIFIABLE. Artwork is not verified power-phase wiring, torque feedback, STO qualification or objective authority.";
        public bool IsAuthoritative => false;
    }
}
