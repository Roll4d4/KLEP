using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Roll4d4.Klep.Core;
using UnityEngine;

namespace Roll4d4.Klep.Unity
{
    public enum KLEPUnityBindingKind
    {
        ObservationSource,
        ExecutableProvider,
        TickSink,
        AgentCompositionSource
    }

    /// <summary>
    /// String-only projection of a Unity adapter owned by one runner. It does
    /// not expose the component or any callback surface to diagnostics.
    /// </summary>
    public sealed class KLEPUnityBindingSnapshot
    {
        internal KLEPUnityBindingSnapshot(
            KLEPUnityBindingKind kind,
            string stableId,
            string componentName,
            string componentType,
            bool isAlive,
            bool isActiveAndEnabled)
        {
            Kind = kind;
            StableId = stableId ?? string.Empty;
            ComponentName = componentName ?? string.Empty;
            ComponentType = componentType ?? string.Empty;
            IsAlive = isAlive;
            IsActiveAndEnabled = isActiveAndEnabled;
        }

        public KLEPUnityBindingKind Kind { get; }
        public string StableId { get; }
        public string ComponentName { get; }
        public string ComponentType { get; }
        public bool IsAlive { get; }
        public bool IsActiveAndEnabled { get; }
    }

    public enum KLEPUnityEffectApplicationStatus
    {
        NotReached,
        Succeeded,
        Faulted
    }

    /// <summary>
    /// One completed or faulted Core/Agent trace plus the state of its later
    /// Unity sink phase. Both outcomes are retained because Core may already
    /// have advanced when a later effect sink faults.
    /// </summary>
    public sealed class KLEPNeuronRunnerTraceRecord
    {
        internal KLEPNeuronRunnerTraceRecord(
            KLEPAgentTickTrace trace,
            KLEPUnityEffectApplicationStatus effectStatus,
            string faultedSinkId,
            Exception fault)
        {
            Trace = trace ?? throw new ArgumentNullException(nameof(trace));
            EffectStatus = effectStatus;
            FaultedSinkId = faultedSinkId;
            FaultExceptionType = fault == null
                ? null
                : fault.GetType().FullName ?? fault.GetType().Name;
            FaultMessage = fault == null ? null : fault.Message;
        }

        public KLEPAgentTickTrace Trace { get; }
        public long CycleIndex => Trace.Decision.CycleIndex;
        public KLEPUnityEffectApplicationStatus EffectStatus { get; }
        public string FaultedSinkId { get; }
        public string FaultExceptionType { get; }
        public string FaultMessage { get; }
    }

    /// <summary>
    /// The sole Unity frame driver for one KLEP Agent and Neuron. Observation
    /// components never use Update or FixedUpdate themselves.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KLEPNeuronRunner : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Stable runtime identity for this Neuron. Compared ordinally.")]
        private string neuronStableId = string.Empty;

        [SerializeField]
        [Tooltip("When enabled, Update samples every source and performs one Agent Tick. Disable this when an external host calls TickOnce.")]
        private bool automaticTick = true;

        [SerializeField]
        [Range(1, 1024)]
        [Tooltip("Bounded completed-cycle history retained only for diagnostics.")]
        private int diagnosticHistoryCapacity = 128;

        private readonly List<ObservationBinding> bindings =
            new List<ObservationBinding>();
        private readonly List<ProviderBinding> providerBindings =
            new List<ProviderBinding>();
        private readonly List<TickSinkBinding> tickSinks =
            new List<TickSinkBinding>();
        private readonly KLEPAgentCompositionResolver agentCompositionResolver =
            new KLEPAgentCompositionResolver();
        private AgentCompositionBinding agentCompositionBinding;
        private IReadOnlyList<IKLEPObservationSource> observationSources =
            Array.Empty<IKLEPObservationSource>();
        private readonly List<KLEPNeuronRunnerTraceRecord> traceHistory =
            new List<KLEPNeuronRunnerTraceRecord>();

