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
   correctness signal; they are regenerated and stale. `Demo1.PlayModeTests.csproj`
   exists but `Assets/Tests` is currently empty.
4. A compile-clean change is not a behaviour check: for combat changes, report
   which scene/prefab to open and what to press (state transitions, combo
   windows, parry timing) so the user can validate in Play mode.
