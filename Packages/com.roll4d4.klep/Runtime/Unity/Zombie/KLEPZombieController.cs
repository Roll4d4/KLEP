using System;
using System.Collections.Generic;
using Roll4d4.Klep.Behaviors;
using Roll4d4.Klep.Core;
using UnityEngine;

namespace Roll4d4.Klep.Unity
{
    /// <summary>
    /// Authors the pure zombie routing and Goal hierarchy, then applies only
    /// intents produced during the completed Tick to the Unity world. The root
    /// Goal explains why the zombie acted; its owned child explains how.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KLEPZombieController : MonoBehaviour,
        IKLEPExecutableProvider,
        IKLEPAgentTickSink
    {
        [Header("Stable IDs")]
        [SerializeField]
        private string stableProviderId = "provider.zombie";

        [SerializeField]
        private string stableTickSinkId = "sink.zombie";

        [SerializeField]
        private string targetRouterExecutableId = "router.zombie.target";

        [SerializeField]
        private string wanderRouterExecutableId = "router.zombie.wander";

        [SerializeField]
        private string eatHumanGoalId = "goal.zombie.eat-human";

        [SerializeField]
        private string wanderGoalId = "goal.zombie.wander";

        [SerializeField]
        private string avoidEdgeGoalId = "goal.zombie.avoid-edge";

        [SerializeField]
        private string moveExecutableId = "action.zombie.move";

        [SerializeField]
        private string attackExecutableId = "action.zombie.attack";

        [SerializeField]
        private string wanderExecutableId = "action.zombie.wander";

        [SerializeField]
        private string avoidEdgeExecutableId = "action.zombie.avoid-edge";

        [Header("Authored Keys")]
        [SerializeField]
        private KLEPKeyAsset groundKey = null;

        [SerializeField]
        private KLEPKeyAsset enemyDetectedKey = null;

        [SerializeField]
        private KLEPKeyAsset moveTargetKey = null;

        [SerializeField]
        private KLEPKeyAsset attackTargetKey = null;

        [SerializeField]
        private KLEPKeyAsset edgeDangerKey = null;

        [SerializeField]
        private KLEPKeyAsset wanderDirectionKey = null;

        [Header("Goal Scores")]
        [SerializeField]
        private float avoidEdgeScore = 100f;

        [SerializeField]
        private float eatHumanScore = 50f;

        [SerializeField]
        private float wanderScore = 10f;

        [Header("Deterministic Wander")]
        [SerializeField]
        private uint wanderSeed = 0x4B4C4550u;

        [SerializeField, Min(1)]
        private int wanderSegmentTicks = 24;

        [Header("Unity Effect Adapter")]
        [SerializeField]
        private Transform body = null;

        [SerializeField]
        private KLEPEnemySensor enemySensor = null;

        [SerializeField]
        private KLEPGroundEdgeSensor groundEdgeSensor = null;

        [SerializeField, Min(0f)]
        private float attackRange = 1.5f;

        [SerializeField, Min(0.0001f)]
        private float moveUnitsPerTick = 0.08f;

        [SerializeField, Min(0.0001f)]
        private float edgeAvoidUnitsPerTick = 0.12f;

        [SerializeField, Min(0.0001f)]
        private float attackDamage = 1f;

        private KLEPZombieMoveExecutable moveExecutable;
        private KLEPZombieAttackExecutable attackExecutable;
        private KLEPDeterministicWanderRouterExecutable wanderRouterExecutable;
        private KLEPZombieWanderExecutable wanderExecutable;
        private KLEPZombieAvoidEdgeExecutable avoidEdgeExecutable;
        private Vector3 retainedWanderWorldDirection;
        private long retainedWanderSegmentIndex = -1;
        private string lastEffectGoalId = string.Empty;

        public string StableProviderId => stableProviderId;
        public string StableTickSinkId => stableTickSinkId;
        public string RouterExecutableId => targetRouterExecutableId;
        public string WanderRouterExecutableId => wanderRouterExecutableId;
        public string EatHumanGoalId => eatHumanGoalId;
        public string WanderGoalId => wanderGoalId;
        public string AvoidEdgeGoalId => avoidEdgeGoalId;
        public string MoveExecutableId => moveExecutableId;
        public string AttackExecutableId => attackExecutableId;
        public string WanderExecutableId => wanderExecutableId;
        public string AvoidEdgeExecutableId => avoidEdgeExecutableId;
        public float AvoidEdgeScore => avoidEdgeScore;
        public float EatHumanScore => eatHumanScore;
        public float WanderScore => wanderScore;
        public string CurrentGoalId { get; private set; } = string.Empty;
        public string CurrentChildExecutableId { get; private set; } = string.Empty;
        public string LastAction { get; private set; } = "Patient";
        public string LastTargetId { get; private set; } = string.Empty;
        public double LastObservedDistance { get; private set; }
        public int LastWanderHeadingIndex { get; private set; } = -1;
        public int LastEdgeSupportedMask { get; private set; } =
            KLEPEdgeObservation.AllSupportedProbeMask;
        public long LastAppliedCycle { get; private set; } = -1;
        public int MoveTickCount { get; private set; }
        public int WanderTickCount { get; private set; }
        public int EdgeAvoidTickCount { get; private set; }
        public int AttackCount { get; private set; }

        /// <summary>
        /// Configures a runtime-created zombie before its runner initializes.
        /// Movement is measured per Neuron Tick, never from Time.deltaTime.
        /// </summary>
        public void Configure(
            string providerId,
            string sinkId,
            string targetRouterId,
            string wanderRouterId,
            string eatGoalId,
            string wanderRootGoalId,
            string avoidGoalId,
            string moveId,
            string attackId,
            string wanderId,
            string avoidId,
            KLEPKeyAsset ground,
            KLEPKeyAsset enemies,
            KLEPKeyAsset moveTarget,
            KLEPKeyAsset attackTarget,
            KLEPKeyAsset edgeDanger,
            KLEPKeyAsset wanderDirection,
            Transform controlledBody,
            KLEPEnemySensor resolver,
            KLEPGroundEdgeSensor edgeSensor,
            float range,
            float unitsPerTick,
            float edgeUnitsPerTick,
            float damage,
            uint deterministicWanderSeed,
            int deterministicWanderSegmentTicks)
        {
            if (isActiveAndEnabled)
            {
                throw new InvalidOperationException(
                    "Configure a zombie controller before activating its GameObject.");
            }

            stableProviderId = providerId;
            stableTickSinkId = sinkId;
            targetRouterExecutableId = targetRouterId;
            wanderRouterExecutableId = wanderRouterId;
            eatHumanGoalId = eatGoalId;
            wanderGoalId = wanderRootGoalId;
            avoidEdgeGoalId = avoidGoalId;
            moveExecutableId = moveId;
            attackExecutableId = attackId;
            wanderExecutableId = wanderId;
            avoidEdgeExecutableId = avoidId;
            groundKey = ground;
            enemyDetectedKey = enemies;
            moveTargetKey = moveTarget;
            attackTargetKey = attackTarget;
            edgeDangerKey = edgeDanger;
            wanderDirectionKey = wanderDirection;
            body = controlledBody;
            enemySensor = resolver;
            groundEdgeSensor = edgeSensor;
            attackRange = range;
            moveUnitsPerTick = unitsPerTick;
            edgeAvoidUnitsPerTick = edgeUnitsPerTick;
            attackDamage = damage;
            wanderSeed = deterministicWanderSeed;
            wanderSegmentTicks = deterministicWanderSegmentTicks;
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
            KLEPKeyDefinition enemies =
                keyDefinitions.GetOrCompile(enemyDetectedKey);
            KLEPKeyDefinition moveTarget =
                keyDefinitions.GetOrCompile(moveTargetKey);
            KLEPKeyDefinition attackTarget =
                keyDefinitions.GetOrCompile(attackTargetKey);
            KLEPKeyDefinition edgeDanger =
                keyDefinitions.GetOrCompile(edgeDangerKey);
            KLEPKeyDefinition wanderDirection =
                keyDefinitions.GetOrCompile(wanderDirectionKey);

            var targetRouterDefinition = new KLEPExecutableDefinition(
                targetRouterExecutableId,
                "Choose nearest human target",
                KLEPExecutableKind.Router,
                executionLocks: new[]
                {
                    MakeLock(
                        targetRouterExecutableId,
                        "Grounded with an observed human",
                        new KLEPAll(
                            Present(ground),
                            Present(enemies)))
                },
                executionMode: KLEPExecutionMode.Tandem,
                declaredOutputs: new[] { moveTarget, attackTarget });

            var wanderRouterDefinition = new KLEPExecutableDefinition(
                wanderRouterExecutableId,
                "Choose deterministic wander direction",
                KLEPExecutableKind.Router,
                executionLocks: new[]
                {
                    MakeLock(
                        wanderRouterExecutableId,
                        "Grounded without edge danger",
                        new KLEPAll(
                            Present(ground),
                            Missing(edgeDanger)))
                },
                executionMode: KLEPExecutionMode.Tandem,
                declaredOutputs: new[] { wanderDirection });

            moveExecutable = new KLEPZombieMoveExecutable(
                MakeActionDefinition(
                    moveExecutableId,
                    "Move toward human",
                    new KLEPAll(Present(ground), Present(moveTarget))),
                moveTarget);
            attackExecutable = new KLEPZombieAttackExecutable(
                MakeActionDefinition(
                    attackExecutableId,
                    "Attack human",
                    new KLEPAll(Present(ground), Present(attackTarget))),
                attackTarget);
            wanderExecutable = new KLEPZombieWanderExecutable(
                MakeActionDefinition(
                    wanderExecutableId,
                    "Walk the deterministic wander heading",
                    new KLEPAll(Present(ground), Present(wanderDirection))),
                wanderDirection);
            avoidEdgeExecutable = new KLEPZombieAvoidEdgeExecutable(
                MakeActionDefinition(
                    avoidEdgeExecutableId,
                    "Step toward supported ground",
                    new KLEPAll(Present(ground), Present(edgeDanger))),
                edgeDanger);

            var eatGoal = new KLEPGoal(
                MakeGoalDefinition(
                    eatHumanGoalId,
                    "Eat Human",
                    eatHumanScore,
                    new KLEPAll(
                        Present(ground),
                        Present(enemies),
                        Missing(edgeDanger))),
                new[]
                {
                    new KLEPGoalLayer(
                        KLEPGoalLayerRequirement.AnyCanFire,
                        new KLEPExecutableBase[]
                        {
                            attackExecutable,
                            moveExecutable
                        })
                });
            var wanderGoal = new KLEPGoal(
                MakeGoalDefinition(
                    wanderGoalId,
                    "Wander",
                    wanderScore,
                    new KLEPAll(
                        Present(ground),
                        Missing(edgeDanger),
                        Present(wanderDirection))),
                new[]
                {
                    new KLEPGoalLayer(
                        KLEPGoalLayerRequirement.AnyCanFire,
                        new KLEPExecutableBase[] { wanderExecutable })
                });
            var avoidGoal = new KLEPGoal(
                MakeGoalDefinition(
                    avoidEdgeGoalId,
                    "Avoid Edge",
                    avoidEdgeScore,
                    new KLEPAll(Present(ground), Present(edgeDanger))),
                new[]
                {
                    new KLEPGoalLayer(
                        KLEPGoalLayerRequirement.AnyCanFire,
                        new KLEPExecutableBase[] { avoidEdgeExecutable })
                });

            wanderRouterExecutable =
                new KLEPDeterministicWanderRouterExecutable(
                    wanderRouterDefinition,
                    wanderDirection,
                    wanderSeed,
                    wanderSegmentTicks);

            return new KLEPExecutableBase[]
            {
                new KLEPEnemyTargetRouterExecutable(
                    targetRouterDefinition,
                    enemies,
                    moveTarget,
                    attackTarget,
                    attackRange),
                wanderRouterExecutable,
                avoidGoal,
                eatGoal,
                wanderGoal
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
                    $"Zombie Tick sink already applied cycle {LastAppliedCycle}; " +
                    $"cycle {decision.CycleIndex} cannot be replayed or reordered.");
            }

            LastAppliedCycle = decision.CycleIndex;
            CurrentGoalId = decision.CurrentSoloExecutableId ?? string.Empty;
            CurrentChildExecutableId = FindActiveGoalChild(
                decision,
                CurrentGoalId);

            if (avoidEdgeExecutable != null &&
                avoidEdgeExecutable.TryGetIntent(
                    decision.CycleIndex,
                    out KLEPEdgeObservation edgeIntent))
            {
                CurrentGoalId = avoidEdgeGoalId;
                CurrentChildExecutableId = avoidEdgeExecutableId;
                ApplyAvoidEdge(edgeIntent);
                return;
            }

            if (attackExecutable != null &&
                attackExecutable.TryGetIntent(
                    decision.CycleIndex,
                    out KLEPEnemyObservation attackIntent))
            {
                CurrentGoalId = eatHumanGoalId;
                CurrentChildExecutableId = attackExecutableId;
                ApplyAttack(attackIntent);
                return;
            }

            if (moveExecutable != null &&
                moveExecutable.TryGetIntent(
                    decision.CycleIndex,
                    out KLEPEnemyObservation moveIntent))
            {
                CurrentGoalId = eatHumanGoalId;
                CurrentChildExecutableId = moveExecutableId;
                ApplyMove(moveIntent);
                return;
            }

            if (wanderExecutable != null &&
                wanderExecutable.TryGetIntent(
                    decision.CycleIndex,
                    out double directionX,
                    out double directionZ,
                    out int headingIndex))
            {
                CurrentGoalId = wanderGoalId;
                CurrentChildExecutableId = wanderExecutableId;
                ApplyWander(directionX, directionZ, headingIndex);
                return;
            }

            if (string.IsNullOrEmpty(CurrentGoalId))
            {
                CurrentGoalId = decision.IsPatient ? "Patient" : "No Goal";
                CurrentChildExecutableId = string.Empty;
            }

            // Retain a completed attack result so the defeated target remains
            // legible after its observation disappears on the following Tick.
            if (MoveTickCount == 0 &&
                WanderTickCount == 0 &&
                EdgeAvoidTickCount == 0 &&
                AttackCount == 0)
            {
                LastAction = decision.IsPatient ? "Patient" : "No Unity effect";
                LastTargetId = string.Empty;
                LastObservedDistance = 0d;
            }
        }

