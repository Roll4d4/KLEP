using System;
using System.Collections.Generic;
using System.Globalization;
using Roll4d4.Klep.Core;
using UnityEditor;
using UnityEngine;

namespace Roll4d4.Klep.Unity.Editor
{
    public sealed partial class KLEPObservatoryWindow
    {
        private void DrawKeysTab()
        {
            if (selectedTrace == null)
            {
                Info("No completed Core Key snapshot is retained for this runner.");
                DrawCompiledKeyDefinitions();
                return;
            }

            KLEPDecisionTrace decision = selectedTrace.Decision;
            BeginSection("Key snapshot transition",
                "Exact occurrence identity is used; same-ID duplicates remain distinct.");
            Pair("Initial", SnapshotLabel(decision.InitialKeySnapshot));
            Pair("Final", SnapshotLabel(decision.KeySnapshot));

            var additions = new List<KLEPKeyFact>();
            var removals = new List<KLEPKeyFact>();
            foreach (KLEPKeyFact fact in decision.KeySnapshot.Facts)
            {
                if (!ContainsOccurrence(decision.InitialKeySnapshot, fact))
                {
                    additions.Add(fact);
                }
            }

            foreach (KLEPKeyFact fact in decision.InitialKeySnapshot.Facts)
            {
                if (!ContainsOccurrence(decision.KeySnapshot, fact))
                {
                    removals.Add(fact);
                }
            }

            Pair("Added exact occurrences", additions.Count);
            Pair("Removed exact occurrences", removals.Count);
            foreach (KLEPKeyFact fact in additions)
            {
                if (KeyMatches(fact))
                {
                    DrawKeyFact(fact, "+");
                }
            }

            foreach (KLEPKeyFact fact in removals)
            {
                if (KeyMatches(fact))
                {
                    DrawKeyFact(fact, "-");
                }
            }
            EndSection();

            BeginSection("Final visible facts",
                "Payload, lifetime, timing, occurrence authority, and provenance.");
            int visible = 0;
            foreach (KLEPKeyFact fact in decision.KeySnapshot.Facts)
            {
                if (!KeyMatches(fact))
                {
                    continue;
                }

                visible++;
                DrawKeyFact(fact, null);
            }

            if (visible == 0)
            {
                Info(string.IsNullOrWhiteSpace(search)
                    ? "The selected snapshot contains no Key facts."
                    : "No Key fact matches the current filter.");
            }
            EndSection();

            DrawCompiledKeyDefinitions();
        }

        private void DrawCompiledKeyDefinitions()
        {
            BeginSection("Compiled Unity Key definitions",
                "Current runner cache; this is authoring inventory, not historical state.");
            if (selectedRunner.KeyDefinitions == null)
            {
                Info("The runner has not initialized its Key definition cache.");
                EndSection();
                return;
            }

            IReadOnlyList<KLEPKeyDefinition> definitions =
                selectedRunner.KeyDefinitions.GetDefinitionsSnapshot();
            int shown = 0;
            foreach (KLEPKeyDefinition definition in definitions)
            {
                if (!Matches(
                        definition.Id.Value,
                        definition.DisplayName,
                        definition.Description,
                        FormatPayload(definition.DefaultPayload)))
                {
                    continue;
                }

                shown++;
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(definition.DisplayName, EditorStyles.boldLabel);
                Pair("Stable ID", definition.Id.Value);
                Pair("Scope", definition.Scope);
                Pair("Default lifetime", definition.DefaultLifetime);
                Pair("Base attractiveness", FormatFloat(
                    definition.BaseAttractiveness));
                Pair("Default payload", FormatPayload(definition.DefaultPayload));
                if (!string.IsNullOrWhiteSpace(definition.Description))
                {
                    GUILayout.Label(definition.Description,
                        EditorStyles.wordWrappedMiniLabel);
                }
                EditorGUILayout.EndVertical();
            }

            if (shown == 0)
            {
                Info(definitions.Count == 0
                    ? "No Key assets have been compiled by this runner."
                    : "No compiled Key definition matches the current filter.");
            }
            EndSection();
        }

