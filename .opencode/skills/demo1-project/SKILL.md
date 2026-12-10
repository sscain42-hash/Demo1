---
name: Demo1 Project
description: Work inside the Demo1 Unity action-combat game (Unity 6, URP, Input System, player FSM, combo/parry/damage systems, NodeCanvas enemy AI, sword trails/VFX). Use when editing C# in Assets/Scripts, adding player states, attacks, combo data, parry/damage logic, enemy behaviour, effects, or tuning combat feel in this repository.
---

# Demo1 — Unity action-combat project

Third-person sword action game (DMC / Wuthering Waves style): combo engine, parry,
lock-on, hit-stop, sword-trail VFX, NodeCanvas FSM/behaviour-tree enemies.

Read `references/architecture.md` for the full folder/type map before large refactors.

## Quick facts

- Unity **6000.4.11f1**, URP 17.4, Input System 1.19, Cinemachine 3.1.5,
  Newtonsoft JSON 3.2.2, NaughtyAttributes.
- Gameplay code lives in `Assets/Scripts/**` and compiles into the default
  **Assembly-CSharp** (there are no `.asmdef` files for game code — third-party
  packages ship their own).
- Main scene: `Assets/Scenes/SampleScene.unity`.
- NodeCanvas is vendored at `Assets/ParadoxNotion`; graphs are in
  `Assets/BehaviourTree` (`.asset`), BT tasks in `Assets/Scripts/Task`.
- Unity MCP package (`com.ivanmurzak.unity.mcp` + extensions) is installed;
  skills for it live in `.claude/skills`.

## Hard rules

1. Never edit generated or ignored paths: `Library/`, `Temp/`, `Logs/`, `obj/`,
   `.vs/`, `ProfilerCaptures/`, `UserSettings/`, and the `*.csproj` / `*.slnx`
   files generated at the repo root.
2. Do not modify third-party content: `Assets/ParadoxNotion`,
   `Assets/NaughtyAttributes`, `Assets/Plugins`, and art/audio packs
   (`EEJANAI_Team`, `ExplosiveLLC`, `GabrielAguiarProductions`, `Hovl Studio`,
   `Kevin Iglesias`, `NamuFX`, `Vefects`, `VFX*`, `Thirdparty`, `Samurai_Katana`,
   `Training_dummy`, ...).
3. Keep `.meta` files with their assets. When moving/renaming a script or asset,
   move its `.meta` in the same change, or the GUIDs break.
4. Files are UTF-8 and contain **Vietnamese comments**. Read and write UTF-8;
   never strip, translate or re-encode existing comments. PowerShell output may
   show mojibake — trust the file, not the console.
5. Match the existing style: `/// <summary>` Vietnamese doc blocks, `#region`
   sections, `[Header("=== ... ===")]`, and
   `[field: SerializeField] public float X { get; private set; }` for tunables.
6. Follow the composition pattern: small interfaces plus handler classes
   (`IInputHandler`, `IMovementHandler`, `IRotationHandler`, `IPhysicsHandler`,
   `IAnimationHandler`) injected into states. Don't grow a new monolith
   `MonoBehaviour` when a handler/interface fits the existing design.
7. Expose gameplay tuning in the Inspector or ScriptableObjects; don't bury
   balance numbers as magic constants.
8. No new `.asmdef` unless the user asks. Don't hand-edit `.unity` / `.prefab`
   YAML unless Unity tooling is unavailable; if you must, preserve `fileID`s and
   `.meta` GUID references.

## Architecture in one screen

- `Damageable` → `CharacterActor` (base: `SO_CharacterConfiguration`, health
  `StatusHandle`, `ComboEngineBase`, `ParryController`, effects, damage events)
  → `PlayerController` / `EnemyController`.
- Player: FSM in `Assets/Scripts/State` (`PlayerBaseState` + one class per state),
  built by `PlayerStateFactory`, driven by `StateRequestType` priorities
  (`Jump 2 < Dash 3 < Attack 5 < Hit 10 < ParryMovement 12 < Parry 20 < Dead 30`)
  through `PlayerController.RequestState(...)`.