        public string NeuronStableId => neuronStableId;
        public bool AutomaticTick
        {
            get => automaticTick;
            set => automaticTick = value;
        }

        public bool IsInitialized { get; private set; }
        public bool IsFaulted { get; private set; }
        public Exception LastFault { get; private set; }
        public KLEPKeyDefinitionCache KeyDefinitions { get; private set; }
        public KLEPNeuron Neuron { get; private set; }
        public KLEPAgent Agent { get; private set; }
        public IReadOnlyList<IKLEPObservationSource> ObservationSources =>
            observationSources;
        public int DiagnosticHistoryCapacity => diagnosticHistoryCapacity;
        public KLEPNeuronRunnerTraceRecord LastRetainedTrace =>
            traceHistory.Count == 0 ? null : traceHistory[traceHistory.Count - 1];

        public IReadOnlyList<KLEPNeuronRunnerTraceRecord>
            GetRecentTraceSnapshot()
        {
            return new ReadOnlyCollection<KLEPNeuronRunnerTraceRecord>(
                new List<KLEPNeuronRunnerTraceRecord>(traceHistory));
        }

        public IReadOnlyList<KLEPUnityBindingSnapshot> GetBindingSnapshot()
        {
            var snapshots = new List<KLEPUnityBindingSnapshot>(
                bindings.Count + providerBindings.Count + tickSinks.Count +
                (agentCompositionBinding == null ? 0 : 1));
            foreach (ObservationBinding binding in bindings)
            {
                snapshots.Add(CreateBindingSnapshot(
                    KLEPUnityBindingKind.ObservationSource,
                    binding.StableId,
                    binding.Component));
            }

            foreach (ProviderBinding binding in providerBindings)
            {
                snapshots.Add(CreateBindingSnapshot(
                    KLEPUnityBindingKind.ExecutableProvider,
                    binding.StableId,
                    binding.Component));
            }

            foreach (TickSinkBinding binding in tickSinks)
            {
                snapshots.Add(CreateBindingSnapshot(
                    KLEPUnityBindingKind.TickSink,
                    binding.StableId,
                    binding.Component));
            }

            if (agentCompositionBinding != null)
            {
                snapshots.Add(CreateBindingSnapshot(
                    KLEPUnityBindingKind.AgentCompositionSource,
                    agentCompositionBinding.StableId,
                    agentCompositionBinding.Component));
            }

            return new ReadOnlyCollection<KLEPUnityBindingSnapshot>(snapshots);
        }

        /// <summary>
        /// Configures a runner created by a runtime test or host before Awake.
        /// Authored scene objects normally use the Inspector fields directly.
        /// </summary>
        public void Configure(string stableId, bool tickAutomatically = true)
        {
            if (IsInitialized)
            {
                throw new InvalidOperationException(
                    "An initialized KLEP Neuron runner cannot be reconfigured.");
            }

            if (string.IsNullOrWhiteSpace(stableId))
            {
                throw new ArgumentException(
                    "A non-empty stable Neuron ID is required.", nameof(stableId));
            }

            if (agentCompositionResolver.HasBoundSource &&
                !StringComparer.Ordinal.Equals(neuronStableId, stableId))
            {
                throw new InvalidOperationException(
                    "A runner cannot change its Neuron ID after an owned Agent " +
                    "composition source has already built successfully.");
            }

            neuronStableId = stableId;
            automaticTick = tickAutomatically;
        }

        /// <summary>
        /// Injects project-owned Agent policy and optional Observer before
        /// initialization. This is the programmatic equivalent of an owned
        /// <see cref="IKLEPAgentCompositionSource"/> component. Supplying both
        /// forms is rejected rather than choosing one by Unity callback order.
        /// </summary>
        public void ConfigureAgent(
            KLEPAgentConfiguration configuration = null,
            IKLEPGuidanceObserver guidanceObserver = null)
        {
            if (IsInitialized)
            {
                throw new InvalidOperationException(
                    "An initialized KLEP Neuron runner cannot replace its Agent composition.");
            }

            agentCompositionResolver.Configure(new KLEPAgentComposition(
                configuration,
                guidanceObserver));
        }

