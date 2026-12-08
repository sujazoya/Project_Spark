using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectSpark.Level124
{
    [DisallowMultipleComponent]
    public sealed class SparkL124VisualOnly : MonoBehaviour
    {
        [TextArea(2, 4)] public string notice =
            "VISUAL ONLY / NOT CERTIFIABLE. Artwork cannot prove spacecraft avionics and actuator electrical continuity or safety, or game objective completion.";
        public bool IsAuthoritative => false;
    }
}
