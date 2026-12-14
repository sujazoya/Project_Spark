using UnityEngine;
using ProjectSpark.Circuit;
using ProjectSpark.Gameplay;

namespace ProjectSpark.Measurement
{
    public enum SparkMultimeterProbeColor
    {
        Red,
        Black
    }

    [DisallowMultipleComponent]
    public sealed class SparkMultimeterProbe : MonoBehaviour
    {
        [Header("Probe")]
        [SerializeField]
        private SparkMultimeter multimeter;

        [SerializeField]
        private SparkTerminal probeTerminal;

        [Header("Physical Contact")]
        [SerializeField]
        private SparkMultimeterProbe otherProbe;

        [SerializeField]
        private SparkMultimeterProbeColor probeColor =
            SparkMultimeterProbeColor.Red;

        [Header("Circuit")]
        [SerializeField]
        private SparkCircuitSystem circuit;

        private SparkTerminal connectedTerminal;

        // Normal measurement-only Probe connection.
        private ulong connectionId;
        private Object physicalOwner;
        private SparkTerminal handTarget;
        private Collider handContactCollider;
        private Vector3 handTipLocal;

        internal SparkMultimeter Meter => multimeter;
        internal bool IsHeldForMeasurement => physicalOwner;

        internal bool BeginHandContact(Object owner, Vector3 tipLocal)
        {
            if (!owner || physicalOwner || connectedTerminal || !multimeter || !probeTerminal) return false;
            physicalOwner = owner;
            handTarget = null;
            handTipLocal = tipLocal;
            return true;
        }

        internal void AimHandContact(Object owner, SparkTerminal target)
        {
            if (physicalOwner == owner) handTarget = target;
        }

        internal void EndHandContact(Object owner)
        {
            if (physicalOwner != owner) return;
            physicalOwner = null;
            handTarget = null;
            handContactCollider = null;
        }

        public SparkTerminal ProbeTerminal =>
            probeTerminal;

        public SparkTerminal ConnectedTerminal =>
            connectedTerminal;

        public SparkMultimeterProbe OtherProbe =>
            otherProbe;

        public SparkMultimeterProbeColor ProbeColor =>
            probeColor;

