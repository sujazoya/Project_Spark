using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectSpark.Level122
{
    [DisallowMultipleComponent]
    public sealed class SparkL122VisualOnly : MonoBehaviour
    {
        [TextArea(2, 4)] public string notice =
            "VISUAL ONLY / NOT CERTIFIABLE. Artwork cannot prove GNSS/radar/IMU electrical continuity, localization integrity, motion safety, or game objective completion.";
        public bool IsAuthoritative => false;
    }
}
