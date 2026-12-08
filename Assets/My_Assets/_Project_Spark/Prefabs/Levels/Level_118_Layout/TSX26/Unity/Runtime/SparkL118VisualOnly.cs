using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectSpark.Level118
{
    [DisallowMultipleComponent]
    public sealed class SparkL118VisualOnly : MonoBehaviour
    {
        [TextArea(2, 4)] public string notice =
            "VISUAL ONLY / NOT CERTIFIABLE. Artwork is not optical link wiring, solver continuity, gPTP/TSN evidence or objective authority.";
        public bool IsAuthoritative => false;
    }
}
