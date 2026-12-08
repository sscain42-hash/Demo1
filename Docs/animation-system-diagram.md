# Local Motion Animation System Diagram

## Overview
Sơ đồ mô tả hệ thống local motion animation trong dự án Unity tại `D:\Demo1`.

## Architecture Diagram

```
┌─────────────────────────────────────────────────────────────────────────┐
│                          INPUT LAYER                                      │
├─────────────────────────────────────────────────────────────────────────┤
│                                                                          │
│  ┌──────────────┐      ┌──────────────┐      ┌──────────────┐          │
│  │ PlayerInputs │─────▶│  InputBuffer │─────▶│ InputAction  │          │
│  │  (New Input) │      │   (0.25s)    │      │   Consume   │          │
│  └──────────────┘      └──────────────┘      └──────────────┘          │
│         │                     │                      │                   │
│         ▼                     ▼                      ▼                   │
│   • Move (WASD)        • JumpBuffer          • NormalAttack          │
│   • Jump               • AttackBuffer         • Dash                  │
│   • Look (Mouse)       • ParryBuffer         • ElementalSkill         │
│                                                                          │
└────────────────────────────┬───────────────────────────────────────────┘
                             │
                             ▼
┌─────────────────────────────────────────────────────────────────────────┐
│                        STATE MACHINE LAYER                                │
├─────────────────────────────────────────────────────────────────────────┤
│                                                                          │
│  ┌─────────────────────────────────────────────────────────────────┐   │
│  │                      PlayerStateFactory                          │   │
│  └─────────────────────────────────────────────────────────────────┘   │
│                             │                                          │
│              ┌──────────────┼──────────────┐                          │
│              ▼              ▼              ▼                          │
│     ┌─────────────┐ ┌─────────────┐ ┌─────────────┐                    │
│     │ GroundedState│ │ AirborneState│ │ CombatState │                    │
│     │ (Locomotion) │ │ (Locomotion) │ │ (Combat)    │                    │
│     └─────────────┘ └─────────────┘ └─────────────┘                    │
│           │                 │                 │                          │
│           ▼                 ▼                 ▼                          │
│     ┌─────────────┐ ┌─────────────┐ ┌─────────────┐                    │
│     │  IdleState  │ │ AirFrontState│ │AttackState  │                    │
│     │  RunState   │ │ AirBackState │ │ParryState   │                    │
│     │  LandState  │ │ AirLeftState │ │DashState    │                    │
│     │  DashState  │ │ AirRightState│              │                    │
│     └─────────────┘ └─────────────┘ └─────────────┘                    │
│                                                                          │
└────────────────────────────┬───────────────────────────────────────────┘
                             │
                             ▼
┌─────────────────────────────────────────────────────────────────────────┐
│                    ANIMATION HANDLER LAYER                                │
├─────────────────────────────────────────────────────────────────────────┤
│                                                                          │
│  ┌─────────────────────────────────────────────────────────────────┐   │
│  │                    IAnimationHandler (Interface)                  │   │
│  │  • GetMovementAnimation(Vector2, bool) → int                      │   │
│  │  • PlayAnimation(int, float)                                     │   │
│  │  • PlayAnimation(string, float)                                  │   │
│  │  • Invalidate()                                                  │   │
│  └─────────────────────────────────────────────────────────────────┘   │
│                             │                                          │
│                             ▼                                          │
│  ┌─────────────────────────────────────────────────────────────────┐   │
│  │              MovementAnimationHandler (Implementation)             │   │
│  │                                                                  │   │
│  │  Cache: _lastPlayedHash (avoid redundant crossfade)              │   │
│  │                                                                  │   │
│  │  Animation Hashes:                                               │   │
│  │  • _anim_Idle                                                    │   │
│  │  • _anim_Run_F (Forward)                                         │   │
│  │  • _anim_Run_B (Backward)                                        │   │
│  │  • _anim_Run_L (Left)                                           │   │
│  │  • _anim_Run_R (Right)                                          │   │
│  │  • _anim_Run_FL (Forward-Left)                                  │   │
│  │  • _anim_Run_FR (Forward-Right)                                 │   │
│  │  • _anim_Run_BL (Backward-Left)                                 │   │
│  │  • _anim_Run_BR (Backward-Right)                                │   │
│  └─────────────────────────────────────────────────────────────────┘   │
│                                                                          │
└────────────────────────────┬───────────────────────────────────────────┘
                             │
                             ▼
┌─────────────────────────────────────────────────────────────────────────┐
│                       UNITY ANIMATOR LAYER                                │
├─────────────────────────────────────────────────────────────────────────┤
│                                                                          │
│  ┌─────────────────────────────────────────────────────────────────┐   │
│  │                         Animator                                  │   │
│  │                                                                  │   │
│  │  Methods:                                                        │   │
│  │  • CrossFadeInFixedTime(hash, duration)                         │   │
│  │  • Play(stateName)                                               │   │
│  │  • GetCurrentAnimatorStateInfo(layerIndex)                       │   │
│  │  • GetNextAnimatorStateInfo(layerIndex)                          │   │
│  └─────────────────────────────────────────────────────────────────┘   │
│                             │                                          │
│                             ▼                                          │
│  ┌─────────────────────────────────────────────────────────────────┐   │
│  │                   Animator Controller                             │   │
│  │                                                                  │   │
│  │  State Machine:                                                  │   │
│  │  • Locomotion Layer (Idle, Run, Land)                           │   │
│  │  • Combat Layer (Attack1, Attack2, Attack3, Attack4)             │   │
│  │  • Air Layer (Takeoff, Rise, Fall)                               │   │
│  │  • Base Layer (Root Motion, etc.)                                │   │
│  └─────────────────────────────────────────────────────────────────┘   │
│                                                                          │
└────────────────────────────┬───────────────────────────────────────────┘
                             │
                             ▼
┌─────────────────────────────────────────────────────────────────────────┐
│                         ANIMATION CLIPS                                   │
├─────────────────────────────────────────────────────────────────────────┤
│                                                                          │
│  Locomotion Animations:                                                 │
│  • HumanM@Idle01                                                        │
│  • HumanM@Run01_Forward                                                │
│  • HumanM@Run01_Backward                                               │
│  • HumanM@Run01_Left                                                  │
│  • HumanM@Run01_Right                                                 │
│  • HumanM@Run01_Diagonal variants                                      │
│  • HumanM@Land01                                                       │
│                                                                          │
│  Combat Animations:                                                     │
│  • 2Hand-Sword-Attack1                                                 │
│  • 2Hand-Sword-Attack2                                                 │
│  • 2Hand-Sword-Attack3                                                 │
│  • 2Hand-Sword-Attack4                                                 │
│  • Parry animations                                                    │
│                                                                          │
│  Air Animations:                                                        │
│  • HumanM@Jump01_Takeoff                                               │
│  • HumanM@Jump01_Rise                                                  │
│  • HumanM@Jump01_Fall                                                  │
│                                                                          │
└─────────────────────────────────────────────────────────────────────────┘
```

