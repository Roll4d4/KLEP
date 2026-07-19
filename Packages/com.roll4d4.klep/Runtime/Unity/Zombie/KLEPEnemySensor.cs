using System;
using System.Collections.Generic;
using Roll4d4.Klep.Behaviors;
using Roll4d4.Klep.Core;
using UnityEngine;

namespace Roll4d4.Klep.Unity
{
    /// <summary>
    /// Samples hostile scene entities and supplies an ordered immutable batch
    /// to the pure Enemy observation Sensor. Its entity map is scene-local and
    /// valid only for the latest sample; it is not a global registry.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KLEPEnemySensor : MonoBehaviour, IKLEPObservationSource
    {
        [SerializeField]
        private string stableSensorId = string.Empty;

        [SerializeField]
        private KLEPEntityIdentity selfEntity = null;

        [SerializeField]
        private Transform center = null;

        [SerializeField, Min(0.0001f)]
        private float radius = 10f;

        [SerializeField]
        private LayerMask entityLayers = 0;

        [SerializeField]
        private QueryTriggerInteraction triggerInteraction =
            QueryTriggerInteraction.Ignore;

        [SerializeField, Min(2)]
        private int colliderCapacity = 32;

        [SerializeField]
        private KLEPKeyAsset enemyDetectedKey = null;

        private readonly Dictionary<string, KLEPEntityIdentity> entitiesById =
            new Dictionary<string, KLEPEntityIdentity>(StringComparer.Ordinal);
        private readonly List<KLEPEntityIdentity> detectedEntities =
            new List<KLEPEntityIdentity>();
        private Collider[] overlapBuffer = Array.Empty<Collider>();

        public string StableSensorId => stableSensorId;
        public Transform Center => center != null ? center : transform;
        public float Radius => radius;
        public int LastDetectionCount => entitiesById.Count;

        /// <summary>
        /// Configures a runtime-created test sensor before its runner initializes.
        /// </summary>
        public void Configure(
            string sensorId,
            KLEPEntityIdentity owner,
            Transform sensorCenter,
            float detectionRadius,
            LayerMask layers,
            QueryTriggerInteraction triggers,
            int maximumColliders,
            KLEPKeyAsset outputKey)
        {
            if (string.IsNullOrWhiteSpace(sensorId))
            {
                throw new ArgumentException(
                    "A non-empty stable Enemy sensor ID is required.",
                    nameof(sensorId));
            }

            stableSensorId = sensorId;
            selfEntity = owner ?? throw new ArgumentNullException(nameof(owner));
            center = sensorCenter;
            radius = detectionRadius;
            entityLayers = layers;
            triggerInteraction = triggers;
            colliderCapacity = maximumColliders;
            enemyDetectedKey = outputKey ??
                throw new ArgumentNullException(nameof(outputKey));
            ValidateConfiguration();
            EnsureBuffer();
        }

        public KLEPExecutableBase BuildExecutable(
            KLEPKeyDefinitionCache keyDefinitions)
        {
            if (keyDefinitions == null)
            {
                throw new ArgumentNullException(nameof(keyDefinitions));
            }

            ValidateConfiguration();
            EnsureBuffer();
            KLEPKeyDefinition output =
                keyDefinitions.GetOrCompile(enemyDetectedKey);
            var definition = new KLEPExecutableDefinition(
                stableSensorId,
                string.IsNullOrWhiteSpace(name) ? stableSensorId : name,
                KLEPExecutableKind.Sensor,
                executionMode: KLEPExecutionMode.Tandem,
                declaredOutputs: new[] { output });
            return new KLEPEnemyObservationSensorExecutable(
                definition,
                output);
        }

        public void SampleObservation(
            KLEPExecutableBase executable,
            bool isSourceActive)
        {
            if (!(executable is KLEPEnemyObservationSensorExecutable sensor) ||
                !StringComparer.Ordinal.Equals(sensor.StableId, stableSensorId))
            {
                throw new InvalidOperationException(
                    $"Enemy sensor '{stableSensorId}' requires the enemy " +
                    "observation executable created by its runner.");
            }

            entitiesById.Clear();
            detectedEntities.Clear();
            if (!isSourceActive || !selfEntity.IsAlive)
            {
                sensor.SetObservations(Array.Empty<KLEPEnemyObservation>());
                return;
            }

            ValidateConfiguration();
            EnsureBuffer();
            PhysicsScene physicsScene =
                Center.gameObject.scene.GetPhysicsScene();
            int hitCount = physicsScene.OverlapSphere(
                Center.position,
                radius,
                overlapBuffer,
                entityLayers,
                triggerInteraction);
            if (hitCount >= overlapBuffer.Length)
            {
                throw new InvalidOperationException(
                    $"Enemy sensor '{stableSensorId}' filled its {overlapBuffer.Length} " +
                    "collider buffer. Increase Collider Capacity so target selection " +
                    "never depends on a truncated Physics result.");
            }

            for (int index = 0; index < hitCount; index++)
            {
                Collider hit = overlapBuffer[index];
                if (hit == null)
                {
                    continue;
                }

                KLEPEntityIdentity entity =
                    hit.GetComponentInParent<KLEPEntityIdentity>();
                if (entity == null ||
                    ReferenceEquals(entity, selfEntity) ||
                    !entity.IsAlive ||
                    StringComparer.Ordinal.Equals(
                        entity.TeamId,
                        selfEntity.TeamId))
                {
                    continue;
                }

                string entityId = entity.StableEntityId;
                if (entitiesById.TryGetValue(
                        entityId,
                        out KLEPEntityIdentity existing))
                {
                    if (!ReferenceEquals(existing, entity))
                    {
                        throw new InvalidOperationException(
                            $"Enemy sensor '{stableSensorId}' found different " +
                            $"entities claiming stable ID '{entityId}'.");
                    }

                    continue;
                }

                entitiesById.Add(entityId, entity);
                detectedEntities.Add(entity);
            }

            detectedEntities.Sort((left, right) =>
                StringComparer.Ordinal.Compare(
                    left.StableEntityId,
                    right.StableEntityId));
            var observations =
                new List<KLEPEnemyObservation>(detectedEntities.Count);
            Vector3 origin = Center.position;
            foreach (KLEPEntityIdentity entity in detectedEntities)
            {
                Vector3 position = entity.transform.position;
                observations.Add(new KLEPEnemyObservation(
                    entity.StableEntityId,
                    entity.TeamId,
                    Vector3.Distance(origin, position),
                    position.x,
                    position.y,
                    position.z));
            }

            sensor.SetObservations(observations);
        }

        public bool TryResolve(
            string stableEntityId,
            out KLEPEntityIdentity entity)
        {
            if (string.IsNullOrWhiteSpace(stableEntityId) ||
                !entitiesById.TryGetValue(stableEntityId, out entity) ||
                entity == null ||
                !entity.IsAlive)
            {
                entity = null;
                return false;
            }

            return true;
        }

        private void ValidateConfiguration()
        {
            if (string.IsNullOrWhiteSpace(stableSensorId))
            {
                throw new InvalidOperationException(
                    $"Enemy sensor '{name}' requires a stable sensor ID.");
            }

            if (selfEntity == null)
            {
                throw new InvalidOperationException(
                    $"Enemy sensor '{stableSensorId}' requires its owning entity.");
            }

            if (float.IsNaN(radius) || float.IsInfinity(radius) || radius <= 0f)
            {
                throw new InvalidOperationException(
                    $"Enemy sensor '{stableSensorId}' requires a finite positive radius.");
            }

            if (entityLayers.value == 0)
            {
                throw new InvalidOperationException(
                    $"Enemy sensor '{stableSensorId}' requires at least one entity layer.");
            }

            if (colliderCapacity < 2)
            {
                throw new InvalidOperationException(
                    $"Enemy sensor '{stableSensorId}' requires Collider Capacity of at least 2.");
            }

            if (enemyDetectedKey == null)
            {
                throw new InvalidOperationException(
                    $"Enemy sensor '{stableSensorId}' requires an EnemyDetected Key asset.");
            }
        }

        private void EnsureBuffer()
        {
            if (overlapBuffer.Length != colliderCapacity)
            {
                overlapBuffer = new Collider[colliderCapacity];
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (float.IsNaN(radius) || float.IsInfinity(radius) || radius <= 0f)
            {
                return;
            }

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(Center.position, radius);
            Gizmos.color = Color.red;
            foreach (KLEPEntityIdentity entity in detectedEntities)
            {
                if (entity != null)
                {
                    Gizmos.DrawLine(Center.position, entity.transform.position);
                }
            }
        }
    }
}
