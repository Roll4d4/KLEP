using Roll4d4.Klep.Core;

namespace Roll4d4.Klep.Unity
{
    /// <summary>
    /// Narrow boundary between Unity world sampling and deterministic KLEP Core
    /// execution. A runner builds sources once, samples them in stable-ID order,
    /// and only then advances its Agent.
    /// </summary>
    public interface IKLEPObservationSource
    {
        string StableSensorId { get; }

        /// <summary>
        /// Builds the pure Core executable registered for this source. Key assets
        /// must be resolved through the runner-owned cache. This preparation must
        /// not retain the cache or executable: a failed runner initialization is
        /// allowed to discard both and retry from a clean state.
        /// </summary>
        KLEPExecutableBase BuildExecutable(KLEPKeyDefinitionCache keyDefinitions);

        /// <summary>
        /// Captures the observation for the next Agent Tick. The runner passes
        /// false for a disabled component or inactive GameObject so the source
        /// can explicitly clear stale observations.
        /// </summary>
        void SampleObservation(
            KLEPExecutableBase executable,
            bool isSourceActive);
    }
}
