using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Roll4d4.Klep.Core;
using Roll4d4.Klep.Emotion;
using Roll4d4.Klep.Unity.Diagnostics;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Roll4d4.Klep.Unity.Editor
{
    /// <summary>
    /// A read-only view over evidence already captured by KLEP runtimes. This
    /// window never advances or reevaluates a subsystem.
    /// </summary>
    public sealed partial class KLEPObservatoryWindow : EditorWindow
    {
        private enum ObservatoryTab
        {
            Overview,
            Timeline,
            Keys,
            Locks,
            Executables,
            Agent,
            Observer,
            Emotion,
            Ethics,
            Memory,
            Exchanges,
            Unity,
            Report
        }

        private static readonly string[] TabLabels =
        {
            "Overview",
            "Timeline",
            "Keys",
            "Locks",
            "Executables + Goals",
            "Agent",
            "Observer",
            "Emotion",
            "Ethics",
            "Memory",
            "Key Exchanges",
            "Unity + Evidence",
            "Core Report"
        };

        private readonly List<KLEPNeuronRunner> runners =
            new List<KLEPNeuronRunner>();
        private Vector2 sidebarScroll;
        private Vector2 contentScroll;
        private ObservatoryTab activeTab;
        private int selectedRunnerIndex = -1;
        private KLEPNeuronRunnerTraceRecord frozenRecord;
        private bool followLatest = true;
        private string search = string.Empty;
        private double nextDiscoveryTime;

        // Shared by the partial tab drawers. These are refreshed before every
        // OnGUI pass and never written back into the runtime.
        private KLEPNeuronRunner selectedRunner;
        private KLEPObservatoryProbe selectedProbe;
        private KLEPObservatoryProbe selectedNearbyProbe;
        private KLEPAgentTickTrace selectedTrace;
        private KLEPNeuronRunnerTraceRecord selectedRecord;
        private IReadOnlyList<KLEPNeuronRunnerTraceRecord> selectedHistory =
            Array.Empty<KLEPNeuronRunnerTraceRecord>();

        [MenuItem("KLEP/Observatory")]
        public static void Open()
        {
            KLEPObservatoryWindow window = GetWindow<KLEPObservatoryWindow>();
            window.titleContent = new GUIContent("KLEP Observatory");
            window.minSize = new Vector2(840f, 480f);
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("KLEP Observatory");
            RefreshRunners(true);
        }

        private void OnHierarchyChange()
        {
            RefreshRunners(true);
            Repaint();
        }

        private void Update()
        {
            if (EditorApplication.timeSinceStartup >= nextDiscoveryTime)
            {
                nextDiscoveryTime = EditorApplication.timeSinceStartup + 1d;
                RefreshRunners(false);
            }

            if (Application.isPlaying && followLatest)
            {
                Repaint();
            }
        }

        private void OnGUI()
        {
            DrawTopBar();
            ResolveSelectedEvidence();

            if (selectedRunner == null)
            {
                GUILayout.FlexibleSpace();
                EditorGUILayout.HelpBox(
                    "No KLEPNeuronRunner is present in the loaded scenes. The " +
                    "Observatory does not create or Tick one automatically.",
                    MessageType.Info);
                GUILayout.FlexibleSpace();
                return;
            }

            EditorGUILayout.BeginHorizontal();
            DrawSidebar();
            DrawContent();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawTopBar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("KLEP OBSERVATORY", EditorStyles.boldLabel,
                GUILayout.Width(132f));

            string[] labels = new string[runners.Count];
            for (int index = 0; index < runners.Count; index++)
            {
                labels[index] = RunnerLabel(runners[index]);
            }

            using (new EditorGUI.DisabledScope(runners.Count == 0))
            {
                int popupIndex = runners.Count == 0
                    ? 0
                    : Mathf.Clamp(selectedRunnerIndex, 0, runners.Count - 1);
                int changed = EditorGUILayout.Popup(
                    popupIndex,
                    labels,
                    EditorStyles.toolbarPopup,
                    GUILayout.MinWidth(180f));
                if (runners.Count > 0 && changed != selectedRunnerIndex)
                {
                    SelectRunner(changed);
                }
            }

            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton,
                    GUILayout.Width(58f)))
            {
                RefreshRunners(true);
            }

            bool nextFollow = GUILayout.Toggle(
                followLatest,
                followLatest ? "CORE LIVE" : "CORE FROZEN",
                EditorStyles.toolbarButton,
                GUILayout.Width(92f));
            if (nextFollow != followLatest)
            {
                followLatest = nextFollow;
                if (followLatest)
                {
                    frozenRecord = null;
                }
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label("Filter", GUILayout.Width(34f));
            search = GUILayout.TextField(
                search ?? string.Empty,
                EditorStyles.toolbarSearchField,
                GUILayout.Width(210f));
            EditorGUILayout.EndHorizontal();
        }

        private void DrawSidebar()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(224f));
            sidebarScroll = EditorGUILayout.BeginScrollView(sidebarScroll);

            GUILayout.Label("NEURONS", EditorStyles.miniBoldLabel);
            GUIStyle neuronButtonStyle = SidebarNeuronButtonStyle(
                EditorStyles.miniButton);
            GUIStyle selectedNeuronButtonStyle = SidebarNeuronButtonStyle(
                EditorStyles.miniButtonMid);
            for (int index = 0; index < runners.Count; index++)
            {
                KLEPNeuronRunner runner = runners[index];
                bool chosen = index == selectedRunnerIndex;
                GUIStyle style = chosen
                    ? selectedNeuronButtonStyle
                    : neuronButtonStyle;
                string label = RunnerLabel(runner);
                string state = runner == null
                    ? "missing"
                    : runner.IsFaulted
                        ? "FAULT"
                        : runner.IsInitialized
                            ? "live"
                            : "not initialized";
                if (GUILayout.Button(
                        new GUIContent(
                            label + "\n" + state,
                            label + " (" + state + ")"),
                        style,
                        GUILayout.Height(38f)))
                {
                    SelectRunner(index);
                }
            }

            GUILayout.Space(8f);
            GUILayout.Label("EVIDENCE", EditorStyles.miniBoldLabel);
            for (int index = 0; index < TabLabels.Length; index++)
            {
                bool chosen = (int)activeTab == index;
                GUIStyle style = chosen
                    ? EditorStyles.miniButtonMid
                    : EditorStyles.miniButton;
                if (GUILayout.Button(TabLabels[index], style,
                        GUILayout.Height(24f)))
                {
                    activeTab = (ObservatoryTab)index;
                    contentScroll = Vector2.zero;
                }
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private static GUIStyle SidebarNeuronButtonStyle(GUIStyle baseStyle)
        {
            // Unity's mini-button styles carry a one-line fixed height. That
            // fixed height wins over GUILayout.Height and lets this two-line
            // label paint outside the button. Clear it, then clip long stable
            // IDs inside the sidebar; the full identity remains in the tooltip.
            return new GUIStyle(baseStyle)
            {
                fixedHeight = 0f,
                wordWrap = false,
                clipping = TextClipping.Clip
            };
        }

        private void DrawContent()
        {
            EditorGUILayout.BeginVertical();
            DrawCycleBar();
            contentScroll = EditorGUILayout.BeginScrollView(contentScroll);

            switch (activeTab)
            {
                case ObservatoryTab.Overview:
                    DrawOverviewTab();
                    break;
                case ObservatoryTab.Timeline:
                    DrawTimelineTab();
                    break;
                case ObservatoryTab.Keys:
                    DrawKeysTab();
                    break;
                case ObservatoryTab.Locks:
                    DrawLocksTab();
                    break;
                case ObservatoryTab.Executables:
                    DrawExecutablesTab();
                    break;
                case ObservatoryTab.Agent:
                    DrawAgentTab();
                    break;
                case ObservatoryTab.Observer:
                    DrawObserverTab();
                    break;
                case ObservatoryTab.Emotion:
                    DrawEmotionTab();
                    break;
                case ObservatoryTab.Ethics:
                    DrawEthicsTab();
                    break;
                case ObservatoryTab.Memory:
                    DrawMemoryTab();
                    break;
                case ObservatoryTab.Exchanges:
                    DrawExchangeTab();
                    break;
                case ObservatoryTab.Unity:
                    DrawUnityTab();
                    break;
                case ObservatoryTab.Report:
                    DrawReportTab();
                    break;
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void DrawCycleBar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            long coreCycle = selectedTrace == null
                ? selectedRunner.Neuron == null ? 0L : selectedRunner.Neuron.CycleIndex
                : selectedTrace.Decision.CycleIndex;
            GUILayout.Label(
                selectedTrace == null
                    ? "No retained Core cycle"
                    : "Core cycle " + coreCycle.ToString(CultureInfo.InvariantCulture),
                EditorStyles.boldLabel,
                GUILayout.Width(160f));

            if (selectedHistory.Count > 0)
            {
                int current = CurrentHistoryIndex();
                using (new EditorGUI.DisabledScope(current <= 0))
                {
                    if (GUILayout.Button("< Older", GUILayout.Width(64f)))
                    {
                        SelectHistory(current - 1);
                    }
                }

                GUILayout.Label(
                    current < 0
                        ? "held / evicted"
                        : (current + 1).ToString(CultureInfo.InvariantCulture) + " / " +
                          selectedHistory.Count.ToString(CultureInfo.InvariantCulture),
                    EditorStyles.centeredGreyMiniLabel,
                    GUILayout.Width(92f));

                using (new EditorGUI.DisabledScope(
                           current >= selectedHistory.Count - 1))
                {
                    if (GUILayout.Button("Newer >", GUILayout.Width(64f)))
                    {
                        SelectHistory(current + 1);
                    }
                }
            }

            GUILayout.FlexibleSpace();
            if (selectedRecord != null)
            {
                DrawEffectStatusBadge(selectedRecord.EffectStatus);
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawOverviewTab()
        {
            BeginSection("Neuron + Unity host", "Current host state");
            Pair("GameObject", HierarchyPath(selectedRunner.transform));
            Pair("Stable Neuron ID", EmptyAsDash(selectedRunner.NeuronStableId));
            Pair("Initialized", selectedRunner.IsInitialized);
            Pair("Automatic Tick", selectedRunner.AutomaticTick);
            Pair("Host faulted", selectedRunner.IsFaulted);
            Pair("History", selectedHistory.Count + " / " +
                selectedRunner.DiagnosticHistoryCapacity);
            if (selectedRunner.LastFault != null)
            {
                Warning(selectedRunner.LastFault.GetType().Name + ": " +
                    selectedRunner.LastFault.Message);
            }
            EndSection();

            if (selectedTrace == null)
            {
                Info("The runner has not retained a completed Agent Tick. Edit-mode " +
                    "definitions may exist, but no decision evidence is being invented.");
                DrawProbeStatus();
                return;
            }

            KLEPDecisionTrace decision = selectedTrace.Decision;
            BeginSection("Selected decision", "Frozen Core evidence");
            EditorGUILayout.BeginHorizontal();
            Metric("Cycle", decision.CycleIndex.ToString(CultureInfo.InvariantCulture));
            Metric("Keys", decision.KeySnapshot.Facts.Count.ToString(
                CultureInfo.InvariantCulture));
            Metric("Tandem waves", decision.TandemWaves.Count.ToString(
                CultureInfo.InvariantCulture));
            Metric("Candidates", decision.Candidates.Count.ToString(
                CultureInfo.InvariantCulture));
            Metric("Steps", decision.Executions.Count.ToString(
                CultureInfo.InvariantCulture));
            EditorGUILayout.EndHorizontal();
            Pair("Selected", EmptyAsDash(decision.SelectedExecutableId));
            Pair("Current Solo", EmptyAsDash(decision.CurrentSoloExecutableId));
            Pair("Patient", decision.IsPatient);
            Pair("Runtime roots", decision.ExecutableStates.Count);
            if (decision.Fault != null)
            {
                Warning(decision.Fault.ExecutableStableId + " / " +
                    decision.Fault.Stage + " / " + decision.Fault.ExceptionType +
                    ": " + decision.Fault.Message);
            }
            else if (selectedRecord != null &&
                     selectedRecord.EffectStatus ==
                         KLEPUnityEffectApplicationStatus.NotReached &&
                     !string.IsNullOrEmpty(selectedRecord.FaultMessage))
            {
                Warning(
                    "Pre-sink Agent/Observer fault / " +
                    selectedRecord.FaultExceptionType + ": " +
                    selectedRecord.FaultMessage);
            }
            EndSection();

            BeginSection("Agent interpretation", "Same Core Tick attempt");
            Pair("Environment", selectedTrace.Environment.CanonicalId);
            Pair("Prior visits", selectedTrace.PriorVisitCount);
            Pair("Visits after Tick", selectedTrace.VisitCountAfterTick);
            Pair("Familiarity", FormatFloat(selectedTrace.Familiarity));
            Pair("Best eligible Q", FormatFloat(selectedTrace.BestEligibleQValue));
            Pair("Confidence", FormatFloat(selectedTrace.Confidence));
            Pair("Observer consulted", selectedTrace.WasObserverConsulted);
            Pair("Needs guidance", selectedTrace.NeedsGuidance);
            EndSection();

            DrawClockLedger();
            DrawProbeStatus();
        }

        private void DrawTimelineTab()
        {
            DrawAllNeuronLanes();

            BeginSection("Selected Neuron history",
                "Each row is one completed or faulted Core Tick; no global simultaneity is implied.");
            if (selectedHistory.Count == 0)
            {
                Info("No bounded runner history has been captured yet.");
            }
            else
            {
                for (int index = 0; index < selectedHistory.Count; index++)
                {
                    KLEPNeuronRunnerTraceRecord record = selectedHistory[index];
                    KLEPAgentTickTrace trace = record.Trace;
                    string target = EmptyAsDash(trace.Decision.SelectedExecutableId);
                    if (!TraceRecordMatches(record))
                    {
                        continue;
                    }

                    Color old = GUI.backgroundColor;
                    if (index == CurrentHistoryIndex())
                    {
                        GUI.backgroundColor = new Color(0.35f, 0.60f, 0.85f);
                    }
                    else if (record.EffectStatus !=
                             KLEPUnityEffectApplicationStatus.Succeeded)
                    {
                        GUI.backgroundColor = new Color(0.75f, 0.32f, 0.28f);
                    }

                    string row = "Cycle " + record.CycleIndex + "   |   " +
                        "keys " + trace.Decision.KeySnapshot.Facts.Count +
                        "   |   selected " + target + "   |   confidence " +
                        FormatFloat(trace.Confidence) +
                        (trace.Decision.IsPatient ? "   |   PATIENT" : string.Empty);
                    if (GUILayout.Button(row, EditorStyles.miniButton,
                            GUILayout.Height(24f)))
                    {
                        SelectHistory(index);
                    }

                    GUI.backgroundColor = old;
                }
            }
            EndSection();

            if (selectedTrace == null)
            {
                return;
            }

            KLEPDecisionTrace decision = selectedTrace.Decision;
            BeginSection("Selected cycle detail", "Stored execution order");
            Pair("Initial snapshot", SnapshotLabel(decision.InitialKeySnapshot));
            for (int waveIndex = 0;
                 waveIndex < decision.TandemWaves.Count;
                 waveIndex++)
            {
                KLEPTandemWaveTrace wave = decision.TandemWaves[waveIndex];
                EditorGUILayout.Space(3f);
                GUILayout.Label(
                    "Wave " + wave.WaveIndex + "  -  " + wave.Termination,
                    EditorStyles.boldLabel);
                Pair("Input", SnapshotLabel(wave.InputSnapshot));
                Pair("Candidates", wave.Candidates.Count);
                Pair("Executed", wave.Executions.Count);
                Pair("Local state changed", wave.DidLocalStateChange);
                Pair("Output", SnapshotLabel(wave.OutputSnapshot));
                foreach (KLEPExecutableStepTrace step in wave.Executions)
                {
                    DrawCompactStep(step);
                }
            }

            var waveSteps = new HashSet<KLEPExecutableStepTrace>();
            foreach (KLEPTandemWaveTrace wave in decision.TandemWaves)
            {
                foreach (KLEPExecutableStepTrace step in wave.Executions)
                {
                    waveSteps.Add(step);
                }
            }

            GUILayout.Label(
                "Initialization, Solo, and non-wave cancellation steps",
                EditorStyles.boldLabel);
            bool drewNonWaveStep = false;
            foreach (KLEPExecutableStepTrace step in decision.Executions)
            {
                if (waveSteps.Contains(step))
                {
                    continue;
                }

                DrawCompactStep(step);
                drewNonWaveStep = true;
            }

            if (!drewNonWaveStep)
            {
                Info("No execution steps occurred outside the Tandem waves above.");
            }
            EndSection();
        }

        private void DrawAllNeuronLanes()
        {
            BeginSection(
                "Neuron lanes",
                "Rows are independent retained histories. Horizontal placement does not assert a shared world Tick.");
            const int visibleRecordCount = 10;
            for (int laneIndex = 0; laneIndex < runners.Count; laneIndex++)
            {
                KLEPNeuronRunner runner = runners[laneIndex];
                IReadOnlyList<KLEPNeuronRunnerTraceRecord> history =
                    runner == null
                        ? Array.Empty<KLEPNeuronRunnerTraceRecord>()
                        : runner.GetRecentTraceSnapshot();
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(
                    RunnerLabel(runner),
                    laneIndex == selectedRunnerIndex
                        ? EditorStyles.boldLabel
                        : EditorStyles.miniLabel,
                    GUILayout.Width(150f));
                if (history.Count == 0)
                {
                    GUILayout.Label("no retained cycles", EditorStyles.miniLabel);
                }
                else
                {
                    var matchingIndices = new List<int>();
                    for (int recordIndex = 0;
                         recordIndex < history.Count;
                         recordIndex++)
                    {
                        if (TraceRecordMatches(history[recordIndex]))
                        {
                            matchingIndices.Add(recordIndex);
                        }
                    }

                    int start = Math.Max(
                        0,
                        matchingIndices.Count - visibleRecordCount);
                    if (start > 0)
                    {
                        GUILayout.Label("+" + start, EditorStyles.miniLabel,
                            GUILayout.Width(28f));
                    }

                    if (matchingIndices.Count == 0)
                    {
                        GUILayout.Label(
                            "no matching retained cycles",
                            EditorStyles.miniLabel);
                    }

                    for (int matchIndex = start;
                         matchIndex < matchingIndices.Count;
                         matchIndex++)
                    {
                        int recordIndex = matchingIndices[matchIndex];
                        KLEPNeuronRunnerTraceRecord record = history[recordIndex];
                        Color old = GUI.backgroundColor;
                        if (laneIndex == selectedRunnerIndex &&
                            ReferenceEquals(record, selectedRecord))
                        {
                            GUI.backgroundColor = new Color(0.35f, 0.60f, 0.85f);
                        }
                        else if (record.EffectStatus ==
                                 KLEPUnityEffectApplicationStatus.Faulted)
                        {
                            GUI.backgroundColor = new Color(0.85f, 0.30f, 0.27f);
                        }
                        else if (record.EffectStatus ==
                                 KLEPUnityEffectApplicationStatus.NotReached)
                        {
                            GUI.backgroundColor = new Color(0.92f, 0.56f, 0.20f);
                        }

                        if (GUILayout.Button(
                                record.CycleIndex.ToString(
                                    CultureInfo.InvariantCulture),
                                EditorStyles.miniButton,
                                GUILayout.Width(40f)))
                        {
                            SelectRunner(laneIndex);
                            SelectHistory(recordIndex);
                        }

                        GUI.backgroundColor = old;
                    }
                }

                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }

            EndSection();
        }

        private bool TraceRecordMatches(KLEPNeuronRunnerTraceRecord record)
        {
            if (record == null || record.Trace == null)
            {
                return false;
            }

            KLEPDecisionTrace decision = record.Trace.Decision;
            KLEPExecutionFaultTrace fault = decision.Fault;
            return Matches(
                record.CycleIndex.ToString(CultureInfo.InvariantCulture),
                EmptyAsDash(decision.SelectedExecutableId),
                EmptyAsDash(decision.CurrentSoloExecutableId),
                record.Trace.Environment.CanonicalId,
                record.EffectStatus.ToString(),
                record.FaultedSinkId,
                record.FaultExceptionType,
                record.FaultMessage,
                fault == null ? null : fault.ExecutableStableId,
                fault == null ? null : fault.Stage.ToString(),
                fault == null ? null : fault.ExceptionType,
                fault == null ? null : fault.Message);
        }

        private void DrawClockLedger()
        {
            BeginSection("Native clock ledger",
                "Numbers in different rows are not automatically the same instant.");
            Pair("Core cycle", selectedTrace == null
                ? "unavailable"
                : selectedTrace.Decision.CycleIndex.ToString(
                    CultureInfo.InvariantCulture));
            Pair("Core wave", selectedTrace == null
                ? "unavailable"
                : selectedTrace.Decision.KeySnapshot.WaveIndex.ToString(
                    CultureInfo.InvariantCulture));
            Pair("Emotion Tick", selectedProbe == null ||
                 selectedProbe.Emotion == null
                ? "unattached"
                : selectedProbe.Emotion.Tick.ToString(CultureInfo.InvariantCulture));
            Pair("Memory Tick", selectedProbe == null ||
                 selectedProbe.Memory == null
                ? "unattached"
                : selectedProbe.Memory.CurrentTick.ToString(
                    CultureInfo.InvariantCulture));
            Pair("Observer request cycle",
                selectedProbe == null || selectedProbe.Observer == null ||
                selectedProbe.Observer.LastTrace == null ||
                selectedProbe.Observer.LastTrace.Request == null
                    ? "unavailable"
                    : selectedProbe.Observer.LastTrace.Request.CycleIndex.ToString(
                        CultureInfo.InvariantCulture));
            if (selectedProbe != null)
            {
                IReadOnlyList<KLEPObservatoryPublication<
                    Roll4d4.Klep.Memory.KLEPMemoryEthicsRecord>> ethics =
                    selectedProbe.GetEthicsSnapshot();
                Pair("Latest Ethics evaluation Tick", ethics.Count == 0
                    ? "unpublished"
                    : ethics[ethics.Count - 1].NativeTick.ToString(
                        CultureInfo.InvariantCulture));
            }
            EndSection();
        }

        private void DrawProbeStatus()
        {
            BeginSection("Higher-cognition attachment",
                "Plain C# systems require an explicit outward-only probe.");
            if (selectedProbe == null)
            {
                if (selectedNearbyProbe != null)
                {
                    string linkedRunner = selectedNearbyProbe.Runner == null
                        ? "none"
                        : selectedNearbyProbe.Runner.NeuronStableId;
                    Warning(
                        "A probe exists on this GameObject but is not linked to the " +
                        $"selected runner (current link: {linkedRunner}). Its cognition " +
                        "and publications are not attributed to this Neuron.");
                    if (selectedNearbyProbe.Runner == null &&
                        GUILayout.Button(
                            "Link Existing Probe to Selected Runner (scene change)",
                            GUILayout.Height(26f)))
                    {
                        Undo.RecordObject(
                            selectedNearbyProbe,
                            "Link KLEP Observatory Probe");
                        selectedNearbyProbe.ConfigureRunner(selectedRunner);
                        EditorUtility.SetDirty(selectedNearbyProbe);
                        selectedProbe = selectedNearbyProbe;
                    }
                }
                else
                {
                    Info("No KLEPObservatoryProbe is associated with this runner. Core, " +
                        "Agent, Keys, Locks, Executables, Goals, and Unity bindings are " +
                        "still visible. Emotion, Ethics, Memory, exchanges, and custom " +
                        "evidence will remain honestly unattached or unpublished.");
                    if (GUILayout.Button("Add Observatory Probe (scene change)",
                            GUILayout.Height(26f)))
                    {
                        KLEPObservatoryProbe probe =
                            Undo.AddComponent<KLEPObservatoryProbe>(
                                selectedRunner.gameObject);
                        probe.ConfigureRunner(selectedRunner);
                        EditorUtility.SetDirty(probe);
                        selectedProbe = probe;
                        selectedNearbyProbe = probe;
                    }
                }
            }
            else
            {
                Pair("Probe", HierarchyPath(selectedProbe.transform));
                Pair("Runner link", selectedProbe.Runner == null
                    ? "missing"
                    : selectedProbe.Runner.NeuronStableId);
                Pair("Observer", selectedProbe.Observer == null
                    ? "unattached"
                    : selectedProbe.Observer.StableId + " @ " +
                      selectedProbe.Observer.Version);
                Pair("Emotion", selectedProbe.Emotion == null
                    ? "unattached"
                    : selectedProbe.Emotion.Configuration.AxisXName + " / " +
                      selectedProbe.Emotion.Configuration.AxisYName);
                Pair("Memory", selectedProbe.Memory == null
                    ? "unattached"
                    : selectedProbe.Memory.OwnerId);
            }
            EndSection();
        }

        private void DrawReportTab()
        {
            string report = BuildReport();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Copy selected Core report",
                    GUILayout.Height(28f)))
            {
                EditorGUIUtility.systemCopyBuffer = report;
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label("Read-only selected-cycle projection", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(4f);
            EditorGUILayout.SelectableLabel(
                report,
                EditorStyles.textArea,
                GUILayout.ExpandHeight(true));
        }

        private string BuildReport()
        {
            var text = new StringBuilder();
            text.AppendLine("KLEP OBSERVATORY CORE REPORT");
            text.Append("Neuron: ").AppendLine(
                selectedRunner == null
                    ? "<none>"
                    : EmptyAsDash(selectedRunner.NeuronStableId));
            text.Append("Unity object: ").AppendLine(
                selectedRunner == null
                    ? "<none>"
                    : HierarchyPath(selectedRunner.transform));
            text.Append("Host state: ").AppendLine(
                selectedRunner == null
                    ? "unavailable"
                    : selectedRunner.IsFaulted
                        ? "faulted"
                        : selectedRunner.IsInitialized
                            ? "initialized"
                            : "not initialized");

            if (selectedTrace == null)
            {
                text.AppendLine("Decision: no retained completed cycle");
                return text.ToString();
            }

            KLEPDecisionTrace decision = selectedTrace.Decision;
            text.Append("Core cycle: ").AppendLine(
                decision.CycleIndex.ToString(CultureInfo.InvariantCulture));
            text.Append("Selected: ").AppendLine(
                EmptyAsDash(decision.SelectedExecutableId));
            text.Append("Current Solo: ").AppendLine(
                EmptyAsDash(decision.CurrentSoloExecutableId));
            text.Append("Patient: ").AppendLine(decision.IsPatient.ToString());
            text.Append("Environment: ").AppendLine(
                selectedTrace.Environment.CanonicalId);
            text.Append("Confidence: ").AppendLine(
                FormatFloat(selectedTrace.Confidence));
            text.Append("Unity sink phase: ").AppendLine(
                selectedRecord == null
                    ? "outcome not retained"
                    : selectedRecord.EffectStatus.ToString());
            if (selectedRecord != null &&
                !string.IsNullOrEmpty(selectedRecord.FaultMessage))
            {
                text.Append("Host-phase fault: ")
                    .Append(selectedRecord.FaultExceptionType)
                    .Append(": ")
                    .AppendLine(selectedRecord.FaultMessage);
            }
            text.AppendLine();
            text.AppendLine("KEYS");
            foreach (KLEPKeyFact fact in decision.KeySnapshot.Facts)
            {
                text.Append("- ").Append(fact.Scope).Append(':')
                    .Append(fact.KeyId.Value)
                    .Append(" #").Append(fact.OccurrenceId)
                    .Append(" lifetime=").Append(fact.Lifetime)
                    .Append(" issued=").Append(fact.IssuedTick)
                    .Append(" activated=").Append(fact.ActivatedTick)
                    .Append(" source=").Append(fact.SourceId)
                    .Append(" payload=").AppendLine(FormatPayload(fact.Payload));
            }

            text.AppendLine();
            text.AppendLine("CANDIDATES");
            foreach (CandidateEvaluation candidate in decision.Candidates)
            {
                text.Append("- ").Append(candidate.StableId)
                    .Append(" eligible=").Append(candidate.IsEligible)
                    .Append(" score=")
                    .Append(candidate.Score.HasValue
                        ? FormatFloat(candidate.Score.Value)
                        : "not scored")
                    .Append(" reason=").AppendLine(candidate.Reason);
            }

            text.AppendLine();
            text.AppendLine("EXECUTABLE STATES");
            foreach (KLEPExecutableRuntimeSnapshot state in decision.ExecutableStates)
            {
                AppendRuntimeReport(text, state, "- ");
            }

            text.AppendLine();
            text.AppendLine("CLOCKS ARE NATIVE TO EACH SUBSYSTEM; THIS REPORT DOES NOT ASSERT GLOBAL SIMULTANEITY.");
            return text.ToString();
        }

        private static void AppendRuntimeReport(
            StringBuilder text,
            KLEPExecutableRuntimeSnapshot state,
            string prefix)
        {
            text.Append(prefix).Append(state.ExecutableStableId)
                .Append(" state=").Append(state.State)
                .Append(" run=").Append(state.RunIndex)
                .Append(" mode=").Append(state.ExecutionMode)
                .AppendLine();
            if (state.Goal == null)
            {
                return;
            }

            foreach (KLEPGoalLayerRuntimeSnapshot layer in state.Goal.Layers)
            {
                foreach (KLEPGoalChildRuntimeSnapshot child in layer.Children)
                {
                    AppendRuntimeReport(text, child.Runtime, prefix + "  ");
                }
            }
        }

        private void ResolveSelectedEvidence()
        {
            selectedRunner = selectedRunnerIndex >= 0 &&
                             selectedRunnerIndex < runners.Count
                ? runners[selectedRunnerIndex]
                : null;
            selectedNearbyProbe = selectedRunner == null
                ? null
                : selectedRunner.GetComponent<KLEPObservatoryProbe>();
            selectedProbe = FindProbe(selectedRunner);
            selectedHistory = selectedRunner == null
                ? Array.Empty<KLEPNeuronRunnerTraceRecord>()
                : selectedRunner.GetRecentTraceSnapshot();
            selectedRecord = null;
            selectedTrace = null;

            if (selectedHistory.Count > 0)
            {
                if (followLatest)
                {
                    frozenRecord = null;
                    selectedRecord = selectedHistory[selectedHistory.Count - 1];
                }
                else
                {
                    frozenRecord ??= selectedHistory[selectedHistory.Count - 1];
                    selectedRecord = frozenRecord;
                }

                selectedTrace = selectedRecord.Trace;
                return;
            }

            if (!followLatest && frozenRecord != null)
            {
                selectedRecord = frozenRecord;
                selectedTrace = frozenRecord.Trace;
                return;
            }

            if (selectedRunner != null && selectedRunner.Agent != null &&
                selectedRunner.Agent.LastTrace != null &&
                selectedRunner.Agent.LastTrace.Decision.CycleIndex > 0)
            {
                selectedTrace = selectedRunner.Agent.LastTrace;
            }
        }

        private int CurrentHistoryIndex()
        {
            if (selectedHistory.Count == 0)
            {
                return -1;
            }

            if (followLatest || frozenRecord == null)
            {
                return selectedHistory.Count - 1;
            }

            for (int index = 0; index < selectedHistory.Count; index++)
            {
                if (ReferenceEquals(selectedHistory[index], frozenRecord))
                {
                    return index;
                }
            }

            return -1;
        }

        private void SelectHistory(int index)
        {
            if (selectedHistory.Count == 0)
            {
                return;
            }

            int selectedIndex = Mathf.Clamp(
                index,
                0,
                selectedHistory.Count - 1);
            followLatest = selectedIndex == selectedHistory.Count - 1;
            frozenRecord = followLatest ? null : selectedHistory[selectedIndex];
            Repaint();
        }

        private void RefreshRunners(bool force)
        {
            if (!force && EditorApplication.timeSinceStartup < nextDiscoveryTime)
            {
                return;
            }

            KLEPNeuronRunner preserve = selectedRunner;
            KLEPNeuronRunner[] found = Object.FindObjectsByType<KLEPNeuronRunner>(
                FindObjectsInactive.Include);
            Array.Sort(found, CompareRunners);
            runners.Clear();
            runners.AddRange(found);

            selectedRunnerIndex = -1;
            for (int index = 0; index < runners.Count; index++)
            {
                if (ReferenceEquals(runners[index], preserve))
                {
                    selectedRunnerIndex = index;
                    break;
                }
            }

            if (selectedRunnerIndex < 0 && runners.Count > 0)
            {
                selectedRunnerIndex = 0;
                frozenRecord = null;
                followLatest = true;
            }

            nextDiscoveryTime = EditorApplication.timeSinceStartup + 1d;
        }

        private void SelectRunner(int index)
        {
            selectedRunnerIndex = Mathf.Clamp(index, 0, runners.Count - 1);
            frozenRecord = null;
            followLatest = true;
            contentScroll = Vector2.zero;
            ResolveSelectedEvidence();
        }

        private static int CompareRunners(
            KLEPNeuronRunner left,
            KLEPNeuronRunner right)
        {
            int stable = StringComparer.Ordinal.Compare(
                left == null ? string.Empty : left.NeuronStableId,
                right == null ? string.Empty : right.NeuronStableId);
            return stable != 0
                ? stable
                : StringComparer.Ordinal.Compare(
                    left == null ? string.Empty : HierarchyPath(left.transform),
                    right == null ? string.Empty : HierarchyPath(right.transform));
        }

        private static KLEPObservatoryProbe FindProbe(KLEPNeuronRunner runner)
        {
            if (runner == null)
            {
                return null;
            }

            KLEPObservatoryProbe direct =
                runner.GetComponent<KLEPObservatoryProbe>();
            if (direct != null && ReferenceEquals(direct.Runner, runner))
            {
                return direct;
            }

            KLEPObservatoryProbe[] probes =
                Object.FindObjectsByType<KLEPObservatoryProbe>(
                    FindObjectsInactive.Include);
            foreach (KLEPObservatoryProbe probe in probes)
            {
                if (probe != null && ReferenceEquals(probe.Runner, runner))
                {
                    return probe;
                }
            }

            return null;
        }

        private static string RunnerLabel(KLEPNeuronRunner runner)
        {
            if (runner == null)
            {
                return "<missing>";
            }

            return string.IsNullOrWhiteSpace(runner.NeuronStableId)
                ? runner.name + " [no stable ID]"
                : runner.NeuronStableId;
        }

        private static string HierarchyPath(Transform transform)
        {
            if (transform == null)
            {
                return "<destroyed>";
            }

            var names = new List<string>();
            Transform current = transform;
            while (current != null)
            {
                names.Add(current.name);
                current = current.parent;
            }

            names.Reverse();
            return string.Join("/", names);
        }

        private void BeginSection(string title, string subtitle = null)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label(title, EditorStyles.boldLabel);
            if (!string.IsNullOrEmpty(subtitle))
            {
                GUILayout.Label(subtitle, EditorStyles.wordWrappedMiniLabel);
            }
        }

        private void EndSection()
        {
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(4f);
        }

        private static void Pair(string label, object value)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(label, EditorStyles.miniLabel, GUILayout.Width(172f));
            GUILayout.Label(
                value == null ? "-" : Convert.ToString(
                    value,
                    CultureInfo.InvariantCulture),
                EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndHorizontal();
        }

        private static void Metric(string label, string value)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox,
                GUILayout.MinWidth(88f));
            GUILayout.Label(value, EditorStyles.boldLabel);
            GUILayout.Label(label, EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();
        }

        private static void Info(string message)
        {
            EditorGUILayout.HelpBox(message, MessageType.Info);
        }

        private static void Warning(string message)
        {
            EditorGUILayout.HelpBox(message, MessageType.Warning);
        }

        private bool Matches(params string[] values)
        {
            return KLEPObservatoryText.Matches(search, values);
        }

        private static string FormatFloat(double value)
        {
            return KLEPObservatoryText.FormatFloat(value);
        }

        private static string EmptyAsDash(string value)
        {
            return string.IsNullOrEmpty(value) ? "-" : value;
        }

        private static string SnapshotLabel(KLEPKeySnapshot snapshot)
        {
            return "Tick " + snapshot.Tick + " / wave " + snapshot.WaveIndex +
                " / " + snapshot.Facts.Count + " facts";
        }

        private static string FormatPayload(KLEPKeyPayload payload)
        {
            return KLEPObservatoryText.FormatPayload(payload);
        }

        private static void DrawCompactStep(KLEPExecutableStepTrace step)
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            GUILayout.Label(step.Kind.ToString(), GUILayout.Width(82f));
            GUILayout.Label(step.ExecutableStableId, EditorStyles.boldLabel,
                GUILayout.MinWidth(150f));
            GUILayout.Label("run " + step.Result.RunIndex, GUILayout.Width(58f));
            GUILayout.Label(step.State.ToString(), GUILayout.Width(78f));
            GUILayout.Label(step.ExitReason.HasValue
                ? step.ExitReason.Value.ToString()
                : "-", GUILayout.Width(88f));
            GUILayout.Label(step.Outputs.Count + " outputs", GUILayout.Width(70f));
            EditorGUILayout.EndHorizontal();
        }

        private static void DrawBadge(string label, Color color)
        {
            Color old = GUI.backgroundColor;
            GUI.backgroundColor = color;
            GUILayout.Label(label, EditorStyles.miniButton,
                GUILayout.Width(184f));
            GUI.backgroundColor = old;
        }

        private static void DrawEffectStatusBadge(
            KLEPUnityEffectApplicationStatus status)
        {
            switch (status)
            {
                case KLEPUnityEffectApplicationStatus.Succeeded:
                    DrawBadge(
                        "UNITY SINK PHASE OK",
                        new Color(0.30f, 0.70f, 0.42f));
                    break;
                case KLEPUnityEffectApplicationStatus.Faulted:
                    DrawBadge(
                        "UNITY SINK PHASE FAULTED",
                        new Color(0.85f, 0.30f, 0.27f));
                    break;
                default:
                    DrawBadge(
                        "UNITY SINKS NOT REACHED",
                        new Color(0.92f, 0.56f, 0.20f));
                    break;
            }
        }

        private static void DrawHorizontalBar(
            float value,
            float maximum,
            Color color,
            string label,
            bool signed = false)
        {
            Rect rect = GUILayoutUtility.GetRect(100f, 18f,
                GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, new Color(0f, 0f, 0f, 0.22f));
            float normalized = maximum <= 0f
                ? 0f
                : signed
                    ? Mathf.Clamp(value / maximum, -1f, 1f)
                    : Mathf.Clamp01(value / maximum);
            Rect fill = signed
                ? normalized >= 0f
                    ? new Rect(rect.center.x, rect.y, rect.width * 0.5f * normalized, rect.height)
                    : new Rect(
                        rect.center.x + rect.width * 0.5f * normalized,
                        rect.y,
                        rect.width * -0.5f * normalized,
                        rect.height)
                : new Rect(rect.x, rect.y, rect.width * normalized, rect.height);
            EditorGUI.DrawRect(fill, color);
            if (signed)
            {
                EditorGUI.DrawRect(
                    new Rect(rect.center.x, rect.y, 1f, rect.height),
                    new Color(0.75f, 0.75f, 0.75f, 0.55f));
            }

            GUI.Label(rect, label, EditorStyles.centeredGreyMiniLabel);
        }

        private static void DrawVectorGraph(
            Rect rect,
            KLEPEmotionVector current,
            IReadOnlyList<KLEPEmotionSnapshot> history)
        {
            EditorGUI.DrawRect(rect, new Color(0.08f, 0.09f, 0.11f, 0.75f));
            EditorGUI.DrawRect(
                new Rect(rect.center.x, rect.y, 1f, rect.height),
                new Color(0.65f, 0.65f, 0.65f, 0.45f));
            EditorGUI.DrawRect(
                new Rect(rect.x, rect.center.y, rect.width, 1f),
                new Color(0.65f, 0.65f, 0.65f, 0.45f));

            if (history != null)
            {
                for (int index = 0; index < history.Count; index++)
                {
                    float fade = history.Count <= 1
                        ? 0.45f
                        : Mathf.Lerp(0.12f, 0.55f,
                            (float)index / (history.Count - 1));
                    DrawVectorPoint(rect, history[index].Position,
                        new Color(0.35f, 0.72f, 0.95f, fade), 4f);
                }
            }

            DrawVectorPoint(rect, current, new Color(1f, 0.75f, 0.22f), 8f);
            GUI.Label(new Rect(rect.x + 4f, rect.y + 2f, 30f, 16f), "+Y",
                EditorStyles.miniLabel);
            GUI.Label(new Rect(rect.xMax - 24f, rect.center.y + 2f, 22f, 16f),
                "+X", EditorStyles.miniLabel);
        }

        private static void DrawVectorPoint(
            Rect graph,
            KLEPEmotionVector value,
            Color color,
            float size)
        {
            float x = Mathf.Lerp(graph.x, graph.xMax,
                Mathf.InverseLerp(-1f, 1f, value.X));
            float y = Mathf.Lerp(graph.yMax, graph.y,
                Mathf.InverseLerp(-1f, 1f, value.Y));
            EditorGUI.DrawRect(
                new Rect(x - (size * 0.5f), y - (size * 0.5f), size, size),
                color);
        }

        private static void DrawPublicationClock<T>(
            KLEPObservatoryPublication<T> publication)
            where T : class
        {
            GUILayout.Label(
                "capture #" + publication.CaptureSequence + "  |  " +
                publication.NativeClock + " " + publication.NativeTick,
                EditorStyles.miniLabel);
        }
    }
}
