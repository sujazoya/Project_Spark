using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectSpark.Level115
{
    [DisallowMultipleComponent]
    public sealed class SparkL115VisualOnly : MonoBehaviour
    {
        [TextArea(2, 4)] public string notice =
            "VISUAL ONLY / NOT CERTIFIABLE. Artwork is not solder, copper connectivity, real cryptographic verification, or gameplay evidence.";
        public bool IsAuthoritative => false;
    }
}
