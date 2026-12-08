using System;
using UnityEngine;

namespace ProjectSpark.Level114
{
    [DisallowMultipleComponent]
    public sealed class SparkL114VisualOnly : MonoBehaviour
    {
        [SerializeField] private bool referenceOnly = true;
        [SerializeField, TextArea] private string notice =
            "Art only - cannot install parts, connect pins, energize circuits or award objectives.";
        public bool IsReferenceOnly { get { return referenceOnly; } }
    }
}