        private bool KeyMatches(KLEPKeyFact fact)
        {
            return Matches(
                fact.KeyId.Value,
                fact.Definition.DisplayName,
                fact.SourceId,
                fact.OccurrenceId.ToString(),
                fact.Scope.ToString(),
                fact.Lifetime.ToString(),
                FormatPayload(fact.Payload));
        }

        private static bool ContainsOccurrence(
            KLEPKeySnapshot snapshot,
            KLEPKeyFact target)
        {
            foreach (KLEPKeyFact fact in snapshot.Facts)
            {
                if (fact.OccurrenceId == target.OccurrenceId &&
                    fact.KeyId == target.KeyId &&
                    fact.Scope == target.Scope)
                {
                    return true;
                }
            }

            return false;
        }

        private static void DrawKeyFact(KLEPKeyFact fact, string prefix)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            if (!string.IsNullOrEmpty(prefix))
            {
                GUILayout.Label(prefix, EditorStyles.boldLabel,
                    GUILayout.Width(16f));
            }
            GUILayout.Label(
                fact.Scope + ":" + fact.KeyId.Value,
                EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            GUILayout.Label(fact.Lifetime.ToString(), EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
            Pair("Display", fact.Definition.DisplayName);
            Pair("Occurrence authority", fact.OccurrenceId);
            Pair("Issued Tick", fact.IssuedTick);
            Pair("Activated Tick", fact.ActivatedTick);
            Pair("Source", EmptyAsDash(fact.SourceId));
            Pair("Payload", FormatPayload(fact.Payload));
            EditorGUILayout.EndVertical();
        }

        private void DrawLocksTab()
        {
            if (selectedTrace == null)
            {
                Info("No stored Lock evaluation exists until a Core cycle completes.");
                return;
            }

            KLEPDecisionTrace decision = selectedTrace.Decision;
            BeginSection("Tandem Lock evaluations",
                "Stored wave evidence; the viewer does not reevaluate historical Locks.");
            int tandemShown = 0;
            foreach (KLEPTandemWaveTrace wave in decision.TandemWaves)
            {
                foreach (CandidateEvaluation candidate in wave.Candidates)
                {
                    if (!CandidateMatches(candidate))
                    {
                        continue;
                    }

                    tandemShown++;
                    DrawCandidateLocks(
                        candidate,
                        "Wave " + wave.WaveIndex + " / Tandem");
                }
            }

            if (tandemShown == 0)
            {
                Info("No Tandem Lock evaluation matches this view.");
            }
            EndSection();

            BeginSection("Final Solo Lock evaluations",
                "Eligibility was decided before any score or Observer influence.");
            int soloShown = 0;
            foreach (CandidateEvaluation candidate in decision.Candidates)
            {
                if (!CandidateMatches(candidate))
                {
                    continue;
                }

                soloShown++;
                DrawCandidateLocks(candidate, "Final Solo arbitration");
            }

            if (soloShown == 0)
            {
                Info("No final Solo Lock evaluation matches this view.");
            }
            EndSection();
        }

        private bool CandidateMatches(CandidateEvaluation candidate)
        {
            KLEPExecutableEvaluation evaluation =
                candidate.Eligibility.ExecutableEvaluation;
            if (Matches(candidate.StableId, candidate.Reason))
            {
                return true;
            }

            return GroupMatches(evaluation.Validation) ||
                GroupMatches(evaluation.Execution);
        }

        private bool GroupMatches(KLEPExecutableLockGroupEvaluation group)
        {
            foreach (KLEPLockEvaluation evaluation in group.Locks)
            {
                if (Matches(evaluation.LockId, evaluation.Explanation))
                {
                    return true;
                }

                foreach (KLEPLockExpressionResult result in evaluation.Results)
                {
                    if (Matches(
                            result.Path,
                            result.StableKeyId,
                            result.Kind.ToString()))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void DrawCandidateLocks(
            CandidateEvaluation candidate,
            string phase)
        {
            KLEPExecutableEvaluation evaluation =
                candidate.Eligibility.ExecutableEvaluation;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(candidate.StableId, EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            DrawInlineState(candidate.IsEligible ? "ELIGIBLE" : "BLOCKED",
                candidate.IsEligible
                    ? new Color(0.28f, 0.72f, 0.40f)
                    : new Color(0.82f, 0.31f, 0.27f));
            EditorGUILayout.EndHorizontal();
            GUILayout.Label(phase, EditorStyles.miniLabel);
            GUILayout.Label(candidate.Reason, EditorStyles.wordWrappedMiniLabel);
            DrawLockGroup(evaluation.Validation);
            DrawLockGroup(evaluation.Execution);
            EditorGUILayout.EndVertical();
        }

        private static void DrawLockGroup(
            KLEPExecutableLockGroupEvaluation group)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(group.Group + " Locks", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            DrawInlineState(group.IsSatisfied ? "OPEN" : "CLOSED",
                group.IsSatisfied
                    ? new Color(0.28f, 0.72f, 0.40f)
                    : new Color(0.82f, 0.31f, 0.27f));
            EditorGUILayout.EndHorizontal();

            if (group.Locks.Count == 0)
            {
                GUILayout.Label("No Locks authored; group is vacuously satisfied.",
                    EditorStyles.wordWrappedMiniLabel);
            }

            foreach (KLEPLockEvaluation lockEvaluation in group.Locks)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(
                    (lockEvaluation.IsSatisfied ? "PASS  " : "FAIL  ") +
                    lockEvaluation.LockId,
                    EditorStyles.boldLabel);
                GUILayout.Label(lockEvaluation.Explanation,
                    EditorStyles.wordWrappedMiniLabel);
                foreach (KLEPLockExpressionResult result in lockEvaluation.Results)
                {
                    EditorGUILayout.BeginHorizontal();
                    GUILayout.Label(result.IsSatisfied ? "[+]" : "[-]",
                        GUILayout.Width(28f));
                    GUILayout.Label(result.Path, GUILayout.Width(112f));
                    GUILayout.Label(result.Kind.ToString(), GUILayout.Width(72f));
                    GUILayout.Label(EmptyAsDash(result.StableKeyId),
                        EditorStyles.miniLabel);
                    EditorGUILayout.EndHorizontal();
                }
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndVertical();
        }

        private void DrawExecutablesTab()
        {
            IReadOnlyList<KLEPExecutableRuntimeSnapshot> states;
            string subtitle;
            if (selectedTrace != null)
            {
                states = selectedTrace.Decision.ExecutableStates;
                subtitle = "Frozen with selected Core cycle";
            }
            else if (selectedRunner.Neuron != null)
            {
                states = selectedRunner.Neuron.GetRootExecutableRuntimeSnapshot();
                subtitle = "Current read-only snapshot; no historical cycle selected";
            }
            else
            {
                states = Array.Empty<KLEPExecutableRuntimeSnapshot>();
                subtitle = "Runner not initialized";
            }

            BeginSection("Executable + Goal runtime tree", subtitle);
            int shown = 0;
            foreach (KLEPExecutableRuntimeSnapshot state in states)
            {
                if (!RuntimeMatches(state))
                {
                    continue;
                }

                shown++;
                DrawRuntimeState(state, 0);
            }

            if (shown == 0)
            {
                Info(states.Count == 0
                    ? "No committed root runtime is available. Registrations commit at a Core Tick boundary."
                    : "No Executable or Goal matches the current filter.");
            }
            EndSection();

            if (selectedRunner.Neuron != null)
            {
                DrawRootDefinitionInventory();
            }
        }

        private bool RuntimeMatches(KLEPExecutableRuntimeSnapshot state)
        {
            if (Matches(
                    state.ExecutableStableId,
                    state.Definition.DisplayName,
                    state.State.ToString(),
                    state.Kind.ToString(),
                    state.ExecutionMode.ToString(),
                    state.FaultMessage,
                    state.FaultExecutableId))
            {
                return true;
            }

            if (state.Goal != null)
            {
                foreach (KLEPGoalLayerRuntimeSnapshot layer in state.Goal.Layers)
                {
                    foreach (KLEPGoalChildRuntimeSnapshot child in layer.Children)
                    {
                        if (RuntimeMatches(child.Runtime))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private void DrawRuntimeState(
            KLEPExecutableRuntimeSnapshot state,
            int depth)
        {
            EditorGUI.indentLevel += depth == 0 ? 0 : 1;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(state.Definition.DisplayName, EditorStyles.boldLabel);
            GUILayout.Label("  " + state.ExecutableStableId,
                EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            DrawInlineState(state.State.ToString(), RuntimeColor(state.State));
            EditorGUILayout.EndHorizontal();
            Pair("Kind / mode", state.Kind + " / " + state.ExecutionMode);
            Pair("Run index", state.RunIndex);
            Pair("Current Solo", state.IsCurrentSolo);
            Pair("Base attractiveness", FormatFloat(
                state.Definition.BaseAttractiveness));

            CandidateEvaluation? candidate = FindFinalCandidate(
                state.ExecutableStableId);
            if (candidate.HasValue)
            {
                Pair("Selected-cycle eligibility", candidate.Value.IsEligible);
                Pair("Selected-cycle reason", candidate.Value.Reason);
                if (candidate.Value.ScoreEvaluation != null)
                {
                    Pair("Effective score", FormatFloat(
                        candidate.Value.ScoreEvaluation.Total));
                    foreach (KLEPExecutableScoreComponent component in
                             candidate.Value.ScoreEvaluation.Components)
                    {
                        Pair("  " + component.Kind + " / " + component.SourceId,
                            FormatFloat(component.Value));
                    }
                }
            }

            Pair("Validation Locks", state.Definition.ValidationLocks.Count);
            foreach (KLEPLock authoredLock in state.Definition.ValidationLocks)
            {
                Pair("  V / " + authoredLock.StableId,
                    authoredLock.Expression.Kind + "  attractiveness " +
                    FormatFloat(authoredLock.Attractiveness));
            }
            Pair("Execution Locks", state.Definition.ExecutionLocks.Count);
            foreach (KLEPLock authoredLock in state.Definition.ExecutionLocks)
            {
                Pair("  E / " + authoredLock.StableId,
                    authoredLock.Expression.Kind + "  attractiveness " +
                    FormatFloat(authoredLock.Attractiveness));
            }
            Pair("Declared outputs", state.Definition.DeclaredOutputs.Count);
            foreach (KLEPKeyDefinition output in state.Definition.DeclaredOutputs)
            {
                Pair("  output", output.Scope + ":" + output.Id.Value);
            }

            if (state.LastResult != null)
            {
                Pair("Last result boundary", "cycle " + state.LastResult.CycleIndex +
                    " / wave " + state.LastResult.WaveIndex);
                Pair("Last result state", state.LastResult.State);
                Pair("Last exit reason", state.LastResult.ExitReason.HasValue
                    ? state.LastResult.ExitReason.Value.ToString()
                    : "-");
                foreach (KLEPExecutableOutput output in state.LastResult.Outputs)
                {
                    Pair("  emitted " + output.Kind,
                        output.Scope + ":" + output.KeyId.Value + "  " +
                        FormatPayload(output.Payload));
                }
            }

            if (state.HasFault)
            {
                Warning(EmptyAsDash(state.FaultExecutableId) + " / " +
                    (state.FaultStage.HasValue
                        ? state.FaultStage.Value.ToString()
                        : "unknown stage") + " / " +
                    state.FaultExceptionType + ": " + state.FaultMessage);
            }

            if (state.Goal != null)
            {
                DrawGoalRuntime(state.Goal, depth + 1);
            }

            EditorGUILayout.EndVertical();
            EditorGUI.indentLevel -= depth == 0 ? 0 : 1;
        }

        private void DrawGoalRuntime(KLEPGoalRuntimeSnapshot goal, int depth)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label("GOAL PROGRESS", EditorStyles.miniBoldLabel);
            Pair("Current layer", goal.IsComplete
                ? "complete"
                : goal.CurrentLayerIndex + " / " + goal.LayerCount);
            Pair("Complete", goal.IsComplete);
            Pair("Activation Key", goal.ActivationKeyId.HasValue
                ? goal.ActivationKeyId.Value.Value
                : "-");
            Pair("Last child results", goal.LastChildResults.Count);
            foreach (KLEPGoalLayerRuntimeSnapshot layer in goal.Layers)
            {
                string marker = !goal.IsComplete &&
                                layer.LayerIndex == goal.CurrentLayerIndex
                    ? "> CURRENT  "
                    : "  ";
                GUILayout.Label(marker + "Layer " + layer.LayerIndex + " / " +
                    layer.Requirement, EditorStyles.boldLabel);
                foreach (KLEPGoalChildRuntimeSnapshot child in layer.Children)
                {
                    Pair("Child progress", child.ExecutableStableId +
                        (child.CompletedInCurrentLayer
                            ? "  [completed in current layer]"
                            : string.Empty));
                    DrawRuntimeState(child.Runtime, depth);
                }
            }
            EditorGUILayout.EndVertical();
        }

        private CandidateEvaluation? FindFinalCandidate(string stableId)
        {
            if (selectedTrace == null)
            {
                return null;
            }

            foreach (CandidateEvaluation candidate in
                     selectedTrace.Decision.Candidates)
            {
                if (StringComparer.Ordinal.Equals(candidate.StableId, stableId))
                {
                    return candidate;
                }
            }

            return null;
        }

        private void DrawRootDefinitionInventory()
        {
            BeginSection("Committed root definitions",
                "Current immutable registry projection; pending registrations are not claimed as committed.");
            IReadOnlyList<KLEPExecutableDefinition> definitions =
                selectedRunner.Neuron.GetRootExecutableDefinitionsSnapshot();
            foreach (KLEPExecutableDefinition definition in definitions)
            {
                if (!Matches(
                        definition.StableId,
                        definition.DisplayName,
                        definition.Kind.ToString(),
                        definition.ExecutionMode.ToString()))
                {
                    continue;
                }

                EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
                GUILayout.Label(definition.StableId, EditorStyles.boldLabel,
                    GUILayout.MinWidth(170f));
                GUILayout.Label(definition.Kind.ToString(), GUILayout.Width(66f));
                GUILayout.Label(definition.ExecutionMode.ToString(),
                    GUILayout.Width(58f));
                GUILayout.Label("V " + definition.ValidationLocks.Count,
                    GUILayout.Width(38f));
                GUILayout.Label("E " + definition.ExecutionLocks.Count,
                    GUILayout.Width(38f));
                GUILayout.Label("out " + definition.DeclaredOutputs.Count,
                    GUILayout.Width(48f));
                EditorGUILayout.EndHorizontal();
            }
            EndSection();
        }

        private void DrawAgentTab()
        {
            if (selectedRunner.Agent == null)
            {
                Info("The runner has not initialized its Core Agent.");
                return;
            }

            if (selectedTrace == null)
            {
                Info("No completed Agent Tick trace is retained.");
            }
            else
            {
                BeginSection("Selected Agent Tick", "Frozen with the selected Core cycle");
                Pair("Environment", selectedTrace.Environment.CanonicalId);
                Pair("Environment entries", selectedTrace.Environment.Entries.Count);
                foreach (KLEPKeyEnvironmentEntry entry in
                         selectedTrace.Environment.Entries)
                {
                    Pair("  presence", entry.Scope + ":" + entry.KeyId.Value);
                }
                Pair("Prior visits", selectedTrace.PriorVisitCount);
                Pair("Visits after Tick", selectedTrace.VisitCountAfterTick);
                Pair("Familiarity", FormatFloat(selectedTrace.Familiarity));
                Pair("Best eligible Q", FormatFloat(
                    selectedTrace.BestEligibleQValue));
                Pair("Confidence", FormatFloat(selectedTrace.Confidence));
                Pair("New environment", selectedTrace.IsNewEnvironment);
                Pair("Completed observation", selectedTrace.DidCompleteObservation);
                Pair("Observer consulted", selectedTrace.WasObserverConsulted);
                EndSection();

                DrawLearningUpdates();
                DrawGuidanceEvidence();
            }

            BeginSection("Agent configuration", "Current immutable configuration");
            KLEPAgentConfiguration config = selectedRunner.Agent.Configuration;
            Pair("Action certainty threshold", FormatFloat(
                config.ActionCertaintyThreshold));
            Pair("Guidance confidence threshold", FormatFloat(
                config.GuidanceConfidenceThreshold));
            Pair("Learning rate", FormatFloat(config.LearningRate));
            Pair("Discount factor", FormatFloat(config.DiscountFactor));
            Pair("Success reward", FormatFloat(config.SuccessReward));
            Pair("Failure reward", FormatFloat(config.FailureReward));
            Pair("Interruption reward", FormatFloat(config.InterruptionReward));
            Pair("Familiarity scale", FormatFloat(config.FamiliarityScale));
            EndSection();

            DrawAgentExperienceTable();
        }

        private void DrawLearningUpdates()
        {
            BeginSection("Learning updates", "Exact semi-Markov calculation terms");
            if (selectedTrace.LearningUpdates.Count == 0)
            {
                Info("This completed Agent Tick produced no learning update.");
            }

            foreach (KLEPAgentLearningUpdate update in selectedTrace.LearningUpdates)
            {
                if (!Matches(
                        update.ExecutableStableId,
                        update.Environment.CanonicalId,
                        update.NextEnvironment.CanonicalId,
                        update.Outcome.ToString()))
                {
                    continue;
                }

                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(update.ExecutableStableId, EditorStyles.boldLabel);
                Pair("Run / elapsed Ticks", update.RunIndex + " / " +
                    update.ElapsedTicks);
                Pair("Outcome / reward", update.Outcome + " / " +
                    FormatFloat(update.Reward));
                Pair("Previous Q", FormatFloat(update.PreviousQValue));
                Pair("Next eligible best Q", FormatFloat(
                    update.NextStateBestEligibleQValue));
                Pair("Discounted bootstrap", FormatFloat(
                    update.DiscountedBootstrapValue));
                Pair("Target Q", FormatFloat(update.TargetQValue));
                Pair("Updated Q", FormatFloat(update.UpdatedQValue));
                Pair("Sample count", update.SampleCount);
                Pair("Environment", update.Environment.CanonicalId);
                Pair("Next environment", update.NextEnvironment.CanonicalId);
                EditorGUILayout.EndVertical();
            }
            EndSection();
        }

        private void DrawGuidanceEvidence()
        {
            BeginSection("Guidance boundary",
                "Requests and one-use advice remain eligibility-gated.");
            KLEPGuidanceRequest request = selectedTrace.GuidanceRequest;
            if (request == null)
            {
                Pair("Request", "none");
            }
            else
            {
                Pair("Request cycle", request.CycleIndex);
                Pair("Reason", request.Reason);
                Pair("Confidence / threshold", FormatFloat(request.Confidence) +
                    " / " + FormatFloat(request.Threshold));
                Pair("New environment", request.IsNewEnvironment);
                Pair("Eligible targets", string.Join(", ",
                    request.EligibleExecutableIds));
            }

            DrawAdvice("Prepared next-Tick advice",
                selectedTrace.PreparedGuidanceAdvice);
            DrawAdvice("Current pending advice",
                selectedRunner.Agent.PendingGuidanceAdvice);

            KLEPGuidanceAdviceApplicationTrace application =
                selectedTrace.Decision.GuidanceAdvice;
            if (application == null)
            {
                Pair("Advice application", "none");
            }
            else
            {
                Pair("Application", application.Kind);
                Pair("Target", application.Advice.TargetExecutableId);
                Pair("Observed environment",
                    application.ObservedEnvironment.CanonicalId);
                Pair("Authored / effective score",
                    (application.AuthoredScore.HasValue
                        ? FormatFloat(application.AuthoredScore.Value)
                        : "-") + " / " +
                    (application.EffectiveScore.HasValue
                        ? FormatFloat(application.EffectiveScore.Value)
                        : "-"));
            }
            EndSection();
        }

        private static void DrawAdvice(string label, KLEPGuidanceAdvice advice)
        {
            if (advice == null)
            {
                Pair(label, "none");
                return;
            }

            Pair(label, advice.TargetExecutableId + "  +" +
                FormatFloat(advice.ScoreDelta));
            Pair("  Observer", advice.ObserverStableId + " @ " +
                advice.ObserverVersion);
            Pair("  Request cycle", advice.RequestCycleIndex);
            Pair("  Polished Locks", advice.PolishedLockIds.Count == 0
                ? "none"
                : string.Join(", ", advice.PolishedLockIds));
        }

        private void DrawAgentExperienceTable()
        {
            BeginSection("Current learned experience table",
                "Current read-only copy; when viewing an old cycle this table is not rewound.");
            IReadOnlyList<KLEPAgentExperience> experiences =
                selectedRunner.Agent.GetExperienceSnapshot();
            int shown = 0;
            foreach (KLEPAgentExperience experience in experiences)
            {
                if (!Matches(
                        experience.ExecutableStableId,
                        experience.Environment.CanonicalId,
                        experience.QValue.ToString(CultureInfo.InvariantCulture)))
                {
                    continue;
                }

                shown++;
                EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
                GUILayout.Label(experience.ExecutableStableId,
                    EditorStyles.boldLabel, GUILayout.Width(176f));
                GUILayout.Label("Q " + FormatFloat(experience.QValue),
                    GUILayout.Width(72f));
                GUILayout.Label("n " + experience.SampleCount,
                    GUILayout.Width(56f));
                GUILayout.Label(experience.Environment.CanonicalId,
                    EditorStyles.miniLabel);
                EditorGUILayout.EndHorizontal();
            }

            if (shown == 0)
            {
                Info(experiences.Count == 0
                    ? "The Agent has no learned state/action samples."
                    : "No learned sample matches the current filter.");
            }
            EndSection();
        }

        private static void DrawInlineState(string text, Color color)
        {
            Color old = GUI.backgroundColor;
            GUI.backgroundColor = color;
            GUILayout.Label(text, EditorStyles.miniButton,
                GUILayout.Width(Mathf.Max(62f, text.Length * 7f)));
            GUI.backgroundColor = old;
        }

        private static Color RuntimeColor(KLEPExecutableState state)
        {
            switch (state)
            {
                case KLEPExecutableState.Running:
                    return new Color(0.27f, 0.61f, 0.91f);
                case KLEPExecutableState.Succeeded:
                    return new Color(0.28f, 0.72f, 0.40f);
                case KLEPExecutableState.Failed:
                case KLEPExecutableState.Faulted:
                    return new Color(0.82f, 0.31f, 0.27f);
                case KLEPExecutableState.Cancelled:
                    return new Color(0.86f, 0.58f, 0.20f);
                default:
                    return new Color(0.50f, 0.52f, 0.56f);
            }
        }
    }
}
