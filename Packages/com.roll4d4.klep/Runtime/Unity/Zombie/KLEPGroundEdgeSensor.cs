using System;
using Roll4d4.Klep.Behaviors;
using Roll4d4.Klep.Core;
using UnityEngine;

namespace Roll4d4.Klep.Unity
{
    /// <summary>
    /// Samples eight fixed-order downward rays around one probe frame and
    /// supplies their pure support-mask reduction to a Tandem Sensor. Physics
    /// remains entirely on this Unity adapter side of the boundary.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KLEPGroundEdgeSensor :
        MonoBehaviour,
        IKLEPObservationSource
    {
        [SerializeField]
        private string stableSensorId = string.Empty;

        [SerializeField]
        [Tooltip("Planar origin and facing for the probe ring. When omitted, this component's Transform is used.")]
        private Transform probeFrame = null;

        [SerializeField, Min(0.0001f)]
        [Tooltip("Distance from the Probe Frame to every ordinal ray origin.")]
        private float ringRadius = 0.75f;

        [SerializeField, Min(0f)]
        [Tooltip("World-up height added above the Probe Frame before each downward ray.")]
        private float rayStartHeight = 0.35f;

        [SerializeField, Min(0.0001f)]
        private float rayDistance = 0.75f;

        [SerializeField]
        [Tooltip("Layers that contain supporting ground. Exclude entity colliders.")]
        private LayerMask groundLayers = 0;

        [SerializeField]
        private QueryTriggerInteraction triggerInteraction =
            QueryTriggerInteraction.Ignore;

        [SerializeField]
        [Tooltip("Local authored OneCycle Key carrying edge support and avoidance evidence.")]
        private KLEPKeyAsset edgeDangerKey = null;

        public string StableSensorId => stableSensorId;
        public Transform ProbeFrame => probeFrame != null
            ? probeFrame
            : transform;
        public float RingRadius => ringRadius;
        public float RayStartHeight => rayStartHeight;
        public float RayDistance => rayDistance;
        public LayerMask GroundLayers => groundLayers;
        public bool HasSample { get; private set; }
        public int LastSupportedProbeMask { get; private set; }
        public int LastMissingProbeMask => HasSample
            ? KLEPEdgeObservation.AllSupportedProbeMask ^
                LastSupportedProbeMask
            : 0;
        public KLEPEdgeObservation LastObservation { get; private set; }

        /// <summary>
        /// Configures a runtime-created sensor before its owning runner
        /// initializes. The frame should normally be the existing foot probe,
        /// so Ray Start Height is measured upward from terrain level.
        /// </summary>
        public void Configure(
            string sensorId,
            Transform frame,
            float detectionRingRadius,
            float detectionRayStartHeight,
            float detectionRayDistance,
            LayerMask layers,
            QueryTriggerInteraction triggers,
            KLEPKeyAsset outputKey)
        {
            if (string.IsNullOrWhiteSpace(sensorId))
            {
                throw new ArgumentException(
                    "A non-empty stable Ground Edge sensor ID is required.",
                    nameof(sensorId));
            }

            stableSensorId = sensorId;
            probeFrame = frame;
            ringRadius = detectionRingRadius;
            rayStartHeight = detectionRayStartHeight;
            rayDistance = detectionRayDistance;
            groundLayers = layers;
            triggerInteraction = triggers;
            edgeDangerKey = outputKey ??
                throw new ArgumentNullException(nameof(outputKey));
            ValidateConfiguration();
        }

        public KLEPExecutableBase BuildExecutable(
            KLEPKeyDefinitionCache keyDefinitions)
        {
            if (keyDefinitions == null)
            {
                throw new ArgumentNullException(nameof(keyDefinitions));
            }

            ValidateConfiguration();
            KLEPKeyDefinition output =
                keyDefinitions.GetOrCompile(edgeDangerKey);
            if (output.Scope != KLEPKeyScope.Local ||
                output.DefaultLifetime != KLEPKeyLifetime.OneCycle)
            {
                throw new InvalidOperationException(
                    $"Ground Edge sensor '{stableSensorId}' requires a Local " +
                    $"OneCycle output Key, but '{output.Id}' is " +
                    $"{output.Scope}/{output.DefaultLifetime}.");
            }

            var definition = new KLEPExecutableDefinition(
                stableSensorId,
                string.IsNullOrWhiteSpace(name) ? stableSensorId : name,
                KLEPExecutableKind.Sensor,
                executionMode: KLEPExecutionMode.Tandem,
                declaredOutputs: new[] { output });
            return new KLEPEdgeObservationSensorExecutable(
                definition,
                output);
        }

        public void SampleObservation(
            KLEPExecutableBase executable,
            bool isSourceActive)
        {
            if (!(executable is KLEPEdgeObservationSensorExecutable sensor) ||
                !StringComparer.Ordinal.Equals(
                    sensor.StableId,
                    stableSensorId))
            {
                throw new InvalidOperationException(
                    $"Ground Edge sensor '{stableSensorId}' requires the edge " +
                    "observation executable created by its runner.");
            }

            if (!isSourceActive)
            {
                HasSample = false;
                LastSupportedProbeMask = 0;
                LastObservation = null;
                sensor.SetObservation(null);
                return;
            }

            ValidateConfiguration();
            PhysicsScene physicsScene =
                ProbeFrame.gameObject.scene.GetPhysicsScene();
            int supportedProbeMask = 0;
            for (int probeIndex = 0;
                 probeIndex < KLEPEdgeObservation.ProbeCount;
                 probeIndex++)
            {
                Vector3 rayOrigin = GetRayOrigin(probeIndex);
                bool supported = physicsScene.Raycast(
                    rayOrigin,
                    Vector3.down,
                    out RaycastHit _,
                    rayDistance,
                    groundLayers,
                    triggerInteraction);
                if (supported)
                {
                    supportedProbeMask |= 1 << probeIndex;
                }
            }

            HasSample = true;
            LastSupportedProbeMask = supportedProbeMask;
            KLEPEdgeObservation.TryCreate(
                supportedProbeMask,
                out KLEPEdgeObservation observation);
            LastObservation = observation;
            sensor.SetObservation(observation);
        }

        private Vector3 GetRayOrigin(int probeIndex)
        {
            KLEPEdgeObservation.GetProbeDirection(
                probeIndex,
                out double directionX,
                out double directionZ);
            Vector3 radial =
                ProbeFrame.right * (float)directionX +
                ProbeFrame.forward * (float)directionZ;
            return ProbeFrame.position +
                radial * ringRadius +
                Vector3.up * rayStartHeight;
        }

        private void ValidateConfiguration()
        {
            if (string.IsNullOrWhiteSpace(stableSensorId))
            {
                throw new InvalidOperationException(
                    $"Ground Edge sensor '{name}' requires a stable sensor ID.");
            }

            RequireFinitePositive(ringRadius, "Ring Radius");
            if (float.IsNaN(rayStartHeight) ||
                float.IsInfinity(rayStartHeight) ||
                rayStartHeight < 0f)
            {
                throw new InvalidOperationException(
                    $"Ground Edge sensor '{stableSensorId}' requires a finite " +
                    "non-negative Ray Start Height.");
            }

            RequireFinitePositive(rayDistance, "Ray Distance");
            if (groundLayers.value == 0)
            {
                throw new InvalidOperationException(
                    $"Ground Edge sensor '{stableSensorId}' requires at least " +
                    "one ground layer. Exclude entity colliders from this mask.");
            }

            if (edgeDangerKey == null)
            {
                throw new InvalidOperationException(
                    $"Ground Edge sensor '{stableSensorId}' requires an " +
                    "EdgeDanger Key asset.");
            }
        }

        private void RequireFinitePositive(float value, string fieldName)
        {
            if (float.IsNaN(value) ||
                float.IsInfinity(value) ||
                value <= 0f)
            {
                throw new InvalidOperationException(
                    $"Ground Edge sensor '{stableSensorId}' requires a finite " +
                    $"positive {fieldName}.");
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (!HasValidGizmoGeometry())
            {
                return;
            }

            for (int probeIndex = 0;
                 probeIndex < KLEPEdgeObservation.ProbeCount;
                 probeIndex++)
            {
                bool supported = HasSample &&
                    (LastSupportedProbeMask & (1 << probeIndex)) != 0;
                Gizmos.color = !HasSample
                    ? Color.yellow
                    : supported ? Color.green : Color.red;
                Vector3 origin = GetRayOrigin(probeIndex);
                Gizmos.DrawLine(
                    origin,
                    origin + Vector3.down * rayDistance);
            }

            if (LastObservation != null)
            {
                Vector3 localAvoidance = new Vector3(
                    (float)LastObservation.AvoidanceX,
                    0f,
                    (float)LastObservation.AvoidanceZ);
                Vector3 worldAvoidance =
                    ProbeFrame.TransformDirection(localAvoidance);
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(
                    ProbeFrame.position,
                    ProbeFrame.position + worldAvoidance * ringRadius);
            }
        }

        private bool HasValidGizmoGeometry()
        {
            return !float.IsNaN(ringRadius) &&
                !float.IsInfinity(ringRadius) &&
                ringRadius > 0f &&
                !float.IsNaN(rayStartHeight) &&
                !float.IsInfinity(rayStartHeight) &&
                rayStartHeight >= 0f &&
                !float.IsNaN(rayDistance) &&
                !float.IsInfinity(rayDistance) &&
                rayDistance > 0f;
        }
    }
}
