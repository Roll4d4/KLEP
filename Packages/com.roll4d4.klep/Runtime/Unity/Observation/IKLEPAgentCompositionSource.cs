using Roll4d4.Klep.Core;

namespace Roll4d4.Klep.Unity
{
    /// <summary>
    /// Immutable dependencies used when one Unity runner constructs its Agent.
    /// The source supplies policy and guidance; it receives no Neuron handle and
    /// cannot register behavior or advance the decision cycle through this seam.
    /// Trusted hosts must not share mutable Agent-specific Observer, Emotion, or
    /// Memory state across runners merely by wrapping it more than once.
    /// </summary>
    public sealed class KLEPAgentComposition
    {
        public KLEPAgentComposition(
            KLEPAgentConfiguration configuration = null,
            IKLEPGuidanceObserver guidanceObserver = null)
        {
            Configuration = configuration ?? KLEPAgentConfiguration.Default;
            GuidanceObserver = guidanceObserver;
        }

        public KLEPAgentConfiguration Configuration { get; }
        public IKLEPGuidanceObserver GuidanceObserver { get; }
    }

    /// <summary>
    /// Optional project-owned Unity construction seam for Agent configuration
    /// and Observer injection. A runner accepts at most one owned source and
    /// caches its first successful result before constructing its Agent.
    ///
    /// Unity can invoke the runner's Awake before this source's own Awake. Both
    /// the stable ID and builder must therefore work from serialized or otherwise
    /// preconfigured state without depending on the source's Awake having run.
    /// If the builder itself throws or returns null, a repaired initialization
    /// attempt may invoke it again; failed calls must be retry-safe.
    /// </summary>
    public interface IKLEPAgentCompositionSource
    {
        string StableAgentCompositionId { get; }
        KLEPAgentComposition BuildAgentComposition();
    }
}
