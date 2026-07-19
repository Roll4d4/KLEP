using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Roll4d4.Klep.Core;
using Roll4d4.Klep.Emotion;
using Roll4d4.Klep.Ethics;
using Roll4d4.Klep.Memory;
using Roll4d4.Klep.Observer;
using UnityEngine;

namespace Roll4d4.Klep.Unity.Diagnostics
{
    /// <summary>
    /// One explicitly published value with its own native clock. Sequence is
    /// capture order only and never claims that different subsystem Ticks are
    /// globally simultaneous.
    /// </summary>
    public sealed class KLEPObservatoryPublication<T>
        where T : class
    {
        internal KLEPObservatoryPublication(
            long captureSequence,
            string nativeClock,
            long nativeTick,
            T value)
        {
            CaptureSequence = captureSequence;
            NativeClock = RequireText(nativeClock, nameof(nativeClock));
            if (nativeTick < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(nativeTick));
            }

            NativeTick = nativeTick;
            Value = value ?? throw new ArgumentNullException(nameof(value));
        }

        public long CaptureSequence { get; }
        public string NativeClock { get; }
        public long NativeTick { get; }
        public T Value { get; }

        private static string RequireText(string value, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "A publication requires a non-empty native clock name.",
                    parameterName);
            }

            return value;
        }
    }

    public sealed class KLEPObservatoryField
    {
        public KLEPObservatoryField(string name, string value)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException(
                    "An evidence field requires a non-empty name.",
                    nameof(name));
            }

            Name = name;
            Value = value ?? string.Empty;
        }

        public string Name { get; }
        public string Value { get; }
    }

    /// <summary>
    /// Optional project-owned diagnostic evidence for behavior-specific world
    /// values that do not belong to the symbolic Core trace.
    /// </summary>
    public sealed class KLEPObservatoryEvidence
    {
        private readonly ReadOnlyCollection<KLEPObservatoryField> fields;

        public KLEPObservatoryEvidence(
            string domain,
            string sourceId,
            string summary,
            IEnumerable<KLEPObservatoryField> fields = null)
        {
            Domain = RequireText(domain, nameof(domain));
            SourceId = RequireText(sourceId, nameof(sourceId));
            Summary = summary ?? string.Empty;
            var copy = new List<KLEPObservatoryField>();
            if (fields != null)
            {
                foreach (KLEPObservatoryField field in fields)
                {
                    copy.Add(field ?? throw new ArgumentException(
                        "Diagnostic evidence cannot contain null fields.",
                        nameof(fields)));
                }
            }

            this.fields = new ReadOnlyCollection<KLEPObservatoryField>(copy);
        }

        public string Domain { get; }
        public string SourceId { get; }
        public string Summary { get; }
        public IReadOnlyList<KLEPObservatoryField> Fields => fields;

        private static string RequireText(string value, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "Diagnostic evidence requires a non-empty identity.",
                    parameterName);
            }

            return value;
        }
    }

    /// <summary>
    /// Outward-only attachment point for systems that are intentionally not
    /// owned by KLEP Core or the base Unity runner. It never ticks, evaluates,
    /// recalls, exchanges, selects, or mutates any attached system.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KLEPObservatoryProbe : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("The Unity runner whose evidence this probe groups.")]
        private KLEPNeuronRunner runner;

        [SerializeField]
        [Range(1, 1024)]
        [Tooltip("Maximum retained publications in each optional evidence stream.")]
        private int publicationCapacity = 128;

        private readonly KLEPObservatoryBoundedHistory<
            KLEPObservatoryPublication<KLEPMemoryEthicsRecord>> ethics =
            new KLEPObservatoryBoundedHistory<
                KLEPObservatoryPublication<KLEPMemoryEthicsRecord>>();
        private readonly KLEPObservatoryBoundedHistory<
            KLEPObservatoryPublication<KLEPKeyExchangeResult>> exchanges =
            new KLEPObservatoryBoundedHistory<
                KLEPObservatoryPublication<KLEPKeyExchangeResult>>();
        private readonly KLEPObservatoryBoundedHistory<
            KLEPObservatoryPublication<KLEPKeyRequest>> requests =
            new KLEPObservatoryBoundedHistory<
                KLEPObservatoryPublication<KLEPKeyRequest>>();
        private readonly KLEPObservatoryBoundedHistory<
            KLEPObservatoryPublication<KLEPMemoryRecallResult>> recalls =
            new KLEPObservatoryBoundedHistory<
                KLEPObservatoryPublication<KLEPMemoryRecallResult>>();
        private readonly KLEPObservatoryBoundedHistory<
            KLEPObservatoryPublication<KLEPObservatoryEvidence>> evidence =
            new KLEPObservatoryBoundedHistory<
                KLEPObservatoryPublication<KLEPObservatoryEvidence>>();

        private KLEPEmotion emotion;
        private KLEPMemory memory;
        private KLEPObserver observer;
        private long nextCaptureSequence;

        public KLEPNeuronRunner Runner => runner;
        public int PublicationCapacity => publicationCapacity;
        public KLEPEmotion Emotion => emotion;
        public KLEPMemory Memory => memory;
        public KLEPObserver Observer
        {
            get
            {
                if (observer != null)
                {
                    return observer;
                }

                return runner != null && runner.Agent != null
                    ? runner.Agent.GuidanceObserver as KLEPObserver
                    : null;
            }
        }

        public void ConfigureRunner(KLEPNeuronRunner value)
        {
            runner = value ?? throw new ArgumentNullException(nameof(value));
        }

        public void AttachEmotion(KLEPEmotion value)
        {
            emotion = value;
        }

        public void AttachMemory(KLEPMemory value)
        {
            memory = value;
        }

        public void AttachObserver(KLEPObserver value)
        {
            observer = value;
        }

        public void PublishEthics<TContext>(
            KLEPEthicsEvaluation<TContext> evaluation)
        {
            if (evaluation == null)
            {
                throw new ArgumentNullException(nameof(evaluation));
            }

            Append(
                ethics,
                "EthicsEvaluationTick",
                evaluation.EvaluationTick,
                KLEPMemoryEthicsRecord.Capture(evaluation));
        }

        public void PublishKeyExchange(
            KLEPKeyExchangeResult result,
            string nativeClock,
            long nativeTick)
        {
            Append(exchanges, nativeClock, nativeTick, result);
        }

        public void PublishKeyRequest(
            KLEPKeyRequest request,
            string nativeClock,
            long nativeTick)
        {
            Append(requests, nativeClock, nativeTick, request);
        }

        public void PublishMemoryRecall(KLEPMemoryRecallResult result)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            Append(recalls, "MemoryTick", result.Tick, result);
        }

        public void PublishEvidence(
            KLEPObservatoryEvidence value,
            string nativeClock,
            long nativeTick)
        {
            Append(evidence, nativeClock, nativeTick, value);
        }

        public IReadOnlyList<KLEPObservatoryPublication<KLEPMemoryEthicsRecord>>
            GetEthicsSnapshot() => ethics.GetSnapshot();

        public IReadOnlyList<KLEPObservatoryPublication<KLEPKeyExchangeResult>>
            GetExchangeSnapshot() => exchanges.GetSnapshot();

        public IReadOnlyList<KLEPObservatoryPublication<KLEPKeyRequest>>
            GetRequestSnapshot() => requests.GetSnapshot();

        public IReadOnlyList<KLEPObservatoryPublication<KLEPMemoryRecallResult>>
            GetRecallSnapshot() => recalls.GetSnapshot();

        public IReadOnlyList<KLEPObservatoryPublication<KLEPObservatoryEvidence>>
            GetEvidenceSnapshot() => evidence.GetSnapshot();

        private void Reset()
        {
            runner = GetComponent<KLEPNeuronRunner>();
        }

        private void Awake()
        {
            if (runner == null)
            {
                runner = GetComponent<KLEPNeuronRunner>();
            }
        }

        private void Append<T>(
            KLEPObservatoryBoundedHistory<KLEPObservatoryPublication<T>> destination,
            string nativeClock,
            long nativeTick,
            T value)
            where T : class
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            if (nextCaptureSequence == long.MaxValue)
            {
                throw new InvalidOperationException(
                    "The Observatory publication sequence is exhausted.");
            }

            nextCaptureSequence++;
            int capacity = Mathf.Clamp(publicationCapacity, 1, 1024);
            destination.Append(new KLEPObservatoryPublication<T>(
                nextCaptureSequence,
                nativeClock,
                nativeTick,
                value),
                capacity);
        }
    }
}