        private void Awake()
        {
            if (probeTerminal == null)
            {
                probeTerminal =
                    GetComponent<SparkTerminal>();
            }

            if (multimeter == null)
            {
                multimeter =
                    GetComponentInParent<SparkMultimeter>();
            }

            if (circuit == null)
            {
                circuit =
                    FindFirstObjectByType<SparkCircuitSystem>();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            TryConnect(other);
        }

        private void OnTriggerStay(Collider other)
        {
            // The shaft can enter the trigger before the conductive tip does.
            if (!physicalOwner) return;
            if (connectedTerminal && handContactCollider == other && !TouchesHandTip(other)) Disconnect();
            if (!connectedTerminal) TryConnect(other);
        }

        private void OnCollisionEnter(Collision collision)
        {
            TryConnect(collision.collider);
        }

        private void OnTriggerExit(Collider other)
        {
            TryDisconnect(other);
        }

        private void OnCollisionExit(Collision collision)
        {
            TryDisconnect(collision.collider);
        }

        // ============================================================
        // CONNECT
        // ============================================================

        private void TryConnect(Collider other)
        {
            if (probeTerminal == null)
                return;

            if (physicalOwner && (!handTarget || other.GetComponentInParent<SparkTerminal>() != handTarget ||
                !TouchesHandTip(other))) return;

            // ========================================================
            // PHYSICAL RED ↔ BLACK PROBE CONTACT
            // ========================================================

            if (otherProbe != null &&
                otherProbe != this &&
                otherProbe.multimeter == multimeter &&
                otherProbe.probeColor != probeColor)
            {
                Transform hitTransform = other.transform;

                bool belongsToOtherProbe =
                    hitTransform == otherProbe.transform ||
                    hitTransform.IsChildOf(otherProbe.transform);

                if (belongsToOtherProbe)
                {
                    multimeter?.SetProbeTipContact(true);
                    return;
                }
            }

            // ========================================================
            // FIND CIRCUIT TERMINAL
            // ========================================================

            if (circuit == null)
                return;

            SparkTerminal target =
                other.GetComponentInParent<SparkTerminal>();

            if (target == null)
                return;

            if (target == probeTerminal)
                return;

            if (connectedTerminal == target)
                return;

            if (connectedTerminal != null)
            {
                Disconnect();
            }

            connectedTerminal = target;
            if (physicalOwner) handContactCollider = other;

            // Tell multimeter which REAL circuit terminal
            // this probe is touching.
            if (multimeter != null)
            {
                multimeter.NotifyProbeConnected(
                    this,
                    target);
            }

            // ========================================================
            // NORMAL MEASUREMENT MODE
            // ========================================================
            //
            // Probe connection is measurement-only.
            //
            // CurrentDC uses the meter's actual electrical terminals
            // instead.
            // ========================================================

            if (multimeter == null ||
                !multimeter.IsCurrentMeasurementActive)
            {
                CreateMeasurementProbeConnection();
            }
        }

        private bool TouchesHandTip(Collider other)
        {
            var tip = transform.TransformPoint(handTipLocal);
            return (other.ClosestPoint(tip) - tip).sqrMagnitude <= .004f * .004f;
        }

        // ============================================================
        // NORMAL PROBE CONNECTION
        // ============================================================


/*
        private void CreateMeasurementProbeConnection()
        {
            if (circuit == null ||
                probeTerminal == null ||
                connectedTerminal == null)
            {
                return;
            }

            bool canConnect =
                connectedTerminal.CanConnectTo(
                    probeTerminal,
                    SparkConnectionKind.Probe,
                    SparkConnectionDirection.Bidirectional,
                    out string reason);

            if (!canConnect)
            {
                Debug.LogWarning(
                    $"[MULTIMETER PROBE] CONNECTION REJECTED → " +
                    $"{probeTerminal.name} -> " +
                    $"{connectedTerminal.name} | " +
                    $"Reason={reason}",
                    this);

                return;
            }

            bool created =
                circuit.TryCreateConnection(
                    probeTerminal,
                    connectedTerminal,
                    SparkConnectionKind.Probe,
                    SparkConnectionDirection.Bidirectional,
                    out SparkCircuitConnection connection);

            if (!created ||
                connection == null)
            {
                Debug.LogWarning(
                    "[MULTIMETER PROBE] PROBE CONNECTION FAILED",
                    this);

                return;
            }

            connectionId =
                connection.Id;

            ApplyProbeToMultimeter();
        }*/
        private void CreateMeasurementProbeConnection()
{
    if (circuit == null ||
        probeTerminal == null ||
        connectedTerminal == null)
    {
        Debug.Log(
            $"[MULTIMETER PROBE] CREATE FAILED → " +
            $"Circuit={circuit != null} " +
            $"ProbeTerminal={probeTerminal?.name ?? "NULL"} " +
            $"ConnectedTerminal={connectedTerminal?.name ?? "NULL"}",
            this);

        return;
    }

    bool canConnect =
        connectedTerminal.CanConnectTo(
            probeTerminal,
            SparkConnectionKind.Probe,
            SparkConnectionDirection.Bidirectional,
            out string reason);

    Debug.Log(
        $"[MULTIMETER PROBE] CAN CONNECT → " +
        $"Probe={probeTerminal.name} " +
        $"Target={connectedTerminal.name} " +
        $"Result={canConnect} " +
        $"Reason={reason ?? "NONE"}",
        this);

    if (!canConnect)
    {
        return;
    }

    bool created =
        circuit.TryCreateConnection(
            probeTerminal,
            connectedTerminal,
            SparkConnectionKind.Probe,
            SparkConnectionDirection.Bidirectional,
            out SparkCircuitConnection connection);

/*    Debug.Log(
        $"[MULTIMETER PROBE] CREATE RESULT → " +
        $"Created={created} " +
        $"Connection={(connection != null ? connection.ToString() : "NULL")}",
        this);*/

    if (!created ||
        connection == null)
    {
        return;
    }

    connectionId =
        connection.Id;

    ApplyProbeToMultimeter();
}

        // ============================================================
        // DISCONNECT
        // ============================================================

        private void TryDisconnect(Collider other)
        {
            if (physicalOwner && other != handContactCollider) return;
            // Physical probe contact.
            if (otherProbe != null &&
                otherProbe != this &&
                otherProbe.multimeter == multimeter &&
                otherProbe.probeColor != probeColor)
            {
                Transform hitTransform = other.transform;

                bool belongsToOtherProbe =
                    hitTransform == otherProbe.transform ||
                    hitTransform.IsChildOf(otherProbe.transform);

                if (belongsToOtherProbe)
                {
                    multimeter?.SetProbeTipContact(false);
                    return;
                }
            }

            if (connectedTerminal == null)
                return;

            SparkTerminal target =
                other.GetComponentInParent<SparkTerminal>();

            if (target != connectedTerminal)
                return;

            Disconnect();
        }

        private void Disconnect()
        {
            RemoveMeasurementProbeConnection();

            if (multimeter != null)
            {
                multimeter.NotifyProbeDisconnected(
                    this,
                    connectedTerminal);
            }

            connectedTerminal = null;
            handContactCollider = null;

            ClearProbeFromMultimeter();
        }

        // ============================================================
        // NORMAL PROBE CONNECTION REMOVE
        // ============================================================

        private void RemoveMeasurementProbeConnection()
        {
            if (circuit != null &&
                connectionId != 0UL)
            {
                circuit.TryRemoveConnection(
                    connectionId,
                    out _);
            }

            connectionId = 0UL;
        }

        // ============================================================
        // MULTIMETER PROBE STATE
        // ============================================================

        private void ApplyProbeToMultimeter()
        {
            if (multimeter == null)
                return;

            if (probeColor ==
                SparkMultimeterProbeColor.Red)
            {
                multimeter.SetRedProbe(
                    probeTerminal);
            }
            else
            {
                multimeter.SetBlackProbe(
                    probeTerminal);
            }
        }

        private void ClearProbeFromMultimeter()
        {
            if (multimeter == null)
                return;

            if (probeColor ==
                SparkMultimeterProbeColor.Red)
            {
                multimeter.SetRedProbe(null);
            }
            else
            {
                multimeter.SetBlackProbe(null);
            }
        }

        // ============================================================
        // CURRENT MODE
        // ============================================================

        public void EnterCurrentMeasurementMode()
        {
            if (connectedTerminal == null)
                return;

            // Remove measurement-only Probe connection.
            //
            // The actual electrical path will be:
            //
            // Circuit -> Meter Red -> Shunt -> Meter Black -> Circuit
            //
            RemoveMeasurementProbeConnection();
        }

        public void ExitCurrentMeasurementMode()
        {
            if (connectedTerminal == null)
                return;

            // Restore normal measurement-only connection.
            if (connectionId == 0UL)
            {
                CreateMeasurementProbeConnection();
            }
        }
    }
}
