using Roll4d4.Klep.Core;

namespace Roll4d4.Klep.Unity
{
    /// <summary>
    /// Applies Unity-side effects after one completed Agent Tick. A sink may
    /// inspect the immutable trace; it cannot change the Tick that produced it.
    /// Once registered, it must remain active for the lifetime of its runner.
    /// </summary>
    public interface IKLEPAgentTickSink
    {
        string StableTickSinkId { get; }
        void ApplyTick(KLEPAgentTickTrace trace);
    }
}
