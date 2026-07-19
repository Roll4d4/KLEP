using System;
using System.Collections.Generic;
using Roll4d4.Klep.Core;
using Roll4d4.Klep.Emotion;
using Roll4d4.Klep.Memory;
using Roll4d4.Klep.Observer;
using Roll4d4.Klep.Unity.Diagnostics;
using UnityEditor;
using UnityEngine;

namespace Roll4d4.Klep.Unity.Editor
{
    public sealed partial class KLEPObservatoryWindow
    {
        private void DrawObserverTab()
        {
            BeginSection(
                "Observer",
                "Eligible-only holistic direction. Advice is prepared from one completed Core cycle and offered once to the following cycle.");

            KLEPObserver observer = selectedProbe == null
                ? null
                : selectedProbe.Observer;
            if (observer == null)
            {
                Warning(
                    "No KLEP Observer is attached to the selected probe or runner Agent. This means Observer evidence is unavailable; it does not prove that no project-owned higher reasoning exists elsewhere.");
            }
            else
            {
                Pair("Stable ID", observer.StableId);
                Pair("Version", observer.Version);
                Pair("Evidence sources", observer.EvidenceSources.Count);
                Pair("Polish amount", FormatFloat(observer.Configuration.PolishAmount));
                Pair(
                    "Minimum direction value",
                    FormatFloat(observer.Configuration.MinimumDirectionValue));

                for (int index = 0; index < observer.EvidenceSources.Count; index++)
                {
                    IKLEPObserverEvidenceSource source = observer.EvidenceSources[index];
                    if (!Matches(source.StableId, source.Version, "observer evidence"))
                    {
                        continue;
                    }

                    EditorGUI.indentLevel++;
                    Pair($"Source {index + 1}", $"{source.StableId} @ {source.Version}");
                    EditorGUI.indentLevel--;
                }
            }

            EndSection();

            BeginSection(
                "Selected Agent cycle",
                "CoreCycle is the Neuron's native clock. Prepared advice belongs to this completed cycle but cannot affect it retroactively.");
            if (selectedTrace == null)
            {
                Info("No completed Agent trace is selected.");
            }
            else
            {
                Pair("CoreCycle", selectedTrace.Decision.CycleIndex);
                Pair("Observer consulted", selectedTrace.WasObserverConsulted);
                Pair("Needs guidance", selectedTrace.NeedsGuidance);
                Pair("Confidence", FormatFloat(selectedTrace.Confidence));
                DrawCognitionGuidanceRequest(selectedTrace.GuidanceRequest);
                DrawCognitionAdvice(
                    "Prepared for following CoreCycle",
                    selectedTrace.PreparedGuidanceAdvice);
                DrawCognitionAdviceApplication(selectedTrace.Decision.GuidanceAdvice);
            }

            EndSection();

            BeginSection(
                "Last Observer evaluation",
                "This is the Observer object's last native evaluation trace, which may not be the selected Agent cycle.");
            if (observer == null || observer.LastTrace == null)
            {
                Info("The selected Observer has no published evaluation trace.");
            }
            else
            {
                DrawCognitionObserverTrace(observer.LastTrace);
            }

            EndSection();
        }

        private void DrawEmotionTab()
        {
            BeginSection(
                "Emotion state",
                "EmotionTick is native to the attached Emotion body. It is not asserted to be simultaneous with CoreCycle, MemoryTick, or EthicsEvaluationTick.");

            KLEPEmotion emotion = selectedProbe == null
                ? null
                : selectedProbe.Emotion;
            if (emotion == null)
            {
                Warning(
                    "No KLEP Emotion body is attached to the selected probe. The Observatory will not infer an emotional state from Agent or Core values.");
                EndSection();
                return;
            }

            KLEPEmotionConfiguration configuration = emotion.Configuration;
            IReadOnlyList<KLEPEmotionSnapshot> history = emotion.GetSnapshotHistory();
            Pair("EmotionTick", emotion.Tick);
            Pair("Axis X", configuration.AxisXName);
            Pair("Axis Y", configuration.AxisYName);
            Pair("Position", DrawCognitionVectorText(emotion.Position));
            Pair("Velocity", DrawCognitionVectorText(emotion.Velocity));
            Pair("Unchanged position ticks", emotion.UnchangedPositionTickCount);
            Pair("Friction per tick", FormatFloat(configuration.FrictionPerTick));
            Pair("Maximum speed", FormatFloat(configuration.MaximumSpeed));
            Pair("Retained snapshots", $"{history.Count} / {configuration.SnapshotCapacity}");

            Rect graph = GUILayoutUtility.GetRect(
                180f,
                240f,
                GUILayout.ExpandWidth(true));
            DrawVectorGraph(graph, emotion.Position, history);
            DrawHorizontalBar(
                emotion.Position.X,
                1f,
                new Color(0.34f, 0.66f, 1f),
                $"{configuration.AxisXName}: {FormatFloat(emotion.Position.X)}",
                signed: true);
            DrawHorizontalBar(
                emotion.Position.Y,
                1f,
                new Color(0.92f, 0.48f, 0.68f),
                $"{configuration.AxisYName}: {FormatFloat(emotion.Position.Y)}",
                signed: true);
            EndSection();

            BeginSection(
                "Latest Emotion snapshot",
                "Influences are evaluated inputs with explicit source and internal/external cause provenance.");
            KLEPEmotionSnapshot latest = emotion.LastSnapshot;
            if (latest == null)
            {
                Info("The Emotion body is attached but has not advanced, so no snapshot exists.");
            }
            else
            {
                Pair("EmotionTick", latest.Tick);
                Pair("Position before", DrawCognitionVectorText(latest.PositionBefore));
                Pair("Position after", DrawCognitionVectorText(latest.Position));
                Pair("Velocity before", DrawCognitionVectorText(latest.VelocityBefore));
                Pair("Integrated velocity", DrawCognitionVectorText(latest.IntegratedVelocity));
                Pair("Carried velocity", DrawCognitionVectorText(latest.Velocity));
                Pair("Net influence", DrawCognitionVectorText(latest.NetInfluence));
                Pair("Moved", latest.DidMove);
                Pair("At rest", latest.IsAtRest);
                Pair("Influence count", latest.Influences.Count);

                for (int index = 0; index < latest.Influences.Count; index++)
                {
                    KLEPEmotionInfluence influence = latest.Influences[index];
                    if (!Matches(
                            influence.SourceId,
                            influence.Origin.ToString(),
                            "emotion influence"))
                    {
                        continue;
                    }

                    EditorGUI.indentLevel++;
                    Pair(
                        $"Influence {index + 1}",
                        $"{influence.SourceId} [{influence.Origin}] {DrawCognitionVectorText(influence.Impulse)}");
                    EditorGUI.indentLevel--;
                }
            }

            EndSection();

            BeginSection(
                "Retained Emotion history",
                "Each entry keeps its own EmotionTick; history retention is bounded by the Emotion configuration.");
            if (history.Count == 0)
            {
                Info("No Emotion snapshots are retained.");
            }
            else
            {
                for (int index = history.Count - 1; index >= 0; index--)
                {
                    KLEPEmotionSnapshot item = history[index];
                    if (!Matches(
                            item.Tick.ToString(),
                            item.DidMove.ToString(),
                            "emotion history"))
                    {
                        continue;
                    }

                    Pair(
                        $"EmotionTick {item.Tick}",
                        $"position {DrawCognitionVectorText(item.Position)}, velocity {DrawCognitionVectorText(item.Velocity)}, influences {item.Influences.Count}");
                }
            }

            EndSection();
        }