        private void Awake()
        {
            Initialize();
        }

        /// <summary>
        /// Discovers child observation sources including inactive children,
        /// orders them by stable sensor ID, builds their Core executables, and
        /// attaches one Agent before the first Tick.
        /// </summary>
        public void Initialize()
        {
            if (IsInitialized)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(neuronStableId))
            {
                throw new InvalidOperationException(
                    $"KLEP Neuron runner '{name}' requires a non-empty stable Neuron ID.");
            }

            MonoBehaviour[] ownedComponents = DiscoverOwnedComponents();
            List<ObservationBinding> discovered =
                DiscoverObservationSources(ownedComponents);
            List<ProviderBinding> discoveredProviders =
                DiscoverExecutableProviders(ownedComponents);
            List<TickSinkBinding> discoveredSinks =
                DiscoverTickSinks(ownedComponents);
            List<AgentCompositionBinding> discoveredAgentCompositions =
                DiscoverAgentCompositionSources(ownedComponents);
            ValidateProviderAndSinkActivity(
                discoveredProviders,
                discoveredSinks,
                "before initialization");
            var candidates = new List<KLEPAgentCompositionCandidate>(
                discoveredAgentCompositions.Count);
            foreach (AgentCompositionBinding binding in
                     discoveredAgentCompositions)
            {
                AgentCompositionBinding captured = binding;
                candidates.Add(new KLEPAgentCompositionCandidate(
                    captured.StableId,
                    captured.Component,
                    IsEnabledInActiveHierarchy(captured.Component),
                    () => captured.Source.BuildAgentComposition()));
            }

            KLEPAgentComposition agentComposition =
                agentCompositionResolver.Resolve(name, candidates);
            if (agentCompositionResolver.HasBoundSource)
            {
                for (int index = 0;
                     index < discoveredAgentCompositions.Count;
                     index++)
                {
                    AgentCompositionBinding binding =
                        discoveredAgentCompositions[index];
                    if (ReferenceEquals(
                            binding.Component,
                            agentCompositionResolver.BoundSourceIdentity) &&
                        StringComparer.Ordinal.Equals(
                            binding.StableId,
                            agentCompositionResolver.BoundSourceId))
                    {
                        agentCompositionBinding = binding;
                        break;
                    }
                }
            }
            var keyDefinitions = new KLEPKeyDefinitionCache();
            var neuron = new KLEPNeuron(neuronStableId);
            var exposedSources = new List<IKLEPObservationSource>(discovered.Count);
            var executableBuilds = new List<ExecutableBuild>();

            foreach (ObservationBinding binding in discovered)
            {
                KLEPExecutableBase executable =
                    binding.Source.BuildExecutable(keyDefinitions);
                if (executable == null)
                {
                    throw new InvalidOperationException(
                        $"Observation source '{binding.StableId}' returned no Core executable.");
                }

                if (!StringComparer.Ordinal.Equals(
                        executable.StableId, binding.StableId))
                {
                    throw new InvalidOperationException(
                        $"Observation source '{binding.StableId}' built executable " +
                        $"'{executable.StableId}'. Their stable IDs must match.");
                }

                binding.Executable = executable;
                executableBuilds.Add(new ExecutableBuild(
                    binding.StableId, executable));
                exposedSources.Add(binding.Source);
            }

