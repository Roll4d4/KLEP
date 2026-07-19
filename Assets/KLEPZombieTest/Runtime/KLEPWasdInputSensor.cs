using System;
using Roll4d4.Klep.Behaviors;
using Roll4d4.Klep.Core;
using Roll4d4.Klep.Unity;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Roll4d4.Klep.ZombieTest
{
    /// <summary>
    /// Samples Unity's current keyboard once at the Neuron observation boundary.
    /// The pure Tandem executable publishes one Local OneCycle Key for every
    /// held W/A/S/D direction. This component owns no Update callback.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KLEPWasdInputSensor : MonoBehaviour,
        IKLEPObservationSource
    {
        [SerializeField]
        private string stableSensorId = "sensor.player.keyboard";

        [SerializeField]
        private KLEPKeyAsset wKey = null;

        [SerializeField]
        private KLEPKeyAsset aKey = null;

        [SerializeField]
        private KLEPKeyAsset sKey = null;

        [SerializeField]
        private KLEPKeyAsset dKey = null;

        public string StableSensorId => stableSensorId;
        public KLEPKeyboardMovementInput LastObservation { get; private set; } =
            KLEPKeyboardMovementInput.None;

        public void Configure(
            string sensorId,
            KLEPKeyAsset forward,
            KLEPKeyAsset left,
            KLEPKeyAsset backward,
            KLEPKeyAsset right)
        {
            if (isActiveAndEnabled)
            {
                throw new InvalidOperationException(
                    "Configure the WASD sensor before activating its GameObject.");
            }

            stableSensorId = sensorId;
            wKey = forward;
            aKey = left;
            sKey = backward;
            dKey = right;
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
            KLEPKeyDefinition w = keyDefinitions.GetOrCompile(wKey);
            KLEPKeyDefinition a = keyDefinitions.GetOrCompile(aKey);
            KLEPKeyDefinition s = keyDefinitions.GetOrCompile(sKey);
            KLEPKeyDefinition d = keyDefinitions.GetOrCompile(dKey);
            ValidateRuntimeKeys(w, a, s, d);

            var definition = new KLEPExecutableDefinition(
                stableSensorId,
                "Observe held W/A/S/D input",
                KLEPExecutableKind.Sensor,
                executionMode: KLEPExecutionMode.Tandem,
                declaredOutputs: new[] { w, a, s, d });
            return new KLEPKeyboardMovementSensorExecutable(
                definition,
                w,
                a,
                s,
                d);
        }

        public void SampleObservation(
            KLEPExecutableBase executable,
            bool isSourceActive)
        {
            if (!(executable is KLEPKeyboardMovementSensorExecutable sensor) ||
                !StringComparer.Ordinal.Equals(sensor.StableId, stableSensorId))
            {
                throw new InvalidOperationException(
                    $"WASD sensor '{stableSensorId}' requires the keyboard " +
                    "executable created by its KLEPNeuronRunner.");
            }

            Keyboard keyboard = isSourceActive ? Keyboard.current : null;
            LastObservation = keyboard == null
                ? KLEPKeyboardMovementInput.None
                : new KLEPKeyboardMovementInput(
                    keyboard.wKey.isPressed,
                    keyboard.aKey.isPressed,
                    keyboard.sKey.isPressed,
                    keyboard.dKey.isPressed);
            sensor.SetObservation(LastObservation);
        }

        private void ValidateConfiguration()
        {
            if (string.IsNullOrWhiteSpace(stableSensorId))
            {
                throw new InvalidOperationException(
                    $"WASD sensor '{name}' requires a stable sensor ID.");
            }

            if (wKey == null || aKey == null || sKey == null || dKey == null)
            {
                throw new InvalidOperationException(
                    $"WASD sensor '{stableSensorId}' requires W, A, S, and D Key assets.");
            }
        }

        private void ValidateRuntimeKeys(
            KLEPKeyDefinition w,
            KLEPKeyDefinition a,
            KLEPKeyDefinition s,
            KLEPKeyDefinition d)
        {
            var definitions = new[] { w, a, s, d };
            for (int index = 0; index < definitions.Length; index++)
            {
                KLEPKeyDefinition definition = definitions[index];
                if (definition.Scope != KLEPKeyScope.Local ||
                    definition.DefaultLifetime != KLEPKeyLifetime.OneCycle)
                {
                    throw new InvalidOperationException(
                        $"WASD sensor '{stableSensorId}' requires Key " +
                        $"'{definition.Id}' to be Local and OneCycle.");
                }

                for (int other = index + 1; other < definitions.Length; other++)
                {
                    if (definition.Id == definitions[other].Id)
                    {
                        throw new InvalidOperationException(
                            $"WASD sensor '{stableSensorId}' assigns Key " +
                            $"'{definition.Id}' to more than one direction.");
                    }
                }
            }
        }
    }
}
