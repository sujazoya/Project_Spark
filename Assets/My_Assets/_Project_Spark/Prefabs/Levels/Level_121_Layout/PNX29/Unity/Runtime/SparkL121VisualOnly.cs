using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectSpark.Level121
{
    [DisallowMultipleComponent]
    public sealed class SparkL121VisualOnly : MonoBehaviour
    {
        [TextArea(2, 4)] public string notice =
            "VISUAL ONLY / NOT CERTIFIABLE. Artwork is not verified approved sensor electrical connectivity, perception evidence, safety qualification or objective authority.";
        public bool IsAuthoritative => false;
    }
}
