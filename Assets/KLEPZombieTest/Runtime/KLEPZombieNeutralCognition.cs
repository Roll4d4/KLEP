using System;
using Roll4d4.Klep.Cognition;
using Roll4d4.Klep.Core;
using Roll4d4.Klep.Emotion;
using Roll4d4.Klep.Ethics;
using Roll4d4.Klep.Memory;

namespace Roll4d4.Klep.ZombieTest
{
    /// <summary>
    /// Marker context for the demo's not-yet-authored Ethics policy. The
    /// neutral composition never evaluates one; it exists so a later project
    /// policy can replace the empty evaluator without changing the Unity seam.
    /// </summary>
    internal sealed class KLEPZombieCognitionContext
    {
    }

    /// <summary>
    /// Project-owned neutral higher-cognition graph. It deliberately supplies
    /// no ethical rule, emotional preference, recall cue, or Observer value.
    /// Its Observer therefore always abstains and cannot change Core selection.
    /// </summary>
    internal static class KLEPZombieNeutralCognition
    {
        internal static KLEPCognitionComposition<KLEPZombieCognitionContext>
            Create(
                string memoryOwnerId,
                string observerStableId,
                string axisXName,
                string axisYName)
        {
            RequireId(memoryOwnerId, nameof(memoryOwnerId));
            RequireId(observerStableId, nameof(observerStableId));
            RequireId(axisXName, nameof(axisXName));
            RequireId(axisYName, nameof(axisYName));

            var emotionConfiguration = new KLEPEmotionConfiguration(
                axisXName,
                axisYName,
                frictionPerTick: 0.05f,
                maximumSpeed: 1f);
            var ethics = new KLEPEthics<KLEPZombieCognitionContext>(
                new KLEPWeightedEthicsEvaluator<KLEPZombieCognitionContext>(
                    observerStableId + ".ethics",
                    "neutral-scaffold-1",
                    axisXName,
                    axisYName,
                    KLEPEmotionVector.Zero));
            var emotion = new KLEPEmotion(
                emotionConfiguration,
                KLEPEmotionVector.Zero,
                KLEPEmotionVector.Zero);
            var memory = new KLEPMemory(
                memoryOwnerId,
                new KLEPMemoryConfiguration(
                    axisXName: axisXName,
                    axisYName: axisYName));
            return new KLEPCognitionComposition<KLEPZombieCognitionContext>(
                observerStableId,
                "neutral-scaffold-1",
                ethics,
                emotion,
                memory,
                new AbstainingMemoryPolicy(observerStableId),
                new AbstainingEmotionPolicy(observerStableId));
        }

        private static void RequireId(string value, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "The neutral Zombie cognition scaffold requires a non-empty identity.",
                    parameterName);
            }
        }

        private sealed class AbstainingMemoryPolicy :
            IKLEPMemoryObserverEvidencePolicy
        {
            internal AbstainingMemoryPolicy(string observerStableId)
            {
                StableId = observerStableId + ".memory-abstain";
            }

            public string StableId { get; }
            public string Version => "neutral-scaffold-1";

            public KLEPMemoryCue CreateCue(
                Roll4d4.Klep.Observer.KLEPObserverEvidenceContext context,
                KLEPExecutableDefinition eligibleTarget)
            {
                return null;
            }

            public KLEPCognitionEvidenceContribution Evaluate(
                Roll4d4.Klep.Observer.KLEPObserverEvidenceContext context,
                KLEPExecutableDefinition eligibleTarget,
                KLEPMemoryRecallResult recall)
            {
                return null;
            }
        }

        private sealed class AbstainingEmotionPolicy :
            IKLEPEmotionObserverEvidencePolicy
        {
            internal AbstainingEmotionPolicy(string observerStableId)
            {
                StableId = observerStableId + ".emotion-abstain";
            }

            public string StableId { get; }
            public string Version => "neutral-scaffold-1";

            public KLEPCognitionEvidenceContribution Evaluate(
                Roll4d4.Klep.Observer.KLEPObserverEvidenceContext context,
                KLEPExecutableDefinition eligibleTarget,
                KLEPEmotionObserverEvidenceState emotionState)
            {
                return null;
            }
        }
    }
}