            foreach (ProviderBinding binding in discoveredProviders)
            {
                IReadOnlyList<KLEPExecutableBase> provided =
                    binding.Provider.BuildExecutables(keyDefinitions);
                if (provided == null || provided.Count == 0)
                {
                    throw new InvalidOperationException(
                        $"Executable provider '{binding.StableId}' returned no " +
                        "Core Executables.");
                }

                for (int index = 0; index < provided.Count; index++)
                {
                    KLEPExecutableBase executable = provided[index];
                    if (executable == null)
                    {
                        throw new InvalidOperationException(
                            $"Executable provider '{binding.StableId}' returned " +
                            $"a null Executable at index {index}.");
                    }

                    executableBuilds.Add(new ExecutableBuild(
                        binding.StableId, executable));
                }
            }

            executableBuilds.Sort((left, right) =>
                StringComparer.Ordinal.Compare(
                    left.Executable.StableId,
                    right.Executable.StableId));
            for (int index = 1; index < executableBuilds.Count; index++)
            {
                ExecutableBuild previous = executableBuilds[index - 1];
                ExecutableBuild current = executableBuilds[index];
                if (StringComparer.Ordinal.Equals(
                        previous.Executable.StableId,
                        current.Executable.StableId))
                {
                    throw new InvalidOperationException(
                        $"KLEP Neuron runner '{name}' received duplicate " +
                        $"Executable stable ID '{current.Executable.StableId}' " +
                        $"from '{previous.OwnerId}' and '{current.OwnerId}'.");
                }
            }

            foreach (ExecutableBuild build in executableBuilds)
            {
                neuron.RegisterExecutable(build.Executable);
            }

            var agent = new KLEPAgent(
                neuron,
                agentComposition.Configuration,
                agentComposition.GuidanceObserver);

