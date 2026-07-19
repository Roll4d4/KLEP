using System;
using Roll4d4.Klep.Cognition;
using Roll4d4.Klep.Core;
using Roll4d4.Klep.Emotion;
using Roll4d4.Klep.Memory;
using Roll4d4.Klep.Observer;
using Roll4d4.Klep.Unity;
using Roll4d4.Klep.Unity.Diagnostics;
using UnityEngine;

namespace Roll4d4.Klep.ZombieTest
{
    /// <summary>
    /// Project-owned, pre-Awake-safe Agent composition source for the demo.
    /// It proves the complete Unity construction path while remaining neutral
    /// until the Humans-versus-Zombies project supplies explicit policy.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KLEPZombieCognitionSource :
        MonoBehaviour,
        IKLEPAgentCompositionSource
    {
        [SerializeField]
        private string stableCompositionId = string.Empty;

        [SerializeField]
        private string memoryOwnerId = string.Empty;

        [SerializeField]
        private string observerStableId = string.Empty;

        [SerializeField]
        private string axisXName = "Valence";

        [SerializeField]
        private string axisYName = "Activation";

        [SerializeField]
        private KLEPObservatoryProbe observatoryProbe;

        private KLEPCognitionComposition<KLEPZombieCognitionContext> cognition;
        private KLEPAgentComposition agentComposition;

        public string StableAgentCompositionId => stableCompositionId;
        public int BuildInvocationCount { get; private set; }
        public bool IsBehaviorNeutral => true;
        public KLEPObservatoryProbe ObservatoryProbe => observatoryProbe;
        public KLEPEmotion Emotion => cognition?.Emotion;
        public KLEPMemory Memory => cognition?.Memory;
        public KLEPObserver Observer => cognition?.Observer;
        internal KLEPCognitionComposition<KLEPZombieCognitionContext>
            Cognition => cognition;

        /// <summary>
        /// Configures every value read by BuildAgentComposition before the
        /// GameObject is activated. No source Awake callback is required.
        /// </summary>
        public void Configure(
            string compositionId,
            string ownerId,
            string observerId,
            string emotionAxisX,
            string emotionAxisY,
            KLEPObservatoryProbe probe)
        {
            if (agentComposition != null)
            {
                throw new InvalidOperationException(
                    "A built Zombie cognition source cannot be reconfigured.");
            }

            stableCompositionId = RequireId(
                compositionId,
                nameof(compositionId));
            memoryOwnerId = RequireId(ownerId, nameof(ownerId));
            observerStableId = RequireId(observerId, nameof(observerId));
            axisXName = RequireId(emotionAxisX, nameof(emotionAxisX));
            axisYName = RequireId(emotionAxisY, nameof(emotionAxisY));
            if (StringComparer.Ordinal.Equals(axisXName, axisYName))
            {
                throw new ArgumentException(
                    "The Zombie cognition scaffold requires distinct Emotion axes.",
                    nameof(emotionAxisY));
            }

            observatoryProbe = probe ?? throw new ArgumentNullException(
                nameof(probe));
        }

        public KLEPAgentComposition BuildAgentComposition()
        {
            BuildInvocationCount++;
            if (agentComposition != null)
            {
                return agentComposition;
            }

            RequireId(stableCompositionId, nameof(stableCompositionId));
            RequireId(memoryOwnerId, nameof(memoryOwnerId));
            RequireId(observerStableId, nameof(observerStableId));
            RequireId(axisXName, nameof(axisXName));
            RequireId(axisYName, nameof(axisYName));
            if (observatoryProbe == null)
            {
                throw new InvalidOperationException(
                    $"Zombie cognition source '{stableCompositionId}' requires " +
                    "an outward-only Observatory probe before its runner initializes.");
            }

            cognition = KLEPZombieNeutralCognition.Create(
                memoryOwnerId,
                observerStableId,
                axisXName,
                axisYName);
            observatoryProbe.AttachEmotion(cognition.Emotion);
            observatoryProbe.AttachMemory(cognition.Memory);
            observatoryProbe.AttachObserver(cognition.Observer);
            agentComposition = new KLEPAgentComposition(
                KLEPAgentConfiguration.Default,
                cognition.Observer);
            return agentComposition;
        }

        private static string RequireId(string value, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "A Zombie cognition source requires a non-empty identity.",
                    parameterName);
            }

            return value;
        }
    }
}