        private void DrawEthicsTab()
        {
            BeginSection(
                "Published Ethics evaluations",
                "The probe does not own or tick an Ethics evaluator. It displays only immutable evaluations explicitly published by project code.");

            if (selectedProbe == null)
            {
                Warning("No Observatory probe is selected, so no Ethics publication stream is attached.");
                EndSection();
                return;
            }

            IReadOnlyList<KLEPObservatoryPublication<KLEPMemoryEthicsRecord>>
                publications = selectedProbe.GetEthicsSnapshot();
            Pair("Published evaluations", publications.Count);
            Pair("Probe stream capacity", selectedProbe.PublicationCapacity);
            if (publications.Count == 0)
            {
                Info(
                    "No Ethics evaluation has been published. This is 'unpublished', not evidence that no Ethics system exists or that no judgment occurred.");
            }

            EndSection();

            for (int index = publications.Count - 1; index >= 0; index--)
            {
                KLEPObservatoryPublication<KLEPMemoryEthicsRecord> publication =
                    publications[index];
                KLEPMemoryEthicsRecord record = publication.Value;
                if (!EthicsRecordMatches(record))
                {
                    continue;
                }

                BeginSection(
                    $"Ethics: {record.EvaluationId}",
                    "Publication capture order does not synchronize this evaluation with other subsystem clocks.");
                DrawPublicationClock(publication);
                Pair("EthicsEvaluationTick", record.EvaluationTick);
                Pair("Evaluator", $"{record.EvaluatorId} @ {record.EvaluatorVersion}");
                Pair("Cause origin", record.CauseOrigin);
                Pair(
                    "Context",
                    $"{record.ContextId} ({record.ContextSchemaId} @ {record.ContextSchemaVersion})");
                Pair("Axes", $"{record.AxisXName} / {record.AxisYName}");
                Pair("Raw judgment", $"({FormatFloat(record.RawX)}, {FormatFloat(record.RawY)})");
                Pair("Clamped", record.WasClamped);
                Pair("Published impulse", DrawCognitionVectorText(record.Impulse));
                Pair("Trace entries", record.Trace.Count);

                DrawHorizontalBar(
                    record.Impulse.X,
                    1f,
                    new Color(0.45f, 0.78f, 0.55f),
                    $"{record.AxisXName}: {FormatFloat(record.Impulse.X)}",
                    signed: true);
                DrawHorizontalBar(
                    record.Impulse.Y,
                    1f,
                    new Color(0.95f, 0.68f, 0.28f),
                    $"{record.AxisYName}: {FormatFloat(record.Impulse.Y)}",
                    signed: true);

                for (int traceIndex = 0; traceIndex < record.Trace.Count; traceIndex++)
                {
                    KLEPMemoryEthicsTraceRecord entry = record.Trace[traceIndex];
                    if (!Matches(
                            entry.SourceId,
                            entry.ReasonCode,
                            DrawCognitionJoin(entry.EvidenceIds),
                            "ethics trace"))
                    {
                        continue;
                    }

                    EditorGUI.indentLevel++;
                    Pair($"Rule {traceIndex + 1}", entry.SourceId);
                    Pair("Applied", entry.Applied);
                    Pair("Weight", FormatFloat(entry.Weight));
                    Pair("Proposed impulse", DrawCognitionVectorText(entry.ProposedImpulse));
                    Pair(
                        "Weighted contribution",
                        $"({FormatFloat(entry.ContributionX)}, {FormatFloat(entry.ContributionY)})");
                    Pair("Reason", entry.ReasonCode);
                    Pair("Evidence IDs", DrawCognitionJoin(entry.EvidenceIds));
                    EditorGUI.indentLevel--;
                }

                EndSection();
            }
        }

        private void DrawMemoryTab()
        {
            KLEPMemory memory = selectedProbe == null
                ? null
                : selectedProbe.Memory;
            BeginSection(
                "Memory state",
                "MemoryTick is native to the attached episodic Memory. Recall is pure and may be published independently of Memory advancement.");

            if (memory == null)
            {
                Warning(
                    "No KLEP Memory is attached to the selected probe. Published recall results may still appear below, but they are not assumed to come from a currently attached Memory object.");
            }
            else
            {
                KLEPMemorySnapshot snapshot = memory.Snapshot;
                Pair("Owner", memory.OwnerId);
                Pair("MemoryTick", memory.CurrentTick);
                Pair("Clusters", snapshot.Clusters.Count);
                Pair("Working clusters", snapshot.WorkingClusterCount);
                Pair("Archived clusters", snapshot.ArchivedClusterCount);
                Pair("Latest transitions", snapshot.Transitions.Count);
                Pair("Retained snapshots", memory.GetSnapshotHistory().Count);
                Pair("Working capacity", memory.Configuration.WorkingCapacity);
                Pair("Archived capacity", memory.Configuration.ArchivedCapacity);
                Pair("Maximum heat", FormatFloat(memory.Configuration.MaximumHeat));
                Pair(
                    "Recall similarity threshold",
                    FormatFloat(memory.Configuration.RecallSimilarityThreshold));
            }

            EndSection();

            if (memory != null)
            {
                DrawCognitionMemoryClusters(memory);
                DrawCognitionMemoryTransitions(memory.Snapshot.Transitions);
            }

            DrawCognitionRecallPublications();
        }

