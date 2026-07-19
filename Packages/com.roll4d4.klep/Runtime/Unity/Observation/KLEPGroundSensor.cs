using System;
using Roll4d4.Klep.Behaviors;
using Roll4d4.Klep.Core;
using UnityEngine;

namespace Roll4d4.Klep.Unity
{
    /// <summary>
    /// Samples a Unity 3D overlap sphere and supplies a boolean observation to a
    /// pure Tandem sensor executable. This component has no timing callback.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KLEPGroundSensor : MonoBehaviour, IKLEPObservationSource
    {
        [SerializeField]
        [Tooltip("Stable executable identity. Compared ordinally within the runner.")]
        private string stableSensorId = string.Empty;

        [SerializeField]
        [Tooltip("Sphere center. When omitted, this component's Transform is used.")]
        private Transform center = null;

        [SerializeField, Min(0.0001f)]
        private float radius = 0.25f;

        [SerializeField]
        [Tooltip("Layers that contain ground. Keep the agent's own collider layers excluded.")]
        private LayerMask groundLayers = 0;

        [SerializeField]
        private QueryTriggerInteraction triggerInteraction =
            QueryTriggerInteraction.Ignore;

        [SerializeField]
        [Tooltip("Local authored Key definition with OneCycle lifetime.")]
        private KLEPKeyAsset groundedKey = null;

        private readonly Collider[] overlapBuffer = new Collider[1];

        public string StableSensorId => stableSensorId;
        public Transform Center => center != null ? center : transform;
        public float Radius => radius;
        public LayerMask GroundLayers => groundLayers;
        public bool LastObservation { get; private set; }

        /// <summary>
        /// Configures a sensor created by a runtime test or host. Call this
        /// before its owning KLEPNeuronRunner initializes.
        /// </summary>
        public void Configure(
            string sensorId,
            Transform sensorCenter,
            float detectionRadius,
            LayerMask layers,
            QueryTriggerInteraction triggers,
            KLEPKeyAsset outputKey)
        {
            if (string.IsNullOrWhiteSpace(sensorId))
            {
                throw new ArgumentException(
                    "A non-empty stable Ground sensor ID is required.",
                    nameof(sensorId));
            }

            stableSensorId = sensorId;
            center = sensorCenter;
            radius = detectionRadius;
            groundLayers = layers;
            triggerInteraction = triggers;
            groundedKey = outputKey ??
                throw new ArgumentNullException(nameof(outputKey));
            ValidateRadius();
            ValidateGroundLayers();
        }

        public KLEPExecutableBase BuildExecutable(
            KLEPKeyDefinitionCache keyDefinitions)
        {
            if (keyDefinitions == null)
            {
                throw new ArgumentNullException(nameof(keyDefinitions));
            }

            if (string.IsNullOrWhiteSpace(stableSensorId))
            {
                throw new InvalidOperationException(
                    $"Ground sensor '{name}' requires a non-empty stable sensor ID.");
            }

            ValidateRadius();
            ValidateGroundLayers();
            if (groundedKey == null)
            {
                throw new InvalidOperationException(
                    $"Ground sensor '{stableSensorId}' requires a grounded Key asset.");
            }

            KLEPKeyDefinition output =
                keyDefinitions.GetOrCompile(groundedKey);
            if (output.DefaultLifetime != KLEPKeyLifetime.OneCycle)
            {
                throw new InvalidOperationException(
                    $"Ground sensor '{stableSensorId}' requires output Key " +
                    $"'{output.Id}' to use OneCycle lifetime.");
            }

            if (output.Scope != KLEPKeyScope.Local)
            {
                throw new InvalidOperationException(
                    $"Ground sensor '{stableSensorId}' requires a Local output Key. " +
                    "KLEPNeuronRunner does not own or advance a Global Key store.");
            }

            var definition = new KLEPExecutableDefinition(
                stableSensorId,
                string.IsNullOrWhiteSpace(name) ? stableSensorId : name,
                KLEPExecutableKind.Sensor,
                executionMode: KLEPExecutionMode.Tandem,
                declaredOutputs: new[] { output });

            return new KLEPObservedKeySensorExecutable(definition);
        }

        public void SampleObservation(
            KLEPExecutableBase executable,
            bool isSourceActive)
        {
            if (!(executable is KLEPObservedKeySensorExecutable sensor) ||
                !StringComparer.Ordinal.Equals(sensor.StableId, stableSensorId))
            {
                throw new InvalidOperationException(
                    $"Ground sensor '{stableSensorId}' requires the observed-Key " +
                    "executable created by its KLEPNeuronRunner.");
            }

            bool grounded = false;
            if (isSourceActive)
            {
                ValidateRadius();
                ValidateGroundLayers();
                PhysicsScene physicsScene =
                    Center.gameObject.scene.GetPhysicsScene();
                grounded = physicsScene.OverlapSphere(
                    Center.position,
                    radius,
                    overlapBuffer,
                    groundLayers,
                    triggerInteraction) > 0;
            }

            LastObservation = grounded;
            sensor.SetObservation(grounded);
        }

        private void ValidateRadius()
        {
            if (float.IsNaN(radius) ||
                float.IsInfinity(radius) ||
                radius <= 0f)
            {
                throw new InvalidOperationException(
                    $"Ground sensor '{name}' requires a finite radius greater than zero.");
            }
        }

        private void ValidateGroundLayers()
        {
            if (groundLayers.value == 0)
            {
                throw new InvalidOperationException(
                    $"Ground sensor '{name}' requires at least one ground layer. " +
                    "Exclude the agent's own collider layers from this mask.");
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (float.IsNaN(radius) || float.IsInfinity(radius) || radius <= 0f)
            {
                return;
            }

            Gizmos.color = LastObservation ? Color.green : Color.red;
            Gizmos.DrawWireSphere(Center.position, radius);
        }
    }
}
