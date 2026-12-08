using System;
using UnityEngine;

namespace ProjectSpark.Level112
{
    [DisallowMultipleComponent]
    public sealed class SparkL112VisualOnly : MonoBehaviour
    {
        [SerializeField] private bool referenceOnly = true;
        [SerializeField, TextArea] private string notice =
            "Art only - cannot install parts, connect pins, energize circuits or award objectives.";
        public bool IsReferenceOnly { get { return referenceOnly; } }
    }
}