        private void DrawExchangeTab()
        {
            BeginSection(
                "Published Key interactions",
                "Exchange results and Request intents are synchronous Core values. The probe records them only when project code explicitly publishes them with a native clock.");

            if (selectedProbe == null)
            {
                Warning("No Observatory probe is selected, so no exchange publication stream is attached.");
                EndSection();
                return;
            }

            IReadOnlyList<KLEPObservatoryPublication<KLEPKeyExchangeResult>> exchanges =
                selectedProbe.GetExchangeSnapshot();
            IReadOnlyList<KLEPObservatoryPublication<KLEPKeyRequest>> requests =
                selectedProbe.GetRequestSnapshot();
            Pair("Published exchange results", exchanges.Count);
            Pair("Published request intents", requests.Count);
            Pair("Probe stream capacity", selectedProbe.PublicationCapacity);
            if (exchanges.Count == 0 && requests.Count == 0)
            {
                Info(
                    "No Key interaction was published. This is not an audit of every Core call; unpublished operations are intentionally invisible here.");
            }

            EndSection();

            for (int index = exchanges.Count - 1; index >= 0; index--)
            {
                KLEPObservatoryPublication<KLEPKeyExchangeResult> publication =
                    exchanges[index];
                KLEPKeyExchangeResult result = publication.Value;
                if (!ExchangeResultMatches(result))
                {
                    continue;
                }

                BeginSection(
                    $"{result.Kind}: {result.ExchangeId}",
                    result.Succeeded ? "Staging succeeded." : "No successful exchange was staged.");
                DrawPublicationClock(publication);
                Pair("Succeeded", result.Succeeded);
                Pair("Failure", result.Failure);
                Pair("Explanation", result.Explanation);
                Pair("Deliveries", result.Deliveries.Count);

                for (int deliveryIndex = 0;
                     deliveryIndex < result.Deliveries.Count;
                     deliveryIndex++)
                {
                    KLEPKeyExchangeDelivery delivery = result.Deliveries[deliveryIndex];
                    KLEPKeyFact recipientFact = delivery.RecipientFact;
                    EditorGUI.indentLevel++;
                    Pair(
                        $"Delivery {deliveryIndex + 1}",
                        $"{delivery.SourceNeuronId} -> {delivery.RecipientNeuronId}");
                    Pair("Source occurrence", delivery.SourceOccurrenceId);
                    Pair("Recipient occurrence", recipientFact.OccurrenceId);
                    Pair("Key", recipientFact.KeyId);
                    Pair("Scope / lifetime", $"{recipientFact.Scope} / {recipientFact.Lifetime}");
                    Pair("Source ID", recipientFact.SourceId);
                    Pair("Issued / activated", $"{recipientFact.IssuedTick} / {recipientFact.ActivatedTick}");
                    DrawCognitionPayload(recipientFact.Payload);
                    EditorGUI.indentLevel--;
                }

                EndSection();
            }

            for (int index = requests.Count - 1; index >= 0; index--)
            {
                KLEPObservatoryPublication<KLEPKeyRequest> publication = requests[index];
                KLEPKeyRequest request = publication.Value;
                if (!Matches(
                        request.RequestId,
                        request.RequesterId,
                        request.OwnerId,
                        request.KeyId.ToString(),
                        request.RequestedKind.ToString(),
                        "request"))
                {
                    continue;
                }

                BeginSection(
                    $"Request: {request.RequestId}",
                    "A Request is addressed intent only. It grants no authority and transfers no Key by itself.");
                DrawPublicationClock(publication);
                Pair("Requester", request.RequesterId);
                Pair("Owner", request.OwnerId);
                Pair("Key", request.KeyId);
                Pair("Requested operation", request.RequestedKind);
                EndSection();
            }
        }

        private void DrawUnityTab()
        {
            BeginSection(
                "Unity runner",
                "This tab reports adapter and effect-application evidence. Core may have completed even when a later Unity effect sink faulted.");

            if (selectedRunner == null)
            {
                Warning("No KLEP Neuron runner is selected.");
                EndSection();
                return;
            }

            EditorGUILayout.ObjectField(
                "Runner",
                selectedRunner,
                typeof(KLEPNeuronRunner),
                true);
            Pair("Stable ID", selectedRunner.NeuronStableId);
            Pair("Initialized", selectedRunner.IsInitialized);
            Pair("Automatic tick", selectedRunner.AutomaticTick);
            Pair("Runner faulted", selectedRunner.IsFaulted);
            Pair("Diagnostic capacity", selectedRunner.DiagnosticHistoryCapacity);
            Pair("Agent attached", selectedRunner.Agent != null);
            Pair("Neuron attached", selectedRunner.Neuron != null);
            if (selectedRunner.Neuron != null)
            {
                Pair("CoreCycle", selectedRunner.Neuron.CycleIndex);
                Pair("Current Solo", selectedRunner.Neuron.CurrentSoloExecutableId ?? "<patient>");
            }

            if (selectedRunner.LastFault != null)
            {
                Pair("Last fault type", selectedRunner.LastFault.GetType().FullName);
                Pair("Last fault", selectedRunner.LastFault.Message);
            }

            if (selectedProbe == null)
            {
                Info("No Observatory probe is selected; project-owned publication streams are unattached.");
            }
            else
            {
                EditorGUILayout.ObjectField(
                    "Probe",
                    selectedProbe,
                    typeof(KLEPObservatoryProbe),
                    true);
                Pair("Probe stream capacity", selectedProbe.PublicationCapacity);
                Pair("Probe runner matches", selectedProbe.Runner == selectedRunner);
                if (selectedProbe.Runner != null && selectedProbe.Runner != selectedRunner)
                {
                    Warning(
                        "The selected probe is configured for a different runner. Publication clocks and evidence below must not be attributed to this runner.");
                }
            }

            EndSection();

            DrawCognitionUnityBindings(selectedRunner.GetBindingSnapshot());
            DrawCognitionUnityTraceHistory(selectedRunner.GetRecentTraceSnapshot());
            DrawCognitionUnityEvidence();
        }

