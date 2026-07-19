using System;
using System.Collections.Generic;
using Roll4d4.Klep.Core;
using Roll4d4.Klep.Unity;
using Roll4d4.Klep.ZombieTest;

internal static class Program
{
    private static int assertions;

    private static int Main()
    {
        try
        {
            VerifyDefaultAndProgrammaticInjection();
            VerifyOneSourceBuildsAndCaches();
            VerifyFailedBuildCanBeRepairedAndRetried();
            VerifyMultipleInactiveAndConflictingSourcesFailClosed();
            VerifySuccessfulSourceCannotDisappearRenameOrChange();
            VerifyNeutralZombieCompositionCannotChangeSelection();
            Console.WriteLine(
                $"KLEP Unity composition smoke passed {assertions} assertions.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    private static void VerifyDefaultAndProgrammaticInjection()
    {
        var defaultResolver = new KLEPAgentCompositionResolver();
        KLEPAgentComposition defaults = defaultResolver.Resolve(
            "default.runner",
            Array.Empty<KLEPAgentCompositionCandidate>());
        Expect(ReferenceEquals(
                defaults.Configuration,
                KLEPAgentConfiguration.Default),
            "No source preserves default Agent configuration");
        Expect(defaults.GuidanceObserver == null,
            "No source preserves no-Observer behavior");

        var configuration = new KLEPAgentConfiguration(
            guidanceConfidenceThreshold: 0.75f);
        var observer = new AbstainingObserver("observer.injected");
        var composition = new KLEPAgentComposition(configuration, observer);
        var resolver = new KLEPAgentCompositionResolver();
        resolver.Configure(composition);
        KLEPAgentComposition resolved = resolver.Resolve(
            "configured.runner",
            Array.Empty<KLEPAgentCompositionCandidate>());
        Expect(ReferenceEquals(resolved, composition),
            "Programmatic composition is preserved by reference");

        var agent = new KLEPAgent(
            new KLEPNeuron("configured.neuron"),
            resolved.Configuration,
            resolved.GuidanceObserver);
        Expect(ReferenceEquals(agent.Configuration, configuration),
            "Resolved configuration is injected into the Agent");
        Expect(ReferenceEquals(agent.GuidanceObserver, observer),
            "Resolved Observer is injected into the Agent");
        ExpectThrows<InvalidOperationException>(
            () => resolver.Configure(new KLEPAgentComposition()),
            "A second programmatic assignment is rejected");
    }

    private static void VerifyOneSourceBuildsAndCaches()
    {
        var resolver = new KLEPAgentCompositionResolver();
        var identity = new object();
        var composition = new KLEPAgentComposition(
            guidanceObserver: new AbstainingObserver("observer.source"));
        int builds = 0;
        var candidate = new KLEPAgentCompositionCandidate(
            "composition.source",
            identity,
            isActive: true,
            build: () =>
            {
                builds++;
                return composition;
            });

        KLEPAgentComposition first = resolver.Resolve(
            "source.runner",
            new[] { candidate });
        Expect(ReferenceEquals(first, composition),
            "The single active source supplies the composition");
        Expect(builds == 1,
            "The source builds once on first discovery");
        Expect(resolver.HasBoundSource,
            "A successful source becomes the stable bound source");
        Expect(ReferenceEquals(resolver.BoundSourceIdentity, identity),
            "The bound source retains exact object identity");
        Expect(resolver.BoundSourceId == "composition.source",
            "The bound source retains its stable ID");

        KLEPAgentComposition retry = resolver.Resolve(
            "source.runner",
            new[] { candidate });
        Expect(ReferenceEquals(retry, composition),
            "Initialization retry reuses the successful graph");
        Expect(builds == 1,
            "Initialization retry does not repeat successful source side effects");
    }

    private static void VerifyFailedBuildCanBeRepairedAndRetried()
    {
        var resolver = new KLEPAgentCompositionResolver();
        var identity = new object();
        var repairedComposition = new KLEPAgentComposition(
            guidanceObserver: new AbstainingObserver("observer.repaired"));
        int attempts = 0;
        bool repaired = false;
        var candidate = new KLEPAgentCompositionCandidate(
            "composition.retry",
            identity,
            isActive: true,
            build: () =>
            {
                attempts++;
                if (!repaired)
                {
                    throw new ApplicationException("Not configured yet.");
                }

                return repairedComposition;
            });

        ExpectThrows<ApplicationException>(
            () => resolver.Resolve("retry.runner", new[] { candidate }),
            "A source build failure is surfaced without a partial binding");
        Expect(attempts == 1 && !resolver.HasBoundSource,
            "A failed source call is not cached");

        repaired = true;
        KLEPAgentComposition second = resolver.Resolve(
            "retry.runner",
            new[] { candidate });
        Expect(ReferenceEquals(second, repairedComposition),
            "A repaired source can supply the composition on retry");
        Expect(attempts == 2 && resolver.HasBoundSource,
            "Only the successful retry becomes cached");

        resolver.Resolve("retry.runner", new[] { candidate });
        Expect(attempts == 2,
            "Later retries reuse the repaired successful graph");

        var nullResolver = new KLEPAgentCompositionResolver();
        int nullAttempts = 0;
        var nullCandidate = new KLEPAgentCompositionCandidate(
            "composition.null-retry",
            new object(),
            isActive: true,
            build: () =>
            {
                nullAttempts++;
                return nullAttempts == 1
                    ? null
                    : new KLEPAgentComposition();
            });
        ExpectThrows<InvalidOperationException>(
            () => nullResolver.Resolve(
                "null.runner",
                new[] { nullCandidate }),
            "A null source result fails without becoming cached");
        nullResolver.Resolve("null.runner", new[] { nullCandidate });
        Expect(nullAttempts == 2 && nullResolver.HasBoundSource,
            "A null result remains retryable after repair");
    }

    private static void VerifyMultipleInactiveAndConflictingSourcesFailClosed()
    {
        int builds = 0;
        var multipleResolver = new KLEPAgentCompositionResolver();
        var sourceB = Candidate("composition.b", new object(), true, () =>
        {
            builds++;
            return new KLEPAgentComposition();
        });
        var sourceA = Candidate("composition.a", new object(), true, () =>
        {
            builds++;
            return new KLEPAgentComposition();
        });
        InvalidOperationException multiple =
            CaptureThrows<InvalidOperationException>(
                () => multipleResolver.Resolve(
                    "multiple.runner",
                    new[] { sourceB, sourceA }),
                "Two owned sources are rejected before either builds");
        Expect(builds == 0,
            "Duplicate-source rejection has no builder side effects");
        Expect(multiple.Message.IndexOf(
                "composition.a",
                StringComparison.Ordinal) <
               multiple.Message.IndexOf(
                "composition.b",
                StringComparison.Ordinal),
            "Duplicate-source diagnostics use deterministic ordinal order");

        var inactiveResolver = new KLEPAgentCompositionResolver();
        var inactive = Candidate(
            "composition.inactive",
            new object(),
            false,
            () =>
            {
                builds++;
                return new KLEPAgentComposition();
            });
        ExpectThrows<InvalidOperationException>(
            () => inactiveResolver.Resolve(
                "inactive.runner",
                new[] { inactive }),
            "An inactive source is rejected");
        Expect(builds == 0,
            "An inactive source is rejected before its builder runs");

        var conflictResolver = new KLEPAgentCompositionResolver();
        conflictResolver.Configure(new KLEPAgentComposition());
        ExpectThrows<InvalidOperationException>(
            () => conflictResolver.Resolve(
                "conflict.runner",
                new[]
                {
                    Candidate(
                        "composition.conflict",
                        new object(),
                        true,
                        () =>
                        {
                            builds++;
                            return new KLEPAgentComposition();
                        })
                }),
            "Programmatic and discovered composition paths conflict");
        Expect(builds == 0,
            "A conflicting source is rejected before its builder runs");
    }

    private static void VerifySuccessfulSourceCannotDisappearRenameOrChange()
    {
        object identity = new object();

        var missingResolver = BuildBoundResolver(identity, "composition.bound");
        ExpectThrows<InvalidOperationException>(
            () => missingResolver.Resolve(
                "missing.runner",
                Array.Empty<KLEPAgentCompositionCandidate>()),
            "A successful source cannot disappear on retry");

        var renameResolver = BuildBoundResolver(identity, "composition.bound");
        ExpectThrows<InvalidOperationException>(
            () => renameResolver.Resolve(
                "renamed.runner",
                new[]
                {
                    Candidate(
                        "composition.renamed",
                        identity,
                        true,
                        () => new KLEPAgentComposition())
                }),
            "A successful source cannot rename itself on retry");

        var replacedResolver = BuildBoundResolver(identity, "composition.bound");
        ExpectThrows<InvalidOperationException>(
            () => replacedResolver.Resolve(
                "replaced.runner",
                new[]
                {
                    Candidate(
                        "composition.bound",
                        new object(),
                        true,
                        () => new KLEPAgentComposition())
                }),
            "A successful source cannot be replaced by a different component");
    }

    private static void VerifyNeutralZombieCompositionCannotChangeSelection()
    {
        var cognition = KLEPZombieNeutralCognition.Create(
            "memory.test-neutral",
            "observer.test-neutral",
            "Valence",
            "Activation");
        KLEPAgentTickTrace baseline = RunTiedSelection(null);
        KLEPAgentTickTrace attached = RunTiedSelection(cognition.Observer);

        Expect(attached.WasObserverConsulted,
            "The neutral demo Observer is reached through the Agent seam");
        Expect(attached.PreparedGuidanceAdvice == null,
            "The neutral demo Observer returns no polish advice");
        Expect(cognition.Observer.LastTrace != null &&
               cognition.Observer.LastTrace.SelectedExecutableId == null,
            "The neutral demo Observer selects no direction");
        Expect(cognition.Observer.LastTrace.Targets.Count == 2,
            "The neutral demo Observer inspects only the two eligible actions");
        Expect(cognition.Observer.LastTrace.Targets[0].Evidence.Count == 0 &&
               cognition.Observer.LastTrace.Targets[1].Evidence.Count == 0,
            "Neutral Memory and Emotion policies publish no values");
        Expect(attached.Decision.SelectedExecutableId ==
               baseline.Decision.SelectedExecutableId,
            "Attaching neutral cognition leaves deterministic local selection unchanged");
        Expect(cognition.Emotion.Tick == 0 && cognition.Memory.CurrentTick == 0,
            "Agent observation does not fabricate Emotion or Memory experiences");
    }

    private static KLEPAgentTickTrace RunTiedSelection(
        IKLEPGuidanceObserver observer)
    {
        var neuron = new KLEPNeuron(
            observer == null ? "neutral.baseline" : "neutral.attached");
        neuron.RegisterExecutable(new ProbeExecutable("action.a"));
        neuron.RegisterExecutable(new ProbeExecutable("action.b"));
        return new KLEPAgent(
            neuron,
            KLEPAgentConfiguration.Default,
            observer).Tick();
    }

    private static KLEPAgentCompositionResolver BuildBoundResolver(
        object identity,
        string stableId)
    {
        var resolver = new KLEPAgentCompositionResolver();
        resolver.Resolve(
            "bound.runner",
            new[]
            {
                Candidate(
                    stableId,
                    identity,
                    true,
                    () => new KLEPAgentComposition())
            });
        return resolver;
    }

    private static KLEPAgentCompositionCandidate Candidate(
        string stableId,
        object identity,
        bool active,
        Func<KLEPAgentComposition> build)
    {
        return new KLEPAgentCompositionCandidate(
            stableId,
            identity,
            active,
            build);
    }

    private static void Expect(bool condition, string message)
    {
        assertions++;
        if (!condition)
        {
            throw new InvalidOperationException("Assertion failed: " + message);
        }
    }

    private static void ExpectThrows<TException>(Action action, string message)
        where TException : Exception
    {
        CaptureThrows<TException>(action, message);
    }

    private static TException CaptureThrows<TException>(
        Action action,
        string message)
        where TException : Exception
    {
        assertions++;
        try
        {
            action();
        }
        catch (TException exception)
        {
            return exception;
        }

        throw new InvalidOperationException("Assertion failed: " + message);
    }

    private sealed class AbstainingObserver : IKLEPGuidanceObserver
    {
        internal AbstainingObserver(string stableId)
        {
            StableId = stableId;
        }

        public string StableId { get; }
        public string Version => "1";

        public KLEPGuidanceAdvice Observe(KLEPAgentGuidanceContext context)
        {
            return null;
        }
    }

    private sealed class ProbeExecutable : KLEPExecutableBase
    {
        internal ProbeExecutable(string stableId)
            : base(new KLEPExecutableDefinition(
                stableId,
                stableId,
                KLEPExecutableKind.Action,
                baseAttractiveness: 1f))
        {
        }

        protected override KLEPExecutableTickStatus OnTick(
            KLEPExecutionContext context)
        {
            return KLEPExecutableTickStatus.Succeeded;
        }
    }
}