- Combat: `ComboEngineBase` / `PlayerComboEngine` / `EnemyComboEngine` play a
  `ComboSequence` (list of `AttackData`). `AttackData` is a ScriptableObject with
  `animationName`, root-motion settings, screen shake, ground-lock flags and a
  list of `ActionWindow`s (hitbox / hit-stop / VFX timing windows).
- Attack data assets: `Assets/SO/ComboData/{NA,CA,E,Q}/...`.
- Damage: `IDamageDealer.ExecuteDamage(victim, AttackType)` → `Damageable`,
  `IAttack` detection callbacks (`Detection_NA/CA/E/Q`), popups via
  `DMGPopUpGenerator`.
- Parry: `ParryController`, `ParryDetector`, `ParryRegistry`, `ParryState`,
  feedback through `IParryFeedback` implementations.
- Feel/effects: `HitStopSystem`, `ScreenShakeManager`, `AfterimageGhost`,
  `PerfectDodgeSystem`, `CharacterEffect`, `VfxSpawner`, `GlobalVFXManager`,
  trails in `Assets/Scripts/Trail`.
- Pooling: `ObjectPooler` + `IPooled<T>` (enemies and VFX are pooled).
- Config assets: `Assets/Config/Player Config.asset` (`SO_PlayerConfiguration`),
  `Enemy Config.asset` (`SO_EnemyConfiguration`), plus
  `SwordTrailPreset` / `SlashDataSO` assets.
- Editor tooling: `Assets/Editor` (`AttackDataEditor`, `AttackTimelineWindow`,
  `SwordTrailPresetCreator`) and `[CustomEditor]` classes under `Scripts/`.

## Recipes

**Add a player state** — create `Player<Name>State : PlayerBaseState` in
`Assets/Scripts/State`, register it in `PlayerStateFactory`, add a
`StateRequestType` value *keeping the priority order*, and route the trigger from
`PlayerController` (input/combat callbacks). States compose handlers; they don't
read input or move the transform directly. Parent/child states (Grounded →
Idle/Run, Airborne → rise/fall/dash) are chained, so check `CurrentState` walks.

**Add an attack** — create an `AttackData` asset via *Create > Combat > Attack
Data* under `Assets/SO/ComboData/<NA|CA|E|Q>/`, set `animationName` to the
Animator state name, add `ActionWindow`s (hit / hit-stop / VFX / parry), then add
it to the matching `ComboSequence`. Animation events route through
`Assets/Scripts/EventEffect`.

**Add damage behaviour** — go through `IDamageDealer` / `Damageable` events
(`OnTakeDamageEvent`, `OnDieEvent`); call `ExecuteDamage` with the correct
`AttackType`. Never mutate health fields directly from AI or VFX code.

**Add enemy AI** — author NodeCanvas graphs in `Assets/BehaviourTree`; put custom
nodes in `Assets/Scripts/Task` (`[Name]`, `[Category]`, Vietnamese
`[Description]`, `ActionTask<T>` / `ConditionTask`). `EnemyController` exposes a
`Blackboard` and is `IPooled<EnemyController>` — reset BT/blackboard state in the
pool reset path.

**Effects/pooling** — spawn through `ObjectPooler` (implements `IPooled`) or
`GlobalVFXManager` for fire-and-forget VFX; trigger feel through `HitStopSystem`
and `ScreenShakeManager` rather than ad-hoc coroutines.

## Validation

1. Check for Unity tooling first: if `unity-tool-list`, `script-update-or-create`,
   `tests-run`, `rql-query`, `rql-mutate` or `screenshot-game-view` are available
   (search for them), prefer them — they compile in the Editor, run tests and can
   inspect live scenes. Use `script-update-or-create` for `.cs` changes so Roslyn
   validates syntax.
2. Without the Editor, verify by reading usages before changing public
   signatures (`grep` the type/interface across `Assets/Scripts`), keep `using`
   directives consistent, and state explicitly what still needs an Editor
   playtest.
3. Don't trust a `dotnet build` of the root Unity-generated `.csproj` files as a
   correctness signal; they are regenerated and stale.