        private void DrawCognitionGuidanceRequest(KLEPGuidanceRequest request)
        {
            if (request == null)
            {
                Info("No guidance request was emitted by this selected Agent cycle.");
                return;
            }

            EditorGUI.indentLevel++;
            Pair("Request CoreCycle", request.CycleIndex);
            Pair("Reason", request.Reason);
            Pair("New environment", request.IsNewEnvironment);
            Pair("Request confidence", FormatFloat(request.Confidence));
            Pair("Request threshold", FormatFloat(request.Threshold));
            Pair("Environment", request.Environment.CanonicalId);
            Pair("Eligible roots", DrawCognitionJoin(request.EligibleExecutableIds));
            EditorGUI.indentLevel--;
        }

        private void DrawCognitionAdvice(string label, KLEPGuidanceAdvice advice)
        {
            if (advice == null)
            {
                Info($"{label}: none.");
                return;
            }

            EditorGUI.indentLevel++;
            Pair(label, advice.TargetExecutableId);
            Pair("Observer", $"{advice.ObserverStableId} @ {advice.ObserverVersion}");
            Pair("Origin request CoreCycle", advice.RequestCycleIndex);
            Pair("Environment", advice.Environment.CanonicalId);
            Pair("Polished Locks", DrawCognitionJoin(advice.PolishedLockIds));
            Pair("Score delta", FormatFloat(advice.ScoreDelta));
            EditorGUI.indentLevel--;
        }

        private void DrawCognitionAdviceApplication(
            KLEPGuidanceAdviceApplicationTrace application)
        {
            if (application == null)
            {
                Info("No one-use Observer advice was offered to this Core cycle.");
                return;
            }

            EditorGUI.indentLevel++;
            Pair("Offered advice", application.Advice.TargetExecutableId);
            Pair("Application result", application.Kind);
            Pair("Observed environment", application.ObservedEnvironment.CanonicalId);
            Pair(
                "Authored score",
                application.AuthoredScore.HasValue
                    ? FormatFloat(application.AuthoredScore.Value)
                    : "<not scored>");
            Pair(
                "Effective score",
                application.EffectiveScore.HasValue
                    ? FormatFloat(application.EffectiveScore.Value)
                    : "<not applied>");
            EditorGUI.indentLevel--;
        }

        private void DrawCognitionObserverTrace(KLEPObserverTrace trace)
        {
            Pair("Observer", $"{trace.ObserverStableId} @ {trace.ObserverVersion}");
            Pair("Request CoreCycle", trace.Request.CycleIndex);
            Pair("Provided direction", trace.ProvidedDirection);
            Pair("Selected direction", trace.SelectedExecutableId ?? "<abstained>");
            Pair("Abstention", trace.AbstentionReason);
            Pair("Eligible targets evaluated", trace.Targets.Count);

            for (int targetIndex = 0; targetIndex < trace.Targets.Count; targetIndex++)
            {
                KLEPObserverTargetTrace target = trace.Targets[targetIndex];
                if (!ObserverTargetMatches(target))
                {
                    continue;
                }

                EditorGUI.indentLevel++;
                Pair(
                    $"Target {targetIndex + 1}",
                    $"{target.ExecutableStableId} [{target.Kind}]");
                Pair("Holistic value", FormatFloat(target.HolisticValue));
                Pair("Evidence count", target.Evidence.Count);
                for (int evidenceIndex = 0;
                     evidenceIndex < target.Evidence.Count;
                     evidenceIndex++)
                {
                    KLEPObserverEvidenceTrace evidence = target.Evidence[evidenceIndex];
                    if (!Matches(
                            evidence.SourceId,
                            evidence.SourceVersion,
                            evidence.Explanation,
                            FormatFloat(evidence.Value),
                            "observer evidence"))
                    {
                        continue;
                    }

                    EditorGUI.indentLevel++;
                    Pair(
                        $"Evidence {evidenceIndex + 1}",
                        $"{evidence.SourceId} @ {evidence.SourceVersion}: {FormatFloat(evidence.Value)}");
                    if (!string.IsNullOrEmpty(evidence.Explanation))
                    {
                        Pair("Explanation", evidence.Explanation);
                    }

                    EditorGUI.indentLevel--;
                }

                EditorGUI.indentLevel--;
            }

            DrawCognitionAdvice("Observer advice", trace.Advice);
        }

