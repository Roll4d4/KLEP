# KLEP Observatory contract

This contract defines the first universal, read-only KLEP evidence viewer. Its
job is to make existing system truth legible. It is not a Planner, Observer,
debug command console, persistence format, global clock, or second execution
path.

## Coverage

The Observatory may display:

- Neuron cycles, patient/current-Solo state, Tandem waves, and faults;
- Key definitions, exact occurrences, payloads, provenance, lifetime, and
  initial/final snapshots;
- Validation and Execution Lock groups, expression paths, and stored results;
- Executable definitions, eligibility, score composition, lifecycle, outputs,
  and recursively owned Goal progress;
- Agent environment identity, familiarity, confidence, Q evidence, learning,
  guidance request, prepared advice, and advice application;
- Observer evidence, holistic target values, direction, and abstention;
- Emotion position, velocity, friction result, influences, and bounded history;
- explicitly published Ethics judgments and complete copied rule traces;
- Memory heat, working/archive/indelible state, transitions, episodes, projector
  frequencies, emotional consequences, and explicitly published recall use;
- explicitly published Key Copy/Give/Take/Trade results and Key requests;
- runner-owned Unity Sensors, Executable providers, Tick sinks, and optional
  project-authored diagnostic evidence.

An unavailable system is shown as unattached or unpublished. The viewer must
not infer, reconstruct, or manufacture missing evidence.

## Frozen Core evidence

One `KLEPDecisionTrace` freezes its runtime evidence at the same boundary as
its Key, Lock, score, and execution evidence. `ExecutableStates` contains every
committed root in ordinal stable-ID order. A Goal state recursively contains
its authored layers, child runtime states, current layer, completion, activation
Key identity, and last child results.

The projection may retain immutable definitions and results. It must not retain
or expose `KLEPExecutableRuntime`, raw exception objects, lifecycle callbacks,
Key stores, registries, pending mutations, or another authority-bearing handle.
Capturing it does not reevaluate Locks, calculate a new score, invoke behavior
code, or advance a Goal.

## Bounded runner history

`KLEPNeuronRunner` retains a configurable bounded chronological window of
completed and faulted Agent traces. Each runner record also states whether the
Unity Tick-sink phase succeeded, faulted, or was never reached because the
Agent/Core attempt faulted first. A successful sink phase does not claim that a
sink existed or that a world effect occurred. When a sink faults, the Core trace
and the separate Unity sink failure are both evidence; neither may overwrite
the other.

The Observatory polls this history. It is never installed as an
`IKLEPAgentTickSink`, because that channel is effect-critical and a failure there
correctly latches the runner.

History is diagnostic retention, not long-term Memory or save data. Eviction
does not alter Agent learning, KLEPMemory, or current Core state.

## Higher-cognition attachment

Emotion, Memory, and Observer are plain runtime objects rather than Unity scene
objects. A `KLEPObservatoryProbe` explicitly groups those references with one
runner. The probe may also retain bounded immutable publications for:

- generic Ethics evaluations flattened to `KLEPMemoryEthicsRecord`;
- Key exchange results;
- Key requests;
- actual Memory recall results; and
- optional project-owned string evidence.

The probe has no `Update` or `FixedUpdate`. Attaching a reference does not claim
ownership of that subsystem. Publishing records a result that the caller
already produced; it never performs the underlying operation.

## Clock truth

There is no approved universal KLEP clock. The following remain independent:

- Neuron Core cycle and Tandem wave;
- Agent/Observer request cycle;
- Emotion Tick;
- Ethics evaluation Tick;
- Memory Tick; and
- any project/world clock supplied with diagnostic evidence.

Each publication keeps its native clock name and value. Probe capture sequence
records only the order in which the probe received publications. Equal numbers
on different clocks do not imply simultaneity, and different numbers do not
prove temporal separation.

Several Neurons are displayed as separate lanes unless a future approved world
coordinator supplies a shared boundary.

## Editor safety

The Editor window may discover runners and probes, select a retained cycle,
freeze live following, filter stored evidence, draw graphs, and copy a textual
report. Those presentation actions do not affect runtime truth.

The viewer must not call any of the following to refresh itself:

- `KLEPNeuron.Tick`, `KLEPAgent.Tick`, or `KLEPNeuronRunner.TickOnce`;
- Executable lifecycle callbacks or Goal advancement;
- Lock evaluation or score evaluation for a historical frame;
- Observer `Observe`;
- Ethics `Evaluate`;
- Emotion `Advance`;
- Memory `Tick` or `Recall`; or
- Key mutation or exchange operations.

The only scene mutation offered by the window is an explicit user-clicked
convenience action to add/configure an Observatory probe. Ordinary discovery,
rendering, filtering, freezing, and report copying remain read-only.

## Determinism and failure

Identical retained snapshots must format and filter identically. Search and
presentation ordering use ordinal identities or already-authored trace order.
The viewer does not catch a subsystem fault and reinterpret it as success.

Editor rendering failure must not become a runtime Tick dependency. Missing,
destroyed, or unattached Unity objects are displayed as evidence gaps.

## Non-goals

This slice does not define:

- a synchronized multi-Neuron world timeline;
- remote telemetry or networking;
- save/load for diagnostic history;
- a runtime player HUD;
- editable graph authoring;
- hypothetical Lock or Planner simulation;
- automatic instrumentation of arbitrary project behavior; or
- behavioral authority for Emotion, Ethics, Memory, or diagnostics.