## Animation Flow Diagram

```
┌─────────────────────────────────────────────────────────────────────────┐
│                      ANIMATION STATE TRANSITIONS                         │
├─────────────────────────────────────────────────────────────────────────┤
│                                                                          │
│  IDLE                                                                    │
│    │ Input Vector > 0.01                                                 │
│    ▼                                                                      │
│  RUN  ←─────────────────────────────────────────────┐                   │
│    │                                                     │               │
│    │ Input Vector < 0.01                              │ Attack ends    │
│    ▼                                                     │               │
│  IDLE                                                   │               │
│                                                         │               │
│  ┌─────────────────────────────────────────────────────┘               │
│  │                                                                       │
│  │ Attack Input                                                          │
│  ▼                                                                       │
│  ATTACK STATE                                                            │
│    │ (Uses Animator.Play directly, invalidates cache)                   │
│    │                                                                     │
│    │ ExitState() → CrossFade to Idle (0.2s) ←─ FIX APPLIED            │
│    ▼                                                                     │
│  IDLE                                                                   │
│                                                                         │
│  ┌─────────────────────────────────────────────────────┐               │
│  │                                                     │               │
│  │ Jump Input                                          │               │
│  ▼                                                     │               │
│  AIRBORNE                                              │               │
│    │                                                     │               │
│    │ IsGrounded = true                                   │               │
│    ▼                                                     │               │
│  LAND  (if impact > threshold) ────────────────────────┘               │
│    │                                                                     │
│    │ Land animation complete                                            │
│    ▼                                                                     │
│  IDLE / RUN                                                             │
│                                                                          │
└─────────────────────────────────────────────────────────────────────────┘
```

