# KLEP zombie test

## Run it

Open `Assets/Scenes/KLEPZombieTest.unity` and press Play. The checked-in scene
contains one bootstrap component that creates a green zombie, red KLEP-driven
target, ground, camera, light, and live trace HUD. The menu `KLEP > Open Zombie Test
Scene` opens it; `KLEP > Rebuild Zombie Test Scene` regenerates only this demo.

Move the red target with W/A/S/D and point the mouse at the ground to face it.
W and S move along that facing; A and D strafe. The white marker shows the
forward direction chosen from MouseAim. Press R at any time to restart the
showcase.

Expected sequence:

1. The target's Ground, Keyboard, and Mouse Sensors sample external state.
2. Their pure Tandem behaviors publish Ground, held direction Keys, and one
   immutable MouseAim XYZ occurrence.
3. Ground plus MouseAim runs one Player Locomotion Solo. Its sink rotates first,
   then applies normalized actor-local movement at `0.08` world units per Tick.
4. After the target effect is synchronized, the zombie's Ground, eight-ray
   edge ring, and Enemy Sensors publish their copied observations.
5. With no human and full ground support, the Wander Router publishes a
   deterministic heading and Goal Wander runs its owned Wander action.
6. EnemyDetected opens Goal Eat Human at score `50` while Wander remains an
   eligible score-`10` baseline. Eat Human strictly interrupts it, and its one
   `AnyCanFire` layer checks Attack first, then Move.
7. While distance is greater than `1.5`, Attack is blocked and the Running Move
   child advances the zombie `0.04` world units after that Tick.
8. At distance `1.5` or less, Attack succeeds first and its post-Tick sink
   applies one damage.
9. Missing ring support publishes EdgeDanger. It closes Eat Human and Wander,
   opens Goal Avoid Edge at score `100`, and its Running child steps inward.
10. The target has one health, turns gray, and stops being detected. The zombie
    returns to Wander rather than remaining Patient while it is grounded.

The demo temporarily caps its host to 15 frames/Ticks per second so the full
sequence takes several seconds and can be watched. It restores the prior frame
rate and v-sync settings when Play Mode ends. The HUD retains the last applied
Unity effect, so the final attack remains visible after the Agent becomes Patient.

The two HUD panels expose both Neurons. They show each Tick, Ground, current
Goal, active owned child, applied effect, final Key snapshot, ring support mask,
and raw WASD/Mouse observations. The Editor Observatory provides the deeper
recursive Lock and Goal trace; the runtime HUD remains available in an itch
player build.

## Neutral higher-cognition attachment

Each runtime-created unit also owns one `KLEPZombieCognitionSource` and outward-
only `KLEPObservatoryProbe`. The bootstrap configures both while the unit is
inactive, before the runner's `Awake`, and the runner discovers and injects the
source's Observer during Agent construction. The source exposes its Emotion,
Memory, Observer, probe, and build count for inspection.

This is intentionally a construction scaffold, not a Humans-versus-Zombies
morality. Its Ethics evaluator has zero rules and zero bias; its Memory and
Emotion evidence policies always abstain. Consequently the Observer publishes
no polish and deterministic local selection is unchanged. The source also does
not fabricate causal experiences merely to populate diagnostics: Emotion and
Memory remain at their initial clocks until a later project host supplies real
context and completed causal moments.

## Symbolic data

All eleven demo Keys are Local `OneCycle` facts:

- Ground: presence only;
- EnemyDetected: one occurrence per hostile;
- MoveTarget: exactly one nearest hostile outside attack range;
- AttackTarget: exactly one nearest hostile inside attack range;
- EdgeDanger: one incomplete-support bitmask plus copied local avoidance vector;
- WanderDirection: one deterministic local direction and heading ordinal;
- W, A, S, and D: presence only while that direction is held;
- MouseAim: one immutable finite `worldX`, `worldY`, `worldZ` payload.

Enemy/target payload fields are `entityId`, `teamId`, `distance`, `positionX`,
`positionY`, and `positionZ`. A sensor sample is copied and sorted by ordinal
entity ID. The Router selects lowest distance, then ordinal entity ID. Several
colliders on one entity do not create several facts.

There is no payload mutation in this reactive chain because every sampled and
derived fact is recreated for one Tick. Persistent Health or ChosenTarget facts
would still be changed by replacing one exact fact with a new immutable payload.

## Unity boundary

Each `KLEPNeuronRunner` still owns the sample/Tick/effect boundary:

```text
sample owned observation sources
          -> exactly one KLEPAgent.Tick
          -> apply every registered post-Tick effect sink
```

Both demo runners have automatic Tick disabled. The demo bootstrap is the
explicit world host and advances them in this order:

```text
sync prior transforms
    -> target Runner TickOnce
    -> sync target transform
    -> zombie Runner TickOnce
```

This makes cross-Neuron visibility deterministic instead of relying on Unity's
relative component `Update` order or physics auto-sync. Registered executable
providers and effect sinks must remain active. The Runner
fails before `KLEPAgent.Tick` if one is disabled or destroyed. If a sink faults
after Core advances, the Runner latches automatic ticking off so the queued Core
outcome cannot be learned on a later boundary. A target that somehow vanishes
after synchronous sampling faults instead of recording a successful no-op effect.

Move, Attack, Player Locomotion, Sensors, Executables, Agent, and Neuron have no
independent Update/FixedUpdate path. Movement uses units per Tick and does not
read `Time.deltaTime`. The Input System dependency is confined to the demo's
keyboard and mouse observation sources; the production KLEP package remains
device-agnostic.

The test resolver is intentionally narrow. `KLEPEnemySensor` owns a map for its
latest scene sample, and `KLEPZombieController` holds an explicit reference to
that sensor. Core receives only text handles and scalar payloads. No Transform,
GameObject, static registry, Key Manager, or SLASH bridge enters Core.

## Deferred

- generic spawned entity IDs and cross-scene registry ownership;
- animation timing and attack cooldowns;
- damage represented as cross-neuron Health-Key exchange;
- project-owned Humans-versus-Zombies Ethics rules and factual causal-episode
  extraction for the neutral cognition scaffold;
- outcome feedback for delayed effects, where an attack animation should remain
  Running until Unity confirms the hit rather than treating intent as completion;
- navigation/pathfinding around obstacles;
- a Persistent ChosenTarget policy.
