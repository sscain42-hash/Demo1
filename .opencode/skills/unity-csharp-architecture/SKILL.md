---
name: "unity-csharp-architecture"
description: "Enforce Clean Code, SOLID principles, Zero-GC memory management, base class inheritance, and codebase integrity when writing or refactoring Unity C# scripts."
---

# Unity C# Architecture & Performance Standards

## Core Directives

1. **Codebase Audit First (Mandatory)**
   - Before writing any new class, method, or utility, audit the existing 111-file C# baseline in `Assets/` to identify reusable helpers, interfaces, and base classes.
   - Never duplicate logic that already exists in the codebase. Extract shared functionality into static or modular Helper classes.

2. **Strict Inheritance & Class Hierarchy**
   - When implementing a feature that shares behavior with an existing base class, **you must inherit from that base class** (e.g., all spatial/hitbox checks must inherit from `DetectionBase`).
   - Do not create standalone parallel classes for functionality covered by an established base architecture.

3. **Preserve Existing Mechanics & Baseline**
   - Do not delete, disable, or alter established core mechanics (such as the `lunge` movement/combat logic) unless explicitly instructed.
   - Keep existing serialized fields, public APIs, and Animator-driven custom editors (`AttackDataEditor`) intact to prevent breaking prefab/asset references.

4. **Zero-GC & Runtime Performance**
   - Eliminate per-frame heap allocations inside `Update()`, `FixedUpdate()`, and `LateUpdate()`.
   - Pre-allocate arrays and collections; use non-allocating physics queries (`Physics.OverlapSphereNonAlloc`, `Physics.RaycastNonAlloc`, etc.) and `ObjectPool` patterns for hitboxes, VFX, and projectiles.
   - Cache component references and `Animator.StringToHash` IDs during `Awake()` or `OnEnable()`.

5. **Spatial & State Verification**
   - Always implement `OnDrawGizmosSelected()` or `Debug.DrawRay` / `Debug.DrawLine` for spatial detection, hitbox ranges, and momentum vectors so bounds can be visually verified in the Scene view.
   - Keep state machine logic decoupled (compatible with NodeCanvas FSM/BT) and transition-driven rather than hardcoded in monolithic `Update` blocks.
