using System;
using UnityEngine;

namespace ProjectSpark.Level111
{
    [DisallowMultipleComponent]
    public sealed class SparkL111VisualOnly : MonoBehaviour
    {
        [SerializeField] private bool referenceOnly = true;
        [SerializeField, TextArea] private string notice =
            "Art only - cannot install parts, connect pins, energize circuits or award objectives.";
        public bool IsReferenceOnly { get { return referenceOnly; } }
    }
}