        private void DrawCognitionMemoryClusters(KLEPMemory memory)
        {
            IReadOnlyList<KLEPMemoryClusterSnapshot> clusters = memory.Snapshot.Clusters;
            BeginSection(
                "Memory clusters",
                "Heat, archive state, outcome counts, phase cells, and retained episodes are snapshot evidence at the current MemoryTick.");
            if (clusters.Count == 0)
            {
                Info("The attached Memory currently contains no clusters.");
            }

            for (int index = 0; index < clusters.Count; index++)
            {
                KLEPMemoryClusterSnapshot cluster = clusters[index];
                if (!MemoryClusterMatches(cluster))
                {
                    continue;
                }

                EditorGUI.indentLevel++;
                Pair($"Cluster {index + 1}", cluster.ClusterId);
                Pair("Action", cluster.ActionStableId);
                Pair(
                    "State",
                    cluster.IsWorking
                        ? "Working"
                        : cluster.IsArchived ? "Archived" : "Unretained");
                Pair("Indelible", cluster.IsIndelible);
                Pair("Heat", FormatFloat(cluster.Heat));
                DrawHorizontalBar(
                    cluster.Heat,
                    memory.Configuration.MaximumHeat,
                    cluster.IsArchived
                        ? new Color(0.64f, 0.52f, 0.88f)
                        : new Color(0.30f, 0.72f, 0.78f),
                    $"Heat {FormatFloat(cluster.Heat)} / {FormatFloat(memory.Configuration.MaximumHeat)}");
                Pair("Encounters", cluster.EncounterCount);
                Pair("First / last MemoryTick", $"{cluster.FirstEncounterTick} / {cluster.LastEncounterTick}");
                Pair(
                    "Outcomes S/F/C/Fault",
                    $"{cluster.SucceededCount} / {cluster.FailedCount} / {cluster.CancelledCount} / {cluster.FaultedCount}");
                Pair("Trauma count", cluster.TraumaCount);
                Pair("Peak emotional swing", FormatFloat(cluster.PeakEmotionalSwing));
                Pair("Core phase cells", DrawCognitionJoinCells(cluster.CorePhaseKeyCells));
                Pair("Projector frequencies", cluster.PhaseKeyFrequencies.Count);
                for (int frequencyIndex = 0;
                     frequencyIndex < cluster.PhaseKeyFrequencies.Count;
                     frequencyIndex++)
                {
                    KLEPMemoryPhaseKeyFrequency frequency =
                        cluster.PhaseKeyFrequencies[frequencyIndex];
                    Pair(
                        $"  {frequency.Cell}",
                        $"{frequency.HitCount} / {frequency.EncounterCount} = " +
                        FormatFloat(frequency.Frequency));
                }

                if (cluster.HasProducedEmotion)
                {
                    Pair("Emotional consequences", cluster.ProducedEmotionCount);
                    Pair(
                        "Average produced Emotion",
                        DrawCognitionVectorText(cluster.AverageProducedEmotion));
                    Pair(
                        "Most recent produced Emotion",
                        DrawCognitionVectorText(cluster.MostRecentProducedEmotion));
                    Pair(
                        "Average produced velocity",
                        DrawCognitionVectorText(cluster.AverageProducedVelocity));
                    Pair(
                        "Most recent produced velocity",
                        DrawCognitionVectorText(cluster.MostRecentProducedVelocity));
                    Pair("Average produced speed", FormatFloat(cluster.AverageProducedSpeed));
                }

                DrawCognitionMemoryEpisodeList(
                    "Recent episodes",
                    cluster.RecentEpisodes);
                DrawCognitionMemoryEpisodeList(
                    "Memorable episodes",
                    cluster.MemorableEpisodes);

                EditorGUI.indentLevel--;
            }

            EndSection();
        }

        private void DrawCognitionMemoryTransitions(
            IReadOnlyList<KLEPMemoryTransition> transitions)
        {
            BeginSection(
                "Latest Memory transitions",
                "These transitions belong to the current Memory snapshot only, not the complete lifetime history.");
            if (transitions.Count == 0)
            {
                Info("No transitions were recorded on the current MemoryTick.");
            }

            for (int index = 0; index < transitions.Count; index++)
            {
                KLEPMemoryTransition transition = transitions[index];
                if (!Matches(
                        transition.Kind.ToString(),
                        transition.ClusterId,
                        transition.ExperienceId,
                        transition.ReasonCode,
                        "memory transition"))
                {
                    continue;
                }

                EditorGUI.indentLevel++;
                Pair(
                    $"Transition {index + 1}",
                    $"{transition.Kind} @ MemoryTick {transition.Tick}");
                Pair("Cluster", transition.ClusterId);
                Pair("Experience", transition.ExperienceId);
                Pair(
                    "Heat",
                    $"{FormatFloat(transition.HeatBefore)} -> {FormatFloat(transition.HeatAfter)}");
                Pair("Freshness", FormatFloat(transition.FreshnessHeat));
                Pair("Repetition", FormatFloat(transition.RepetitionHeat));
                Pair("Emotional salience", FormatFloat(transition.EmotionalSalience));
                Pair("Cooling", FormatFloat(transition.Cooling));
                Pair("Reason", transition.ReasonCode);
                EditorGUI.indentLevel--;
            }

            EndSection();
        }

