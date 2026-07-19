using System;
using System.Collections.Generic;
using Roll4d4.Klep.Behaviors;
using Roll4d4.Klep.Core;
using UnityEngine;

namespace Roll4d4.Klep.Unity
{
    /// <summary>
    /// Authors one grounded player-locomotion Solo and applies its completed
    /// Tick intent to a Unity Transform. Rotation is applied before normalized
    /// actor-local movement. This component owns no Update or FixedUpdate path.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KLEPPlayerTargetController : MonoBehaviour,
        IKLEPExecutableProvider,
        IKLEPAgentTickSink
    {
        [Header("Stable IDs")]
        [SerializeField]
        private string stableProviderId = "provider.player-target";

        [SerializeField]
        private string stableTickSinkId = "sink.player-target";

        [SerializeField]
        private string locomotionExecutableId = "action.player-target.locomotion";

        [Header("Authored Keys")]
        [SerializeField]
        private KLEPKeyAsset groundKey = null;

        [SerializeField]
        private KLEPKeyAsset wKey = null;

        [SerializeField]
        private KLEPKeyAsset aKey = null;

        [SerializeField]
        private KLEPKeyAsset sKey = null;

        [SerializeField]
        private KLEPKeyAsset dKey = null;

        [SerializeField]
        private KLEPKeyAsset mouseAimKey = null;

        [Header("Unity Effect Adapter")]
        [SerializeField]
        private Transform body = null;

        [SerializeField, Min(0.0001f)]
        [Tooltip("Distance translated per Neuron Tick, independent of frame delta time.")]
        private float moveUnitsPerTick = 0.08f;

        [SerializeField]
        private float baseAttractiveness = 30f;

        public string StableProviderId => stableProviderId;
        public string StableTickSinkId => stableTickSinkId;
        public string LocomotionExecutableId => locomotionExecutableId;
        public long LastAppliedCycle { get; private set; } = -1;
        public string LastAction { get; private set; } = "Patient";
        public KLEPKeyboardMovementInput LastMovementInput { get; private set; } =
            new KLEPKeyboardMovementInput(false, false, false, false);
        public Vector3 LastAimWorldPoint { get; private set; }
        public int MovementTickCount { get; private set; }
        public int RotationTickCount { get; private set; }

        /// <summary>
        /// Configures a runtime-created controller before activating its
        /// GameObject and before its runner initializes.
        /// </summary>
        public void Configure(
            string providerId,
            string sinkId,
            string executableId,
            KLEPKeyAsset grounded,
            KLEPKeyAsset forward,
            KLEPKeyAsset left,
            KLEPKeyAsset backward,
            KLEPKeyAsset right,
            KLEPKeyAsset aim,
            Transform controlledBody,
            float unitsPerTick,
            float attractiveness = 30f)
        {
            if (isActiveAndEnabled)
            {
                throw new InvalidOperationException(
                    "Configure a player target controller before activating its GameObject.");
            }

            stableProviderId = providerId;
            stableTickSinkId = sinkId;
            locomotionExecutableId = executableId;
            groundKey = grounded;
            wKey = forward;
            aKey = left;
            sKey = backward;
            dKey = right;
            mouseAimKey = aim;
            body = controlledBody;
            moveUnitsPerTick = unitsPerTick;
            baseAttractiveness = attractiveness;
            ValidateConfiguration();
        }

        public IReadOnlyList<KLEPExecutableBase> BuildExecutables(
            KLEPKeyDefinitionCache keyDefinitions)
        {
            if (keyDefinitions == null)
            {
                throw new ArgumentNullException(nameof(keyDefinitions));
            }

            ValidateConfiguration();
            KLEPKeyDefinition ground = keyDefinitions.GetOrCompile(groundKey);
            KLEPKeyDefinition w = keyDefinitions.GetOrCompile(wKey);
            KLEPKeyDefinition a = keyDefinitions.GetOrCompile(aKey);
            KLEPKeyDefinition s = keyDefinitions.GetOrCompile(sKey);
            KLEPKeyDefinition d = keyDefinitions.GetOrCompile(dKey);
            KLEPKeyDefinition aim = keyDefinitions.GetOrCompile(mouseAimKey);
            ValidateRuntimeKeys(ground, w, a, s, d, aim);

            var definition = new KLEPExecutableDefinition(
                locomotionExecutableId,
                "Grounded WASD movement and mouse aim",
                KLEPExecutableKind.Action,
                executionLocks: new[]
                {
                    new KLEPLock(
                        $"{locomotionExecutableId}.ready",
                        "Grounded with a mouse world aim",
                        new KLEPAll(
                            new KLEPKeyPresent(ground.Id.Value),
                            new KLEPKeyPresent(aim.Id.Value)))
                },
                baseAttractiveness: baseAttractiveness,
                executionMode: KLEPExecutionMode.Solo);

            return new KLEPExecutableBase[]
            {
                new KLEPPlayerLocomotionExecutable(
                    definition, w, a, s, d, aim)
            };
        }

        public void ApplyTick(KLEPAgentTickTrace trace)
        {
            if (trace == null)
            {
                throw new ArgumentNullException(nameof(trace));
            }

            KLEPDecisionTrace decision = trace.Decision;
            if (decision.CycleIndex <= LastAppliedCycle)
            {
                throw new InvalidOperationException(
                    $"Player target Tick sink already applied cycle " +
                    $"{LastAppliedCycle}; cycle {decision.CycleIndex} cannot " +
                    "be replayed or reordered.");
            }

            LastAppliedCycle = decision.CycleIndex;
            if (!StringComparer.Ordinal.Equals(
                    decision.CurrentSoloExecutableId,
                    locomotionExecutableId) ||
                !HasRunningSoloStep(decision))
            {
                LastAction = decision.IsPatient ? "Patient" : "No Unity effect";
                LastMovementInput =
                    new KLEPKeyboardMovementInput(false, false, false, false);
                return;
            }

            KLEPKeySnapshot snapshot = decision.KeySnapshot;
            KLEPKeyboardMovementInput movement = ReadMovement(snapshot);
            KLEPMouseAimObservation aim = ReadAim(snapshot);
            ApplyRotation(aim);
            ApplyMovement(movement);
            LastMovementInput = movement;
            LastAimWorldPoint = new Vector3(
                (float)aim.WorldX,
                (float)aim.WorldY,
                (float)aim.WorldZ);
            LastAction = movement.HasMovement ? "Aim + Move" : "Aim";
        }

        private void ApplyRotation(KLEPMouseAimObservation aim)
        {
            Vector3 target = new Vector3(
                (float)aim.WorldX,
                body.position.y,
                (float)aim.WorldZ);
            Vector3 direction = target - body.position;
            if (direction.sqrMagnitude <= 0.000001f)
            {
                return;
            }

            body.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            RotationTickCount++;
        }

        private void ApplyMovement(KLEPKeyboardMovementInput movement)
        {
            if (!movement.HasMovement)
            {
                return;
            }

            Vector3 worldDirection =
                body.right * (float)movement.LocalX +
                body.forward * (float)movement.LocalZ;
            worldDirection.y = 0f;
            if (worldDirection.sqrMagnitude <= 0.000001f)
            {
                return;
            }

            body.position += worldDirection.normalized * moveUnitsPerTick;
            MovementTickCount++;
        }

        private bool HasRunningSoloStep(KLEPDecisionTrace decision)
        {
            foreach (KLEPExecutableStepTrace step in decision.Executions)
            {
                if (step.Kind == KLEPExecutableStepKind.Solo &&
                    step.State == KLEPExecutableState.Running &&
                    StringComparer.Ordinal.Equals(
                        step.ExecutableStableId,
                        locomotionExecutableId))
                {
                    return true;
                }
            }

            return false;
        }

        private KLEPKeyboardMovementInput ReadMovement(KLEPKeySnapshot snapshot)
        {
            return new KLEPKeyboardMovementInput(
                snapshot.Contains(new KLEPKeyId(wKey.StableId)),
                snapshot.Contains(new KLEPKeyId(aKey.StableId)),
                snapshot.Contains(new KLEPKeyId(sKey.StableId)),
                snapshot.Contains(new KLEPKeyId(dKey.StableId)));
        }

        private KLEPMouseAimObservation ReadAim(KLEPKeySnapshot snapshot)
        {
            IReadOnlyList<KLEPKeyFact> facts =
                snapshot.FindAll(new KLEPKeyId(mouseAimKey.StableId));
            if (facts.Count != 1)
            {
                throw new InvalidOperationException(
                    $"Player locomotion requires exactly one MouseAim fact " +
                    $"while running, but found {facts.Count}.");
            }

            return KLEPMouseAimObservation.Read(facts[0].Payload);
        }

        private void ValidateConfiguration()
        {
            RequireStableId(stableProviderId, nameof(stableProviderId));
            RequireStableId(stableTickSinkId, nameof(stableTickSinkId));
            RequireStableId(
                locomotionExecutableId, nameof(locomotionExecutableId));
            if (groundKey == null ||
                wKey == null ||
                aKey == null ||
                sKey == null ||
                dKey == null ||
                mouseAimKey == null)
            {
                throw new InvalidOperationException(
                    $"Player target controller '{name}' requires Ground, W, A, " +
                    "S, D, and MouseAim Key assets.");
            }

            if (body == null)
            {
                throw new InvalidOperationException(
                    $"Player target controller '{name}' requires a controlled body.");
            }

            if (float.IsNaN(moveUnitsPerTick) ||
                float.IsInfinity(moveUnitsPerTick) ||
                moveUnitsPerTick <= 0f)
            {
                throw new InvalidOperationException(
                    "Player movement per Tick must be finite and positive.");
            }

            if (float.IsNaN(baseAttractiveness) ||
                float.IsInfinity(baseAttractiveness))
            {
                throw new InvalidOperationException(
                    "Player locomotion attractiveness must be finite.");
            }
        }

        private void ValidateRuntimeKeys(
            KLEPKeyDefinition ground,
            KLEPKeyDefinition w,
            KLEPKeyDefinition a,
            KLEPKeyDefinition s,
            KLEPKeyDefinition d,
            KLEPKeyDefinition aim)
        {
            var definitions = new[] { ground, w, a, s, d, aim };
            for (int index = 0; index < definitions.Length; index++)
            {
                KLEPKeyDefinition definition = definitions[index];
                if (definition.Scope != KLEPKeyScope.Local ||
                    definition.DefaultLifetime != KLEPKeyLifetime.OneCycle)
                {
                    throw new InvalidOperationException(
                        $"Player target controller '{stableProviderId}' requires " +
                        $"Key '{definition.Id}' to be Local and OneCycle.");
                }

                for (int other = index + 1; other < definitions.Length; other++)
                {
                    if (definition.Id == definitions[other].Id)
                    {
                        throw new InvalidOperationException(
                            $"Player target controller '{stableProviderId}' " +
                            $"assigns Key '{definition.Id}' to multiple roles.");
                    }
                }
            }
        }

        private static void RequireStableId(
            string value,
            string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(
                    $"Player target controller field '{parameterName}' " +
                    "requires a stable ID.");
            }
        }
    }
}
