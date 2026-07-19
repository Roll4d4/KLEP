using System.Collections.Generic;
using Roll4d4.Klep.Core;

namespace Roll4d4.Klep.Unity
{
    /// <summary>
    /// Unity authoring boundary for pure Core Executables that are not world
    /// observations. Providers are built before the runner's first Tick and
    /// must remain active for the lifetime of that runner.
    /// </summary>
    public interface IKLEPExecutableProvider
    {
        string StableProviderId { get; }

        /// <summary>
        /// Creates the provider's pure Core Executables. Preparation must not
        /// retain the cache or created Executables so failed initialization can
        /// be discarded and retried atomically.
        /// </summary>
        IReadOnlyList<KLEPExecutableBase> BuildExecutables(
            KLEPKeyDefinitionCache keyDefinitions);
    }
}