## Key Components

### 1. Input Layer
- **PlayerInputs**: Nhận input từ Input System (New Input System)
- **InputBuffer**: Buffer duration 0.25s để đè lệnh mới
- **BufferedAction**: Enum chứa các action (Jump, NormalAttack, Dash, Parry, etc.)

### 2. State Machine Layer
- **PlayerStateFactory**: Factory pattern để tạo states
- **State Hierarchy**:
  - GroundedState (Locomotion) → Idle, Run, Land, Dash
  - AirborneState (Locomotion) → AirFront, AirBack, AirLeft, AirRight
  - CombatState (Combat) → Attack, Parry

### 3. Animation Handler Layer
- **IAnimationHandler**: Interface định nghĩa animation API
- **MovementAnimationHandler**: Implementation chính
  - Cache `_lastPlayedHash` để tránh redundant crossfade
  - `GetMovementAnimation()`: Chọn animation dựa trên input vector và attack state
  - `PlayAnimation()`: CrossFade với transition duration
  - `Invalidate()`: Reset cache khi animation được play bên ngoài handler

### 4. Unity Animator Layer
- **Animator**: Unity component quản lý animation playback
- **CrossFadeInFixedTime()**: Transition mượt giữa animations
- **State Machine**: Locomotion, Combat, Air layers

### 5. Animation Clips
- **Locomotion**: Idle, Run directions, Land
- **Combat**: Attack combo chain (Attack1-4), Parry
- **Air**: Takeoff, Rise, Fall

## Fix Applied for Animation Jitter

### Problem
Animation bị giật khi chuyển từ Attack → Idle

### Root Cause
1. Không có CrossFade khi ExitState()
2. Transition duration quá ngắn hoặc không có transition
3. Animator chuyển state đột ngột

### Solution Applied
1. **PlayerAttackState.ExitState()**: Thêm `Animator.CrossFadeInFixedTime(_ctx.ID_Idle, 0.2f)`
2. **PlayerIdleState.EnterState()**: Điều chỉnh transition duration về 0.3s
3. **ComboEngineBase.ChangeAttackData()**: Thêm CrossFade về idle khi attack data null
4. **PlayerSkillManager.FinishComboAttack()**: Thêm CrossFade khi kết thúc combo

### Result
✅ Test #7: AttackNoStateSnap_ValidStateAfterAttack - PASS
✅ Test #8: AttackNoStateSnap_NoStuckAttackAnim - PASS

## Data Flow

```
Input (PlayerInputs)
  ↓
State Machine (PlayerState)
  ↓
Animation Handler (MovementAnimationHandler)
  ↓
Animator (Unity)
  ↓
Animation Clips (FBX files)
  ↓
Visual Output (Mesh renderer)
```

## Files Modified

1. `D:\Demo1\Assets\Scripts\State\PlayerAttackState.cs`
2. `D:\Demo1\Assets\Scripts\State\PlayerIdleState.cs`
3. `D:\Demo1\Assets\Scripts\Combat\Combo\ComboEngineBase.cs`
4. `D:\Demo1\Assets\Scripts\Combat\Combo\PlayerSkillManager.cs`
5. `D:\Demo1\Assets\Scripts\Debug\JumpAnimationSelfTest.cs`

## Key Design Patterns

1. **Factory Pattern**: PlayerStateFactory tạo state instances
2. **State Pattern**: PlayerState hierarchy quản lý game logic
3. **Interface Pattern**: IAnimationHandler decouple animation logic
4. **Caching Pattern**: `_lastPlayedHash` tránh redundant crossfade
5. **Buffer Pattern**: InputBuffer để đè lệnh input mới
