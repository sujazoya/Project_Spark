using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectSpark.Level123
{
    [DisallowMultipleComponent]
    public sealed class SparkL123VisualOnly : MonoBehaviour
    {
        [TextArea(2, 4)] public string notice =
            "VISUAL ONLY / NOT CERTIFIABLE. Artwork cannot prove flight-controller and motor electrical continuity, flight safety, or game objective completion.";
        public bool IsAuthoritative => false;
    }
}
