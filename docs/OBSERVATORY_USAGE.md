# Using the KLEP Observatory

Open the window from **KLEP > Observatory** in the Unity Editor.

Every loaded `KLEPNeuronRunner` appears automatically. Core evidence needs no
extra component: after Play Mode begins and a runner completes Ticks, the
window can show its Neuron, Keys, Lock reasoning, Tandem waves, Executables,
Goals, lifecycle, Agent confidence, learning, guidance, Unity bindings, and
effect-application outcome.

The Timeline begins with one independent retained lane per discovered Neuron;
the rows are not aligned to an invented global clock. `UNITY SINK PHASE OK`
means the configured sink phase did not fault. It does not claim a sink existed
or that a physical world effect occurred.

Use **CORE LIVE** to follow the newest retained cycle. Click a Timeline row or
use **Older/Newer** to hold a prior cycle as **CORE FROZEN**. A held immutable
record does not silently move when the runner's bounded history evicts it. The
text filter applies across the active tab. The Core Report tab produces a
selectable and copyable projection of the selected Core evidence; higher-system
evidence remains available in its dedicated tabs.

## Higher-cognition systems

`KLEPEmotion`, `KLEPMemory`, and `KLEPObserver` are plain C# objects. Unity
cannot discover those objects from a scene hierarchy. Add a
`KLEPObservatoryProbe` beside the runner, then let the project host attach the
same runtime instances it already owns:

```csharp
observatory.ConfigureRunner(runner);
observatory.AttachObserver(observer);
observatory.AttachEmotion(emotion);
observatory.AttachMemory(memory);
```

The Overview tab has an explicit **Add Observatory Probe (scene change)**
button. Ordinary viewing never changes the scene. Runtime references are not
serialized, so the host must attach them again whenever it creates or restores
the higher-cognition state.

The probe has no `Update` or `FixedUpdate`. Attachment does not Tick or transfer
ownership of anything.

## Publish completed evidence

Ethics, Key exchange, Key request, and actual recall operations return immutable
results but do not retain a global log. Publish a result after project code has
already produced it:

```csharp
KLEPEthicsEvaluation<MyContext> evaluation = ethics.Evaluate(request);
observatory.PublishEthics(evaluation);

KLEPKeyExchangeResult exchange = PerformProjectExchange();
observatory.PublishKeyExchange(exchange, "WorldTick", worldTick);

KLEPKeyRequest keyRequest = CreateProjectKeyRequest();
observatory.PublishKeyRequest(keyRequest, "WorldTick", worldTick);

KLEPMemoryRecallResult recall = memory.Recall(cue);
observatory.PublishMemoryRecall(recall);
```

Key exchanges may involve independently clocked Neurons, and publication can
happen after the operation. The probe therefore requires an explicit clock name
and Tick for every exchange and request; it never substitutes the selected
runner's cycle for the event's actual time.

Publishing copies a generic Ethics evaluation into its non-generic immutable
record. Other immutable result objects are retained directly. Publication does
not perform the Ethics evaluation, Key operation, or recall.

## Project-specific behavior evidence

Core traces expose symbolic Sensor/Router/Action truth. A project may optionally
publish additional read-only world evidence without teaching the Observatory a
domain-specific schema:

```csharp
observatory.PublishEvidence(
    new KLEPObservatoryEvidence(
        "Combat",
        "zombie.attack-controller",
        "Applied attack intent",
        new[]
        {
            new KLEPObservatoryField("target", targetId),
            new KLEPObservatoryField("damage", damage.ToString())
        }),
    "WorldTick",
    worldTick);
```

Fields are presentation evidence only. They cannot become Keys, open Locks, add
score, select behavior, or claim that a Unity effect happened unless the project
publishes that fact after the effect.

## Native clocks

The Observatory deliberately keeps these clocks separate:

- `CoreCycle` and Tandem wave;
- Observer request cycle;
- `EmotionTick`;
- `EthicsEvaluationTick`;
- `MemoryTick`; and
- project clocks such as `WorldTick`.

Probe capture number is receipt order only. Equal numeric Ticks from different
rows are not automatically simultaneous. Multiple Neurons remain separate
Timeline lanes until a future approved world coordinator supplies shared timing
evidence.

## Retention and limits

- A runner retains 128 completed cycles by default, configurable from 1 to
  1024 with `diagnosticHistoryCapacity` in its Inspector.
- A probe retains 128 items per publication stream by default, configurable
  from 1 to 1024.
- Eviction is oldest-first and changes no Core, Agent, Emotion, or Memory state.
- The history is not save data. It resets with the runtime unless project code
  deliberately creates its own export or persistence layer.
- The window does not automatically instrument arbitrary custom behavior.
- The viewer never calls Tick, Advance, Observe, Evaluate, Recall, or a Key
  operation to refresh itself.

For the exact safety and evidence rules, see `OBSERVATORY_CONTRACT.md`.
