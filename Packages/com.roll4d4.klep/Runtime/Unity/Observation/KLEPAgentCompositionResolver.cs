using System;
using System.Collections.Generic;

namespace Roll4d4.Klep.Unity
{
    /// <summary>
    /// Engine-free description of one Unity-owned composition source. Keeping
    /// selection state separate from hierarchy discovery makes the runner's
    /// construction policy executable in a non-PlayMode regression suite.
    /// </summary>
    internal sealed class KLEPAgentCompositionCandidate
    {
        internal KLEPAgentCompositionCandidate(
            string stableId,
            object sourceIdentity,
            bool isActive,
            Func<KLEPAgentComposition> build)
        {
            StableId = stableId;
            SourceIdentity = sourceIdentity;
            IsActive = isActive;
            Build = build;
        }

        internal string StableId { get; }
        internal object SourceIdentity { get; }
        internal bool IsActive { get; }
        internal Func<KLEPAgentComposition> Build { get; }
    }

    /// <summary>
    /// Stateful policy for choosing and caching one Agent composition. It does
    /// not discover Unity components or construct an Agent; the runner supplies
    /// immutable candidates from its owned hierarchy.
    /// </summary>
    internal sealed class KLEPAgentCompositionResolver
    {
        private KLEPAgentComposition configuredComposition;
        private KLEPAgentComposition builtComposition;
        private object boundSourceIdentity;
        private string boundSourceId;

        internal bool HasBoundSource => boundSourceIdentity != null;
        internal object BoundSourceIdentity => boundSourceIdentity;
        internal string BoundSourceId => boundSourceId;

        internal void Configure(KLEPAgentComposition composition)
        {
            if (composition == null)
            {
                throw new ArgumentNullException(nameof(composition));
            }

            if (configuredComposition != null || builtComposition != null)
            {
                throw new InvalidOperationException(
                    "A KLEP Neuron runner accepts only one Agent composition path.");
            }

            configuredComposition = composition;
        }

        internal KLEPAgentComposition Resolve(
            string runnerName,
            IReadOnlyList<KLEPAgentCompositionCandidate> candidates)
        {
            string displayName = string.IsNullOrWhiteSpace(runnerName)
                ? "<unnamed>"
                : runnerName;
            if (candidates == null)
            {
                throw new ArgumentNullException(nameof(candidates));
            }

            var ordered = new List<KLEPAgentCompositionCandidate>(
                candidates.Count);
            for (int index = 0; index < candidates.Count; index++)
            {
                KLEPAgentCompositionCandidate candidate = candidates[index];
                if (candidate == null)
                {
                    throw new ArgumentException(
                        "Agent composition candidates cannot contain null.",
                        nameof(candidates));
                }

                if (string.IsNullOrWhiteSpace(candidate.StableId))
                {
                    throw new InvalidOperationException(
                        "An Agent composition source requires a non-empty stable ID.");
                }

                if (candidate.SourceIdentity == null)
                {
                    throw new InvalidOperationException(
                        $"Agent composition source '{candidate.StableId}' has no stable identity.");
                }

                if (candidate.Build == null)
                {
                    throw new InvalidOperationException(
                        $"Agent composition source '{candidate.StableId}' has no builder.");
                }

                ordered.Add(candidate);
            }

            ordered.Sort((left, right) => StringComparer.Ordinal.Compare(
                left.StableId,
                right.StableId));
            if (ordered.Count > 1)
            {
                throw new InvalidOperationException(
                    $"KLEP Neuron runner '{displayName}' discovered more than one " +
                    $"Agent composition source ('{ordered[0].StableId}' and " +
                    $"'{ordered[1].StableId}'). Use exactly one source.");
            }

            KLEPAgentCompositionCandidate discovered =
                ordered.Count == 0 ? null : ordered[0];
            if (HasBoundSource)
            {
                if (discovered == null ||
                    !ReferenceEquals(
                        discovered.SourceIdentity,
                        boundSourceIdentity) ||
                    !StringComparer.Ordinal.Equals(
                        discovered.StableId,
                        boundSourceId))
                {
                    throw new InvalidOperationException(
                        $"KLEP Neuron runner '{displayName}' cannot replace or " +
                        "rename an Agent composition source after it built successfully.");
                }
            }

            if (discovered != null && !discovered.IsActive)
            {
                throw new InvalidOperationException(
                    $"Agent composition source '{discovered.StableId}' is inactive " +
                    "before initialization. Enable it before its runner initializes.");
            }

            if (configuredComposition != null && discovered != null)
            {
                throw new InvalidOperationException(
                    $"KLEP Neuron runner '{displayName}' has both a programmatic " +
                    $"Agent composition and owned source '{discovered.StableId}'. " +
                    "Use exactly one composition path.");
            }

            if (configuredComposition != null)
            {
                return configuredComposition;
            }

            if (discovered == null)
            {
                return new KLEPAgentComposition();
            }

            if (builtComposition != null)
            {
                return builtComposition;
            }

            KLEPAgentComposition built = discovered.Build();
            if (built == null)
            {
                throw new InvalidOperationException(
                    $"Agent composition source '{discovered.StableId}' returned no composition.");
            }

            // Commit only a successful build. A builder that throws or returns
            // null remains retryable after the project repairs its state.
            builtComposition = built;
            boundSourceIdentity = discovered.SourceIdentity;
            boundSourceId = discovered.StableId;
            return builtComposition;
        }
    }
}