        private void ApplyMove(KLEPEnemyObservation target)
        {
            LastTargetId = target.EntityId;
            LastObservedDistance = target.Distance;
            if (!enemySensor.TryResolve(target.EntityId, out KLEPEntityIdentity entity))
            {
                throw new InvalidOperationException(
                    $"Move target '{target.EntityId}' vanished after it was " +
                    "sampled. The Tick cannot be applied truthfully.");
            }

            Vector3 destination = entity.transform.position;
            destination.y = body.position.y;
            Vector3 direction = destination - body.position;
            ApplyPlanarMovement(direction, moveUnitsPerTick);

            MoveTickCount++;
            LastAction = "Move toward human";
            lastEffectGoalId = eatHumanGoalId;
        }

        private void ApplyAttack(KLEPEnemyObservation target)
        {
            LastTargetId = target.EntityId;
            LastObservedDistance = target.Distance;
            if (!enemySensor.TryResolve(target.EntityId, out KLEPEntityIdentity entity))
            {
                throw new InvalidOperationException(
                    $"Attack target '{target.EntityId}' vanished after it was " +
                    "sampled. The Tick cannot be applied truthfully.");
            }

            bool killed = entity.ApplyDamage(attackDamage);
            AttackCount++;
            LastAction = killed ? "Attack - human defeated" : "Attack human";
            lastEffectGoalId = eatHumanGoalId;
        }

