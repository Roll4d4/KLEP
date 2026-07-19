using System;
using Roll4d4.Klep.Behaviors;
using Roll4d4.Klep.Core;
using Roll4d4.Klep.Unity;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Roll4d4.Klep.ZombieTest
{
    /// <summary>
    /// Projects the current mouse position onto a mathematical horizontal plane
    /// through the controlled body. The immutable world point is sampled only
    /// when the owning runner requests its observation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KLEPMouseAimInputSensor : MonoBehaviour,
        IKLEPObservationSource
    {
        [SerializeField]
        private string stableSensorId = "sensor.player.mouse-aim";

        [SerializeField]
        private Camera sourceCamera = null;

        [SerializeField]
        private Transform planeReference = null;

        [SerializeField]
        private KLEPKeyAsset mouseAimKey = null;

        public string StableSensorId => stableSensorId;
        public bool HasAim { get; private set; }
        public Vector3 LastAimWorldPoint { get; private set; }

        public void Configure(
            string sensorId,
            Camera camera,
            Transform aimPlaneReference,
            KLEPKeyAsset outputKey)
        {
            if (isActiveAndEnabled)
            {
                throw new InvalidOperationException(
                    "Configure the mouse aim sensor before activating its GameObject.");
            }

            stableSensorId = sensorId;
            sourceCamera = camera;
            planeReference = aimPlaneReference;
            mouseAimKey = outputKey;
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
                keyDefinitions.GetOrCompile(mouseAimKey);
            if (output.Scope != KLEPKeyScope.Local ||
                output.DefaultLifetime != KLEPKeyLifetime.OneCycle)
            {
                throw new InvalidOperationException(
                    $"Mouse aim sensor '{stableSensorId}' requires output Key " +
                    $"'{output.Id}' to be Local and OneCycle.");
            }

            var definition = new KLEPExecutableDefinition(
                stableSensorId,
                "Observe mouse world aim",
                KLEPExecutableKind.Sensor,
                executionMode: KLEPExecutionMode.Tandem,
                declaredOutputs: new[] { output });
            return new KLEPMouseAimSensorExecutable(definition, output);
        }

        public void SampleObservation(
            KLEPExecutableBase executable,
            bool isSourceActive)
        {
            if (!(executable is KLEPMouseAimSensorExecutable sensor) ||
                !StringComparer.Ordinal.Equals(sensor.StableId, stableSensorId))
            {
                throw new InvalidOperationException(
                    $"Mouse aim sensor '{stableSensorId}' requires the mouse " +
                    "executable created by its KLEPNeuronRunner.");
            }

            KLEPMouseAimObservation observation = null;
            Mouse mouse = isSourceActive ? Mouse.current : null;
            if (mouse != null &&
                sourceCamera != null &&
                sourceCamera.isActiveAndEnabled &&
                TryProjectToAimPlane(
                    mouse.position.ReadValue(),
                    out Vector3 worldPoint))
            {
                LastAimWorldPoint = worldPoint;
                HasAim = true;
                observation = new KLEPMouseAimObservation(
                    worldPoint.x,
                    worldPoint.y,
                    worldPoint.z);
            }
            else
            {
                HasAim = false;
            }

            sensor.SetObservation(observation);
        }

        private bool TryProjectToAimPlane(
            Vector2 screenPosition,
            out Vector3 worldPoint)
        {
            worldPoint = default;
            if (!IsFinite(screenPosition.x) || !IsFinite(screenPosition.y))
            {
                return false;
            }

            Ray ray = sourceCamera.ScreenPointToRay(screenPosition);
            var plane = new Plane(
                Vector3.up,
                new Vector3(0f, planeReference.position.y, 0f));
            if (!plane.Raycast(ray, out float distance) ||
                !IsFinite(distance) ||
                distance < 0f)
            {
                return false;
            }

            worldPoint = ray.GetPoint(distance);
            return IsFinite(worldPoint.x) &&
                   IsFinite(worldPoint.y) &&
                   IsFinite(worldPoint.z);
        }

        private void ValidateConfiguration()
        {
            if (string.IsNullOrWhiteSpace(stableSensorId))
            {
                throw new InvalidOperationException(
                    $"Mouse aim sensor '{name}' requires a stable sensor ID.");
            }

            if (sourceCamera == null || planeReference == null)
            {
                throw new InvalidOperationException(
                    $"Mouse aim sensor '{stableSensorId}' requires a Camera " +
                    "and aim-plane reference Transform.");
            }

            if (mouseAimKey == null)
            {
                throw new InvalidOperationException(
                    $"Mouse aim sensor '{stableSensorId}' requires a MouseAim Key asset.");
            }
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