        private void DrawCognitionMemoryEpisodeList(
            string label,
            IReadOnlyList<KLEPMemoryExperience> episodes)
        {
            GUILayout.Label(
                $"{label} ({episodes.Count})",
                EditorStyles.miniBoldLabel);
            if (episodes.Count == 0)
            {
                Pair("  Retained detail", "<none>");
                return;
            }

            for (int episodeIndex = 0;
                 episodeIndex < episodes.Count;
                 episodeIndex++)
            {
                KLEPMemoryExperience episode = episodes[episodeIndex];
                if (!MemoryExperienceMatches(episode))
                {
                    continue;
                }

                EditorGUI.indentLevel++;
                Pair(
                    $"Episode {episodeIndex + 1}",
                    $"{episode.ExperienceId} @ MemoryTick {episode.RecordedTick}");
                Pair("Canonical phase gist", episode.CanonicalGistId);
                Pair("Prior gist", episode.PriorGistId);
                Pair("During gist", episode.DuringGistId);
                Pair("Consequence gist", episode.ConsequenceGistId);
                Pair("Full detail retained", episode.HasFullDetail);
                if (episode.ActionOutcome != null)
                {
                    KLEPMemoryActionOutcome outcome = episode.ActionOutcome;
                    Pair(
                        "Action outcome",
                        $"{outcome.ExecutableStableId} run {outcome.RunIndex}: " +
                        $"{outcome.TerminalState} / {outcome.ExitReason}");
                    Pair(
                        "Action Core span",
                        $"{outcome.StartedTick}:{outcome.StartedWaveIndex} -> " +
                        $"{outcome.CompletedTick}:{outcome.WaveIndex}");
                }

                Pair("Remembered Ethics evaluations", episode.Ethics.Count);
                for (int ethicsIndex = 0;
                     ethicsIndex < episode.Ethics.Count;
                     ethicsIndex++)
                {
                    KLEPMemoryEthicsRecord ethics = episode.Ethics[ethicsIndex];
                    Pair(
                        $"  Ethics {ethicsIndex + 1}",
                        $"{ethics.EvaluationId} @ {ethics.EvaluationTick}: " +
                        DrawCognitionVectorText(ethics.Impulse));
                }

                if (episode.Emotion != null)
                {
                    KLEPMemoryEmotionalConsequence emotion = episode.Emotion;
                    Pair(
                        "Emotional consequence",
                        $"{emotion.AxisXName}/{emotion.AxisYName} " +
                        $"{DrawCognitionVectorText(emotion.StartingState)} -> " +
                        DrawCognitionVectorText(emotion.ProducedState));
                    Pair(
                        "EmotionTick span / swing",
                        $"{emotion.StartingTick} -> {emotion.ProducedTick} / " +
                        FormatFloat(emotion.SwingMagnitude));
                    Pair(
                        "Produced velocity / influence",
                        $"{DrawCognitionVectorText(emotion.ProducedVelocity)} / " +
                        DrawCognitionVectorText(emotion.ProducedNetInfluence));
                }

                for (int momentIndex = 0;
                     momentIndex < episode.Moments.Count;
                     momentIndex++)
                {
                    KLEPMemoryMoment moment = episode.Moments[momentIndex];
                    Pair(
                        $"{moment.Role} moment",
                        $"{moment.MomentId} @ {moment.CapturedTick}:{moment.WaveIndex} " +
                        $"({moment.Keys.Count} Keys, " +
                        (moment.HasFullDetail ? "full" : "gist") + ")");
                    for (int keyIndex = 0;
                         keyIndex < moment.Keys.Count;
                         keyIndex++)
                    {
                        KLEPMemoryKeyRecord key = moment.Keys[keyIndex];
                        string occurrence = key.DetailLevel ==
                            KLEPMemoryDetailLevel.Full
                                ? $" #{key.OccurrenceStoreId}:{key.OccurrenceSequence}"
                                : string.Empty;
                        Pair(
                            $"  Key {keyIndex + 1}",
                            $"{key.Scope}:{key.KeyId}{occurrence} [{key.DetailLevel}]");
                        if (key.DetailLevel == KLEPMemoryDetailLevel.Full)
                        {
                            Pair(
                                "    Lifetime / issued / activated",
                                $"{key.Lifetime} / {key.IssuedTick} / {key.ActivatedTick}");
                            Pair("    Source", key.SourceId);
                            for (int fieldIndex = 0;
                                 fieldIndex < key.PayloadFields.Count;
                                 fieldIndex++)
                            {
                                KLEPKeyField field = key.PayloadFields[fieldIndex];
                                Pair($"    {field.Name}", field.Value);
                            }
                        }
                    }
                }

                EditorGUI.indentLevel--;
            }
        }

        private void DrawCognitionRecallPublications()
        {
            BeginSection(
                "Published recalls",
                "Recall is a pure query result. Publication clocks show capture provenance and do not imply recall changed Memory.");
            if (selectedProbe == null)
            {
                Info("No probe is selected, so no recall publication stream is attached.");
                EndSection();
                return;
            }

            IReadOnlyList<KLEPObservatoryPublication<KLEPMemoryRecallResult>> recalls =
                selectedProbe.GetRecallSnapshot();
            Pair("Published recalls", recalls.Count);
            if (recalls.Count == 0)
            {
                Info("No recall result has been published.");
            }

            EndSection();

            for (int index = recalls.Count - 1; index >= 0; index--)
            {
                KLEPObservatoryPublication<KLEPMemoryRecallResult> publication =
                    recalls[index];
                KLEPMemoryRecallResult result = publication.Value;
                string cueCells = DrawCognitionJoinCells(result.Cue.KeyCells);
                if (!RecallResultMatches(result, cueCells))
                {
                    continue;
                }

                BeginSection(
                    $"Recall @ MemoryTick {result.Tick}",
                    "A zero-match recall is a valid published query result.");
                DrawPublicationClock(publication);
                Pair(
                    "Action filter",
                    result.Cue.HasActionFilter
                        ? result.Cue.ActionStableId
                        : "<none>");
                Pair("Cue cells", cueCells);
                Pair("Matches", result.Matches.Count);
                for (int matchIndex = 0;
                     matchIndex < result.Matches.Count;
                     matchIndex++)
                {
                    KLEPMemoryRecall recall = result.Matches[matchIndex];
                    EditorGUI.indentLevel++;
                    Pair(
                        $"Match {matchIndex + 1}",
                        $"{recall.Cluster.ClusterId} ({recall.Cluster.ActionStableId})");
                    Pair("Recall strength", FormatFloat(recall.RecallStrength));
                    Pair("Cue similarity", FormatFloat(recall.CueSimilarity));
                    Pair("Repetition", FormatFloat(recall.RepetitionStrength));
                    Pair("Freshness", FormatFloat(recall.FreshnessStrength));
                    Pair("Emotion", FormatFloat(recall.EmotionalStrength));
                    Pair(
                        "Preference affinity",
                        recall.PreferenceAffinity.HasValue
                            ? FormatFloat(recall.PreferenceAffinity.Value)
                            : "<not evaluated>");
                    EditorGUI.indentLevel--;
                }

                EndSection();
            }
        }

        private void DrawCognitionUnityBindings(
            IReadOnlyList<KLEPUnityBindingSnapshot> bindings)
        {
            BeginSection(
                "Unity bindings",
                "Snapshots contain string identity and liveness only; diagnostics receives no callback or component mutation surface.");
            Pair("Bindings", bindings.Count);
            if (bindings.Count == 0)
            {
                Info("The runner exposes no discovered observation, provider, or tick-sink bindings.");
            }

            for (int index = 0; index < bindings.Count; index++)
            {
                KLEPUnityBindingSnapshot binding = bindings[index];
                if (!Matches(
                        binding.Kind.ToString(),
                        binding.StableId,
                        binding.ComponentName,
                        binding.ComponentType,
                        "unity binding"))
                {
                    continue;
                }

                EditorGUI.indentLevel++;
                Pair(
                    $"Binding {index + 1}",
                    $"{binding.Kind}: {binding.StableId}");
                Pair("Component", binding.ComponentName);
                Pair("Type", binding.ComponentType);
                Pair("Alive", binding.IsAlive);
                Pair("Active and enabled", binding.IsActiveAndEnabled);
                EditorGUI.indentLevel--;
            }

            EndSection();
        }