        private void ApplyWander(
            double directionX,
            double directionZ,
            int headingIndex)
        {
            Vector3 localDirection = new Vector3(
                (float)directionX,
                0f,
                (float)directionZ);
            long segmentIndex = wanderRouterExecutable.LastSegmentIndex;
            if (segmentIndex != retainedWanderSegmentIndex ||
                !StringComparer.Ordinal.Equals(
                    lastEffectGoalId,
                    wanderGoalId))
            {
                retainedWanderWorldDirection =
                    body.TransformDirection(localDirection);
                retainedWanderSegmentIndex = segmentIndex;
            }

            Vector3 worldDirection = retainedWanderWorldDirection;
            ApplyPlanarMovement(worldDirection, moveUnitsPerTick);
            LastTargetId = string.Empty;
            LastObservedDistance = 0d;
            LastWanderHeadingIndex = headingIndex;
            WanderTickCount++;
            LastAction = $"Wander heading {headingIndex}";
            lastEffectGoalId = wanderGoalId;
        }

        private void ApplyAvoidEdge(KLEPEdgeObservation observation)
        {
            Vector3 localDirection = new Vector3(
                (float)observation.AvoidanceX,
                0f,
                (float)observation.AvoidanceZ);
            Vector3 worldDirection =
                groundEdgeSensor.ProbeFrame.TransformDirection(localDirection);
            ApplyPlanarMovement(worldDirection, edgeAvoidUnitsPerTick);
            LastTargetId = string.Empty;
            LastObservedDistance = 0d;
            LastEdgeSupportedMask = observation.SupportedProbeMask;
            EdgeAvoidTickCount++;
            LastAction = "Avoid edge";
            lastEffectGoalId = avoidEdgeGoalId;
        }