4. Tests: `Assets/Tests/EditMode/` (`Demo1.Tests.EditMode.asmdef` +
   `TrailSplineMathTests.cs`) covers `TrailSplineMath`. Run with
   `node Tools/UnityMcp/invoke-unity-mcp.mjs tests-run` and
   `{ testMode: "EditMode", testClass: "TrailSplineMathTests" }` — save dirty
   scenes first or the run aborts. Game code lives in `Assembly-CSharp`
   (no `.asmdef` in `Assets/Scripts`), so a test asmdef cannot reference it;
   pure math is extracted into `Assets/Scripts/Trail/Math/` (asmdef
   `Demo1.VFX.TrailMath`) instead of adding asmdefs to the whole game.
4. A compile-clean change is not a behaviour check: for combat changes, report
   which scene/prefab to open and what to press (state transitions, combo
   windows, parry timing) so the user can validate in Play mode.

## Unity MCP via CLI — fast path

Measured 2026-12-10: raw POST to the plugin = 5–21 ms, but
`unity-mcp-cli run-tool` costs 0.45–0.64 s warm (cold start per call: spawn node
+ load bundle + read config/credential + probe), spikes to ~2 s when the Editor
is unfocused/busy, ~17 s when a call hits a domain reload mid-flight; the first
`csharp-exec` after a reload takes ~5 s (Roslyn load). See
`Tools/UnityMcp/README.md` for details.

Rules:

- Use the in-project fast wrapper instead of `unity-mcp-cli.cmd`:
  `node Tools/UnityMcp/invoke-unity-mcp.mjs <tool> ...` (POSTs straight to the
  plugin HTTP API on localhost:26560; host/token read from
  `UserSettings/AI-Game-Developer-Config.json`). Invoke node directly — the
  `.cmd` shim adds ~70 ms per call.
- After editing `.cs` / refreshing assets, wait with
  `node Tools/UnityMcp/invoke-unity-mcp.mjs --wait-ready 120` (polls
  `isCompiling` every 250 ms over raw HTTP) — never blind `Start-Sleep` 6–10 s.
- Batch several calls into one shell invocation (each shell spawn costs ~1 s);
  prefer `rql-query` for reads and fold `csharp-exec` work into few large
  snippets (Roslyn compiles per call).
- Never auto-retry a mutating tool whose connection dropped mid-call; retry is
  automatic only for read-only tools (or pass `--idempotent`).
- Play-mode MCP tests need frames to advance while the Editor is unfocused:
  `PlayerSettings.runInBackground = true` is already set in this project —
  keep it unless build requirements change.
- Footstep AnimationEvents (`FootL`/`FootR` in run clips) are received by
  `Assets/Scripts/Animation/FootstepAnimationEvents.cs` on Player/Enemy — do
  not delete the clip events and do not add a second receiver.

## Sword trail smoothing

`ProceduralSwordTrail.smoothingMode` defaults to `CatmullRom`. A
`CubicBezierVelocity` mode (Hermite tangents from measured blade velocity,
SlashForge/Unity-staff style) is implemented and selectable in the inspector,
but is **not** the default. After the Hermite basis bug was fixed
(`h00/h10/h01/h11`; the older coefficients returned `p0` at `t=1`) the
deterministic benchmark (120° arc, radius 0.5 m, 4/5/8/12/60 samples) shows both
modes within 0.7 % of the ideal arc length with zero radial overshoot.
Catmull-Rom still wins on turn angle at sparse sampling (11.7° vs 13.6° max
turn at 5 samples) because measured velocity tangents lag the chord and get
damped by `ClampTangent`. Tiny motions are already rejected before smoothing by
`minSampleDistance` (0.015 m, base or tip) — do not add a second filter inside
`GenerateSmoothedSamples`; inject-testing `_rawSamples` directly bypasses that
guard and produces false "distortion" results. Note the second Normal hit
currently maps to `2Hand-Sword-Attack4` (vertical chop) in `NewComboSequence`,
which is why its ribbon looks small edge-on from the gameplay camera —
smoothing cannot fix that; it is a combo/animation choice.