        private void DrawCognitionUnityTraceHistory(
            IReadOnlyList<KLEPNeuronRunnerTraceRecord> records)
        {
            BeginSection(
                "Unity sink-phase history",
                "Each record contains a completed or faulted Core trace and states whether the later Unity sink phase succeeded, faulted, or was never reached.");
            Pair("Retained records", records.Count);
            if (records.Count == 0)
            {
                Info("No completed runner trace records are retained.");
            }

            for (int index = records.Count - 1; index >= 0; index--)
            {
                KLEPNeuronRunnerTraceRecord record = records[index];
                if (!TraceRecordMatches(record))
                {
                    continue;
                }

                EditorGUI.indentLevel++;
                Pair(
                    $"CoreCycle {record.CycleIndex}",
                    record.EffectStatus);
                Pair("Selected", record.Trace.Decision.SelectedExecutableId ?? "<none>");
                Pair("Current Solo", record.Trace.Decision.CurrentSoloExecutableId ?? "<patient>");
                if (record.Trace.Decision.Fault != null)
                {
                    Pair(
                        "Core fault",
                        $"{record.Trace.Decision.Fault.Stage}: " +
                        record.Trace.Decision.Fault.Message);
                }

                if (record.EffectStatus == KLEPUnityEffectApplicationStatus.Faulted)
                {
                    Pair("Faulted sink", record.FaultedSinkId);
                    Pair("Fault type", record.FaultExceptionType);
                    Pair("Fault", record.FaultMessage);
                }
                else if (record.EffectStatus ==
                         KLEPUnityEffectApplicationStatus.NotReached &&
                         record.Trace.Decision.Fault == null &&
                         !string.IsNullOrEmpty(record.FaultMessage))
                {
                    Pair("Pre-sink fault type", record.FaultExceptionType);
                    Pair("Pre-sink fault", record.FaultMessage);
                }

                EditorGUI.indentLevel--;
            }

            EndSection();
        }

        private void DrawCognitionUnityEvidence()
        {
            BeginSection(
                "Project-owned evidence",
                "Evidence values are explicitly published diagnostics. Their native clocks remain independent and their summaries are not Core truth claims.");
            if (selectedProbe == null)
            {
                Info("No probe is selected, so no project-owned evidence stream is attached.");
                EndSection();
                return;
            }

            IReadOnlyList<KLEPObservatoryPublication<KLEPObservatoryEvidence>>
                evidence = selectedProbe.GetEvidenceSnapshot();
            Pair("Published evidence", evidence.Count);
            if (evidence.Count == 0)
            {
                Info("No project-owned diagnostic evidence has been published.");
            }

            EndSection();

            for (int index = evidence.Count - 1; index >= 0; index--)
            {
                KLEPObservatoryPublication<KLEPObservatoryEvidence> publication =
                    evidence[index];
                KLEPObservatoryEvidence item = publication.Value;
                if (!ProjectEvidenceMatches(item))
                {
                    continue;
                }

                BeginSection($"{item.Domain}: {item.SourceId}", item.Summary);
                DrawPublicationClock(publication);
                Pair("Fields", item.Fields.Count);
                for (int fieldIndex = 0; fieldIndex < item.Fields.Count; fieldIndex++)
                {
                    KLEPObservatoryField field = item.Fields[fieldIndex];
                    if (Matches(field.Name, field.Value, item.Domain, item.SourceId))
                    {
                        Pair(field.Name, field.Value);
                    }
                }

                EndSection();
            }
        }

        private void DrawCognitionPayload(KLEPKeyPayload payload)
        {
            if (payload == null || payload.Count == 0)
            {
                Pair("Payload", "<empty>");
                return;
            }

            Pair("Payload fields", payload.Count);
            for (int index = 0; index < payload.Fields.Count; index++)
            {
                KLEPKeyField field = payload.Fields[index];
                Pair($"  {field.Name}", $"{field.Value} [{field.Value.Kind}]");
            }
        }

        private bool EthicsRecordMatches(KLEPMemoryEthicsRecord record)
        {
            if (Matches(
                    record.EvaluationId,
                    record.EvaluatorId,
                    record.EvaluatorVersion,
                    record.ContextId,
                    record.ContextSchemaId,
                    record.ContextSchemaVersion,
                    record.CauseOrigin.ToString(),
                    record.AxisXName,
                    record.AxisYName,
                    "ethics"))
            {
                return true;
            }

            for (int index = 0; index < record.Trace.Count; index++)
            {
                KLEPMemoryEthicsTraceRecord entry = record.Trace[index];
                if (Matches(
                        entry.SourceId,
                        entry.ReasonCode,
                        DrawCognitionJoin(entry.EvidenceIds),
                        "ethics trace"))
                {
                    return true;
                }
            }

            return false;
        }