        private void ApplyPlanarMovement(Vector3 direction, float distance)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.000001f)
            {
                return;
            }

            Vector3 normalized = direction.normalized;
            body.rotation = Quaternion.LookRotation(normalized, Vector3.up);
            body.position += normalized * distance;
        }

        private static string FindActiveGoalChild(
            KLEPDecisionTrace decision,
            string goalId)
        {
            if (string.IsNullOrEmpty(goalId))
            {
                return string.Empty;
            }

            foreach (KLEPExecutableRuntimeSnapshot root in decision.ExecutableStates)
            {
                if (!StringComparer.Ordinal.Equals(
                        root.ExecutableStableId,
                        goalId) ||
                    root.Goal == null)
                {
                    continue;
                }

                foreach (KLEPGoalLayerRuntimeSnapshot layer in root.Goal.Layers)
                {
                    foreach (KLEPGoalChildRuntimeSnapshot child in layer.Children)
                    {
                        if (child.Runtime.State == KLEPExecutableState.Running ||
                            child.Runtime.State == KLEPExecutableState.Succeeded)
                        {
                            return child.ExecutableStableId;
                        }
                    }
                }
            }

            return string.Empty;
        }

        private static KLEPExecutableDefinition MakeActionDefinition(
            string stableId,
            string displayName,
            KLEPLockExpression expression)
        {
            return new KLEPExecutableDefinition(
                stableId,
                displayName,
                KLEPExecutableKind.Action,
                executionLocks: new[]
                {
                    MakeLock(stableId, displayName + " is eligible", expression)
                },
                executionMode: KLEPExecutionMode.Solo);
        }

        private static KLEPExecutableDefinition MakeGoalDefinition(
            string stableId,
            string displayName,
            float score,
            KLEPLockExpression expression)
        {
            return new KLEPExecutableDefinition(
                stableId,
                displayName,
                KLEPExecutableKind.Goal,
                executionLocks: new[]
                {
                    MakeLock(stableId, displayName + " is eligible", expression)
                },
                baseAttractiveness: score,
                executionMode: KLEPExecutionMode.Solo);
        }

        private static KLEPLock MakeLock(
            string executableId,
            string displayName,
            KLEPLockExpression expression)
        {
            return new KLEPLock(
                executableId + ".ready",
                displayName,
                expression);
        }

        private static KLEPKeyPresent Present(KLEPKeyDefinition definition)
        {
            return new KLEPKeyPresent(definition.Id.Value);
        }

        private static KLEPNot Missing(KLEPKeyDefinition definition)
        {
            return new KLEPNot(Present(definition));
        }

        private void ValidateConfiguration()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            RequireUniqueId(ids, stableProviderId, nameof(stableProviderId));
            RequireUniqueId(ids, stableTickSinkId, nameof(stableTickSinkId));
            RequireUniqueId(ids, targetRouterExecutableId, nameof(targetRouterExecutableId));
            RequireUniqueId(ids, wanderRouterExecutableId, nameof(wanderRouterExecutableId));
            RequireUniqueId(ids, eatHumanGoalId, nameof(eatHumanGoalId));
            RequireUniqueId(ids, wanderGoalId, nameof(wanderGoalId));
            RequireUniqueId(ids, avoidEdgeGoalId, nameof(avoidEdgeGoalId));
            RequireUniqueId(ids, moveExecutableId, nameof(moveExecutableId));
            RequireUniqueId(ids, attackExecutableId, nameof(attackExecutableId));
            RequireUniqueId(ids, wanderExecutableId, nameof(wanderExecutableId));
            RequireUniqueId(ids, avoidEdgeExecutableId, nameof(avoidEdgeExecutableId));

            if (groundKey == null ||
                enemyDetectedKey == null ||
                moveTargetKey == null ||
                attackTargetKey == null ||
                edgeDangerKey == null ||
                wanderDirectionKey == null)
            {
                throw new InvalidOperationException(
                    $"Zombie controller '{name}' requires all six authored Key assets.");
            }

            if (body == null || enemySensor == null || groundEdgeSensor == null)
            {
                throw new InvalidOperationException(
                    $"Zombie controller '{name}' requires its body, Enemy " +
                    "sensor, and Ground Edge sensor.");
            }

            RequireFiniteNonNegative(attackRange, nameof(attackRange));
            RequireFinitePositive(moveUnitsPerTick, nameof(moveUnitsPerTick));
            RequireFinitePositive(edgeAvoidUnitsPerTick, nameof(edgeAvoidUnitsPerTick));
            RequireFinitePositive(attackDamage, nameof(attackDamage));
            RequireFiniteScore(avoidEdgeScore, nameof(avoidEdgeScore));
            RequireFiniteScore(eatHumanScore, nameof(eatHumanScore));
            RequireFiniteScore(wanderScore, nameof(wanderScore));
            if (!(avoidEdgeScore > eatHumanScore &&
                  eatHumanScore > wanderScore))
            {
                throw new InvalidOperationException(
                    "Zombie Goal scores must satisfy Avoid Edge > Eat Human > Wander.");
            }

            if (wanderSegmentTicks <= 0)
            {
                throw new InvalidOperationException(
                    "Zombie wander segment Ticks must be positive.");
            }
        }

        private static void RequireUniqueId(
            HashSet<string> ids,
            string value,
            string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(
                    $"Zombie controller field '{parameterName}' requires a stable ID.");
            }

            if (!ids.Add(value))
            {
                throw new InvalidOperationException(
                    $"Zombie controller stable ID '{value}' is duplicated.");
            }
        }

        private static void RequireFinitePositive(float value, string name)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
            {
                throw new InvalidOperationException(
                    $"Zombie controller value '{name}' must be finite and positive.");
            }
        }

        private static void RequireFiniteNonNegative(float value, string name)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
            {
                throw new InvalidOperationException(
                    $"Zombie controller value '{name}' must be finite and non-negative.");
            }
        }

        private static void RequireFiniteScore(float value, string name)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                throw new InvalidOperationException(
                    $"Zombie Goal score '{name}' must be finite.");
            }
        }
    }
}
