# KLEP working agreements

## Product objective

KLEP is a deterministic, inspectable symbolic behavior toolkit for developers
and scientists. Preserve its distinctive Neuron, Key/Lock, Executable, and
observer-influence concepts while reducing accidental complexity.

## Authority order

1. approved entries in docs/DECISIONS.md
2. docs/KLEP_CONSTITUTION.md and docs/BEHAVIORAL_CONTRACTS.md
3. approved CoreContract tests
4. LegacyObserved tests from the selected active-project variants
5. Concept.txt and public documentation as intent evidence
6. the broken public implementation as archaeological evidence

When these disagree, stop and report the conflict. Do not silently choose.

## Protected semantics

- Neuron responsibilities and decision-cycle ordering
- Key identity, value, lifetime, visibility, duplication, and consumption
- Lock truth rules, grouping, and latching behavior
- Executable eligibility, scoring, lifecycle, completion, failure, and cleanup
- The boundary between observer influence and local execution

Do not rename, combine, split, or change protected semantics without an approved
decision entry. Do not infer intended behavior solely from broken code.

## Boundaries

- Never edit the legacy checkout.
- Never edit KLEP copies inside active projects while harvesting behavior.
- Never delete or disable behavior merely to make a build pass.
- Do not add planners, learning, memory, persistence, networking, ethics,
  emotions, visualization, or editor graph systems to Core unless the current
  phase explicitly requests them.
- Do not add production dependencies without approval.
- Do not put UnityEditor references in runtime code.
- Do not use mutable ScriptableObjects as shared runtime state.
- Lock evaluation and candidate scoring must not mutate runtime state.
- Filter eligibility before scoring or applying observer/learned influence.
- Observer influence may rank eligible behavior; it may never make invalid
  behavior eligible.
- Make time and randomness injectable. Core behavior must be deterministic when
  given identical inputs, time, and random seed.
- One task may change only the paths and concepts explicitly placed in scope.

## Working method

- For planning, diagnosis, or review requests: inspect and report; do not edit.
- For implementation requests: make only the requested local changes and run
  non-destructive validation.
- Before touching a protected semantic, cite the relevant contract and tests.
- If behavior is ambiguous, add it to the open-question list and stop before
  implementation.
- Use small vertical slices. Avoid repository-wide rewrites.
- Report changed, unchanged, uncertain, validation performed, and remaining risk.

## Completion

A phase is complete only when its acceptance criteria and tests pass. Compilation
alone does not prove behavioral compatibility. Clearly separate compile,
headless-test, and Unity play-mode evidence.