        private bool ExchangeResultMatches(KLEPKeyExchangeResult result)
        {
            if (Matches(
                    result.ExchangeId,
                    result.Kind.ToString(),
                    result.Failure.ToString(),
                    result.Explanation,
                    "exchange"))
            {
                return true;
            }

            for (int index = 0; index < result.Deliveries.Count; index++)
            {
                KLEPKeyExchangeDelivery delivery = result.Deliveries[index];
                KLEPKeyFact fact = delivery.RecipientFact;
                if (Matches(
                        delivery.SourceNeuronId,
                        delivery.RecipientNeuronId,
                        delivery.SourceOccurrenceId.ToString(),
                        fact.OccurrenceId.ToString(),
                        fact.KeyId.Value,
                        fact.Scope.ToString(),
                        fact.Lifetime.ToString(),
                        fact.SourceId))
                {
                    return true;
                }

                for (int fieldIndex = 0;
                     fieldIndex < fact.Payload.Fields.Count;
                     fieldIndex++)
                {
                    KLEPKeyField field = fact.Payload.Fields[fieldIndex];
                    if (Matches(field.Name, field.Value.ToString()))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool ObserverTargetMatches(KLEPObserverTargetTrace target)
        {
            if (Matches(
                    target.ExecutableStableId,
                    target.Kind.ToString(),
                    FormatFloat(target.HolisticValue),
                    "observer target"))
            {
                return true;
            }

            for (int index = 0; index < target.Evidence.Count; index++)
            {
                KLEPObserverEvidenceTrace evidence = target.Evidence[index];
                if (Matches(
                        evidence.SourceId,
                        evidence.SourceVersion,
                        evidence.Explanation,
                        FormatFloat(evidence.Value),
                        "observer evidence"))
                {
                    return true;
                }
            }

            return false;
        }

        private bool MemoryClusterMatches(KLEPMemoryClusterSnapshot cluster)
        {
            if (Matches(
                    cluster.ClusterId,
                    cluster.ActionStableId,
                    DrawCognitionJoinCells(cluster.CorePhaseKeyCells),
                    "memory cluster"))
            {
                return true;
            }

            for (int index = 0; index < cluster.PhaseKeyFrequencies.Count; index++)
            {
                KLEPMemoryPhaseKeyFrequency frequency =
                    cluster.PhaseKeyFrequencies[index];
                if (Matches(
                        frequency.Cell.ToString(),
                        FormatFloat(frequency.Frequency),
                        "projector frequency"))
                {
                    return true;
                }
            }

            for (int index = 0; index < cluster.RecentEpisodes.Count; index++)
            {
                if (MemoryExperienceMatches(cluster.RecentEpisodes[index]))
                {
                    return true;
                }
            }

            for (int index = 0; index < cluster.MemorableEpisodes.Count; index++)
            {
                if (MemoryExperienceMatches(cluster.MemorableEpisodes[index]))
                {
                    return true;
                }
            }

            return false;
        }

        private bool MemoryExperienceMatches(KLEPMemoryExperience experience)
        {
            if (Matches(
                    experience.ExperienceId,
                    experience.CanonicalGistId,
                    experience.PriorGistId,
                    experience.DuringGistId,
                    experience.ConsequenceGistId,
                    experience.ActionStableId,
                    "memory episode"))
            {
                return true;
            }

            if (experience.ActionOutcome != null &&
                Matches(
                    experience.ActionOutcome.ExecutableStableId,
                    experience.ActionOutcome.TerminalState.ToString(),
                    experience.ActionOutcome.ExitReason.ToString()))
            {
                return true;
            }

            for (int ethicsIndex = 0;
                 ethicsIndex < experience.Ethics.Count;
                 ethicsIndex++)
            {
                if (EthicsRecordMatches(experience.Ethics[ethicsIndex]))
                {
                    return true;
                }
            }

            for (int momentIndex = 0;
                 momentIndex < experience.Moments.Count;
                 momentIndex++)
            {
                KLEPMemoryMoment moment = experience.Moments[momentIndex];
                if (Matches(
                        moment.MomentId,
                        moment.Role.ToString(),
                        "memory moment"))
                {
                    return true;
                }

                for (int keyIndex = 0; keyIndex < moment.Keys.Count; keyIndex++)
                {
                    KLEPMemoryKeyRecord key = moment.Keys[keyIndex];
                    if (Matches(
                            key.KeyId,
                            key.Scope.ToString(),
                            key.DetailLevel.ToString(),
                            key.SourceId,
                            key.OccurrenceStoreId))
                    {
                        return true;
                    }

                    for (int fieldIndex = 0;
                         fieldIndex < key.PayloadFields.Count;
                         fieldIndex++)
                    {
                        KLEPKeyField field = key.PayloadFields[fieldIndex];
                        if (Matches(field.Name, field.Value.ToString()))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private bool RecallResultMatches(
            KLEPMemoryRecallResult result,
            string cueCells)
        {
            if (Matches(
                    result.Cue.ActionStableId,
                    cueCells,
                    result.Tick.ToString(),
                    "memory recall"))
            {
                return true;
            }

            for (int index = 0; index < result.Matches.Count; index++)
            {
                KLEPMemoryRecall recall = result.Matches[index];
                if (Matches(
                        recall.Cluster.ClusterId,
                        recall.Cluster.ActionStableId,
                        DrawCognitionJoinCells(recall.Cluster.CorePhaseKeyCells),
                        FormatFloat(recall.RecallStrength),
                        "recall match"))
                {
                    return true;
                }
            }

            return false;
        }

        private bool ProjectEvidenceMatches(KLEPObservatoryEvidence item)
        {
            if (Matches(
                    item.Domain,
                    item.SourceId,
                    item.Summary,
                    "project evidence"))
            {
                return true;
            }

            for (int index = 0; index < item.Fields.Count; index++)
            {
                if (Matches(item.Fields[index].Name, item.Fields[index].Value))
                {
                    return true;
                }
            }

            return false;
        }

        private static string DrawCognitionVectorText(KLEPEmotionVector vector)
        {
            return $"({FormatFloat(vector.X)}, {FormatFloat(vector.Y)})";
        }

        private static string DrawCognitionJoin(IReadOnlyList<string> values)
        {
            if (values == null || values.Count == 0)
            {
                return "<none>";
            }

            return string.Join(", ", values);
        }

        private static string DrawCognitionJoinCells(
            IReadOnlyList<KLEPMemoryKeyCell> cells)
        {
            if (cells == null || cells.Count == 0)
            {
                return "<none>";
            }

            var values = new string[cells.Count];
            for (int index = 0; index < cells.Count; index++)
            {
                values[index] = cells[index].ToString();
            }

            return string.Join(", ", values);
        }

        private static string DrawCognitionJoinCells(
            IReadOnlyList<KLEPMemoryPhaseKeyCell> cells)
        {
            if (cells == null || cells.Count == 0)
            {
                return "<none>";
            }

            var values = new string[cells.Count];
            for (int index = 0; index < cells.Count; index++)
            {
                values[index] = cells[index].ToString();
            }

            return string.Join(", ", values);
        }
    }
}