            bindings.AddRange(discovered);
            providerBindings.AddRange(discoveredProviders);
            tickSinks.AddRange(discoveredSinks);
            observationSources =
                new ReadOnlyCollection<IKLEPObservationSource>(exposedSources);
            KeyDefinitions = keyDefinitions;
            Neuron = neuron;
            Agent = agent;
            IsInitialized = true;
        }

        /// <summary>
        /// Samples every registered source in stable-ID order, then advances the
        /// Agent exactly once. No Agent Tick occurs if a sample throws.
        /// </summary>
        public KLEPAgentTickTrace TickOnce()
        {
            if (IsFaulted)
            {
                throw new InvalidOperationException(
                    $"KLEP Neuron runner '{name}' is latched after a post-Tick " +
                    "Unity effect fault. Repair or recreate the runner before " +
                    "advancing its Agent again.",
                    LastFault);
            }

            if (!IsInitialized)
            {
                Initialize();
            }

            ValidateLiveBindings();

            foreach (ObservationBinding binding in bindings)
            {
                binding.Source.SampleObservation(
                    binding.Executable,
                    binding.Component.isActiveAndEnabled);
            }

            // Sampling is allowed to invoke arbitrary Unity callbacks. Recheck
            // the effect-bearing bindings before Core advances so a disabled
            // provider or sink cannot leave a successful action with no Unity
            // effect applied.
            ValidateLiveBindings();

            KLEPAgentTickTrace traceBeforeTick = Agent.LastTrace;
            KLEPAgentTickTrace trace;
            try
            {
                trace = Agent.Tick();
            }
            catch (Exception exception)
            {
                // Agent/Core owns the fault trace. Retain it only when this Tick
                // produced a new trace; never re-label an older successful cycle
                // as the cause of the current exception.
                KLEPAgentTickTrace faultTrace = Agent.LastTrace;
                if (faultTrace != null &&
                    !ReferenceEquals(faultTrace, traceBeforeTick) &&
                    faultTrace.Decision != null)
                {
                    RememberTrace(new KLEPNeuronRunnerTraceRecord(
                        faultTrace,
                        KLEPUnityEffectApplicationStatus.NotReached,
                        null,
                        exception));
                }

                throw;
            }

            string activeSinkId = null;
            try
            {
                foreach (TickSinkBinding binding in tickSinks)
                {
                    activeSinkId = binding.StableId;
                    if (!binding.Component.isActiveAndEnabled)
                    {
                        throw new InvalidOperationException(
                            $"Agent Tick sink '{binding.StableId}' became inactive " +
                            "while its Tick was being applied.");
                    }

                    binding.Sink.ApplyTick(trace);
                }

            }
            catch (Exception exception)
            {
                RememberTrace(new KLEPNeuronRunnerTraceRecord(
                    trace,
                    KLEPUnityEffectApplicationStatus.Faulted,
                    activeSinkId,
                    exception));
                // Core has already advanced and may have queued an outcome for
                // learning at the next boundary. Latch the host so that outcome
                // cannot be credited after its Unity effect failed.
                automaticTick = false;
                IsFaulted = true;
                LastFault = exception;
                throw new InvalidOperationException(
                    $"KLEP Neuron runner '{name}' failed while applying Unity " +
                    $"effects for Core cycle {trace.Decision.CycleIndex}. " +
                    "Automatic ticking is now latched off.",
                    exception);
            }

            RememberTrace(new KLEPNeuronRunnerTraceRecord(
                trace,
                KLEPUnityEffectApplicationStatus.Succeeded,
                null,
                null));

            return trace;
        }

        private void RememberTrace(KLEPNeuronRunnerTraceRecord record)
        {
            int capacity = Mathf.Clamp(diagnosticHistoryCapacity, 1, 1024);
            while (traceHistory.Count >= capacity)
            {
                traceHistory.RemoveAt(0);
            }

            traceHistory.Add(record);
        }

        private static KLEPUnityBindingSnapshot CreateBindingSnapshot(
            KLEPUnityBindingKind kind,
            string stableId,
            MonoBehaviour component)
        {
            bool isAlive = component != null;
            return new KLEPUnityBindingSnapshot(
                kind,
                stableId,
                isAlive ? component.name : "<destroyed>",
                isAlive
                    ? component.GetType().FullName ?? component.GetType().Name
                    : "<destroyed>",
                isAlive,
                isAlive && component.isActiveAndEnabled);
        }

        private void Update()
        {
            if (automaticTick)
            {
                TickOnce();
            }
        }

        private MonoBehaviour[] DiscoverOwnedComponents()
        {
            MonoBehaviour[] components =
                GetComponentsInChildren<MonoBehaviour>(true);
            var owned = new List<MonoBehaviour>();

            foreach (MonoBehaviour component in components)
            {
                // A nested runner owns its own descendants. Without this
                // boundary, parent/child Awake order could bind one source to
                // two Neurons and make otherwise valid hierarchies fail.
                KLEPNeuronRunner nearestRunner =
                    component.GetComponentInParent<KLEPNeuronRunner>(true);
                if (!ReferenceEquals(nearestRunner, this))
                {
                    continue;
                }

                owned.Add(component);
            }

            return owned.ToArray();
        }

        private List<ObservationBinding> DiscoverObservationSources(
            IEnumerable<MonoBehaviour> components)
        {
            var discovered = new List<ObservationBinding>();

            foreach (MonoBehaviour component in components)
            {
                if (!(component is IKLEPObservationSource source))
                {
                    continue;
                }

                string stableId = source.StableSensorId;
                if (string.IsNullOrWhiteSpace(stableId))
                {
                    throw new InvalidOperationException(
                        $"Observation source '{component.name}' requires a " +
                        "non-empty stable sensor ID.");
                }

                discovered.Add(new ObservationBinding(
                    stableId, component, source));
            }

            discovered.Sort((left, right) =>
                StringComparer.Ordinal.Compare(left.StableId, right.StableId));

            for (int index = 1; index < discovered.Count; index++)
            {
                if (StringComparer.Ordinal.Equals(
                        discovered[index - 1].StableId,
                        discovered[index].StableId))
                {
                    throw new InvalidOperationException(
                        $"KLEP Neuron runner '{name}' discovered duplicate sensor " +
                        $"stable ID '{discovered[index].StableId}'.");
                }
            }

            return discovered;
        }

        private List<ProviderBinding> DiscoverExecutableProviders(
            IEnumerable<MonoBehaviour> components)
        {
            var discovered = new List<ProviderBinding>();
            foreach (MonoBehaviour component in components)
            {
                if (!(component is IKLEPExecutableProvider provider))
                {
                    continue;
                }

                string stableId = provider.StableProviderId;
                ValidateComponentId(stableId, "Executable provider", component);
                discovered.Add(new ProviderBinding(stableId, component, provider));
            }

            discovered.Sort((left, right) =>
                StringComparer.Ordinal.Compare(left.StableId, right.StableId));
            RejectDuplicateComponentIds(
                discovered, "executable provider", binding => binding.StableId);
            return discovered;
        }

        private List<TickSinkBinding> DiscoverTickSinks(
            IEnumerable<MonoBehaviour> components)
        {
            var discovered = new List<TickSinkBinding>();
            foreach (MonoBehaviour component in components)
            {
                if (!(component is IKLEPAgentTickSink sink))
                {
                    continue;
                }

                string stableId = sink.StableTickSinkId;
                ValidateComponentId(stableId, "Agent Tick sink", component);
                discovered.Add(new TickSinkBinding(stableId, component, sink));
            }

            discovered.Sort((left, right) =>
                StringComparer.Ordinal.Compare(left.StableId, right.StableId));
            RejectDuplicateComponentIds(
                discovered, "Agent Tick sink", binding => binding.StableId);
            return discovered;
        }

        private List<AgentCompositionBinding> DiscoverAgentCompositionSources(
            IEnumerable<MonoBehaviour> components)
        {
            var discovered = new List<AgentCompositionBinding>();
            foreach (MonoBehaviour component in components)
            {
                if (!(component is IKLEPAgentCompositionSource source))
                {
                    continue;
                }

                string stableId = source.StableAgentCompositionId;
                ValidateComponentId(stableId, "Agent composition source", component);
                discovered.Add(new AgentCompositionBinding(
                    stableId,
                    component,
                    source));
            }

            discovered.Sort((left, right) =>
                StringComparer.Ordinal.Compare(left.StableId, right.StableId));
            return discovered;
        }

        private void ValidateLiveBindings()
        {
            foreach (ObservationBinding binding in bindings)
            {
                if (binding.Component == null)
                {
                    throw new InvalidOperationException(
                        $"Observation source '{binding.StableId}' was destroyed " +
                        "after its executable was registered.");
                }
            }

            foreach (ProviderBinding binding in providerBindings)
            {
                if (binding.Component == null)
                {
                    throw new InvalidOperationException(
                        $"Executable provider '{binding.StableId}' was destroyed " +
                        "after its Executables were registered.");
                }

                if (!binding.Component.isActiveAndEnabled)
                {
                    throw new InvalidOperationException(
                        $"Executable provider '{binding.StableId}' is inactive. " +
                        "A registered provider must remain active so its Core " +
                        "Executables cannot report results without their Unity adapter.");
                }
            }

            foreach (TickSinkBinding binding in tickSinks)
            {
                if (binding.Component == null)
                {
                    throw new InvalidOperationException(
                        $"Agent Tick sink '{binding.StableId}' was destroyed " +
                        "after runner initialization.");
                }

                if (!binding.Component.isActiveAndEnabled)
                {
                    throw new InvalidOperationException(
                        $"Agent Tick sink '{binding.StableId}' is inactive. " +
                        "A registered sink must remain active while its runner Ticks.");
                }
            }
        }

        private static void ValidateProviderAndSinkActivity(
            IReadOnlyList<ProviderBinding> providers,
            IReadOnlyList<TickSinkBinding> sinks,
            string phase)
        {
            foreach (ProviderBinding binding in providers)
            {
                if (!IsEnabledInActiveHierarchy(binding.Component))
                {
                    throw new InvalidOperationException(
                        $"Executable provider '{binding.StableId}' is inactive " +
                        $"{phase}. Enable it before its runner initializes.");
                }
            }

            foreach (TickSinkBinding binding in sinks)
            {
                if (!IsEnabledInActiveHierarchy(binding.Component))
                {
                    throw new InvalidOperationException(
                        $"Agent Tick sink '{binding.StableId}' is inactive " +
                        $"{phase}. Enable it before its runner initializes.");
                }
            }
        }

        private static bool IsEnabledInActiveHierarchy(MonoBehaviour component)
        {
            // During GameObject.SetActive(true), one component's Awake can run
            // before a sibling has received OnEnable. isActiveAndEnabled is
            // transiently false in that window even though the sibling is
            // authored enabled on an active hierarchy. These two stable fields
            // express the configuration the runner is validating.
            return component.enabled && component.gameObject.activeInHierarchy;
        }

        private static void ValidateComponentId(
            string stableId,
            string componentKind,
            MonoBehaviour component)
        {
            if (string.IsNullOrWhiteSpace(stableId))
            {
                throw new InvalidOperationException(
                    $"{componentKind} '{component.name}' requires a non-empty " +
                    "stable ID.");
            }
        }

        private void RejectDuplicateComponentIds<TBinding>(
            IReadOnlyList<TBinding> discovered,
            string componentKind,
            Func<TBinding, string> getStableId)
        {
            for (int index = 1; index < discovered.Count; index++)
            {
                string previous = getStableId(discovered[index - 1]);
                string current = getStableId(discovered[index]);
                if (StringComparer.Ordinal.Equals(previous, current))
                {
                    throw new InvalidOperationException(
                        $"KLEP Neuron runner '{name}' discovered duplicate " +
                        $"{componentKind} stable ID '{current}'.");
                }
            }
        }

        private sealed class ObservationBinding
        {
            internal ObservationBinding(
                string stableId,
                MonoBehaviour component,
                IKLEPObservationSource source)
            {
                StableId = stableId;
                Component = component;
                Source = source;
            }

            internal string StableId { get; }
            internal MonoBehaviour Component { get; }
            internal IKLEPObservationSource Source { get; }
            internal KLEPExecutableBase Executable { get; set; }
        }

        private sealed class ProviderBinding
        {
            internal ProviderBinding(
                string stableId,
                MonoBehaviour component,
                IKLEPExecutableProvider provider)
            {
                StableId = stableId;
                Component = component;
                Provider = provider;
            }

            internal string StableId { get; }
            internal MonoBehaviour Component { get; }
            internal IKLEPExecutableProvider Provider { get; }
        }

        private sealed class TickSinkBinding
        {
            internal TickSinkBinding(
                string stableId,
                MonoBehaviour component,
                IKLEPAgentTickSink sink)
            {
                StableId = stableId;
                Component = component;
                Sink = sink;
            }

            internal string StableId { get; }
            internal MonoBehaviour Component { get; }
            internal IKLEPAgentTickSink Sink { get; }
        }

        private sealed class AgentCompositionBinding
        {
            internal AgentCompositionBinding(
                string stableId,
                MonoBehaviour component,
                IKLEPAgentCompositionSource source)
            {
                StableId = stableId;
                Component = component;
                Source = source;
            }

            internal string StableId { get; }
            internal MonoBehaviour Component { get; }
            internal IKLEPAgentCompositionSource Source { get; }
        }

        private readonly struct ExecutableBuild
        {
            internal ExecutableBuild(
                string ownerId,
                KLEPExecutableBase executable)
            {
                OwnerId = ownerId;
                Executable = executable;
            }

            internal string OwnerId { get; }
            internal KLEPExecutableBase Executable { get; }
        }
    }
}
