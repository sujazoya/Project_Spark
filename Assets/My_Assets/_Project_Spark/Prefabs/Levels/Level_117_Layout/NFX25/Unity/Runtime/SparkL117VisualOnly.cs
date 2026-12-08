using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectSpark.Level117
{
    [DisallowMultipleComponent]
    public sealed class SparkL117VisualOnly : MonoBehaviour
    {
        [TextArea(2, 4)] public string notice =
            "VISUAL ONLY / NOT CERTIFIABLE. Artwork is not optical link wiring, solver continuity, CRC/PTP evidence or objective authority.";
        public bool IsAuthoritative => false;
    }
}
