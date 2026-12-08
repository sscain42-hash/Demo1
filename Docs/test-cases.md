# Test Case Tracker — Demo1

> Cập nhật: 2026-12-09
> Trạng thái: project chưa có Unity Test Framework (NUnit) test — `Assets/Tests/` trống.
> Toàn bộ coverage hiện tại là runtime self-test / in-scene test harness.

## 1. Automated Runtime Self-Test

### JumpAnimationSelfTest
File: `Assets/Scripts/Debug/JumpAnimationSelfTest.cs`
Cách chạy: gắn vào scene → Play → nhấn `` ` `` (backquote) mở console → gõ `/test` + Enter.
Hoặc ContextMenu "Run Jump Animation Tests" trên component.
Kết quả log ra Console dạng `[JUMPTEST] PASS/FAIL`, overlay trong Game view.

| # | Test Case | Mô tả | Trạng thái |
|---|-----------|-------|-----------|
| 1 | `FirstJump_TakeoffThenRise` | Nhảy lần 1 → takeoff → air rise loop, JumpCount == 1 | Chưa chạy |
| 2 | `HoldJump_NoTakeoffSpam` | GIỮ jump → takeoff không replay, JumpCount <= MaxJumps | Chưa chạy |
| 3 | `DoubleJump_SecondPressOnly` | Nhấn lần 2 → double jump; nhấn lần 3 → bị chặn | Chưa chạy |
| 4 | `DirectionalAir_FrontWhenFalling` | Đang rơi + input hướng tới → directional air anim (Front) | Chưa chạy |
| 5 | `AirRotation_ModelFollowsInput` | Model xoay tự do trên không theo hướng di chuyển | Chưa chạy |
| 6 | `Landing_EntersThenPopsLandState` | Tiếp đất → PlayerLandState → pop về Idle/Run | Chưa chạy |
| 7 | `AttackNoStateSnap_EnterAttackState` + `AttackNoStateSnap_ValidStateAfterAttack` + `AttackNoStateSnap_NoStuckAttackAnim` | Đánh 1 đòn → không giật sang state/animation lạ, về Idle/Run | Chưa chạy |
| 8 | `JumpWhileAttacking` | Đang đánh → vẫn nhảy/rơi như thường (Airborne + JumpCount tăng) | Chưa chạy |
| 9 | `AttackToIdleSequence` | Trace sequence attack → hết đòn → idle (diagnostic, luôn PASS) | Chưa chạy |

## 2. Manual / In-Scene Test Harnesses (Parry system)

Không phải automated test — là dummy objects để test parry thủ công trong Play Mode.

| Harness | File | Test scenarios cover |
|---------|------|----------------------|
| ParryTestEnemy | `Assets/Scripts/Parry/ParryTestEnemy.cs` | Enemy melee: telegraph → hitbox → parry check / damage. Config: telegraphDuration, attackInterval, damage, attackRange |
| ParryTestTurret | `Assets/Scripts/Parry/ParryTestTurret.cs` | Auto-fire turret: AimMode FromTurret / RandomDirection / Mixed, spread, multi-shot, interval jitter |
| ParryTestProjectile | `Assets/Scripts/Parry/ParryTestProjectile.cs` | Đạn bay: homing None/Weak/Medium/Strong/Perfect, crit chance, canBeParried, lifetime, pool release |
| ParryTestObject | `Assets/Scripts/ParryTestObject.cs` | Static hazard (hộp/thùng/cột): trigger → CauseDMG, parry callback events OnParried/OnDamageDealt |
| ParryDebugger | `Assets/Scripts/Parry/ParryDebugger.cs` | On-screen overlay: CurrentState, WindowFrames, ChainCount, IsTelegraphing |

### Parry manual test checklist (gợi ý case cần verify)
- [ ] Parry đúng window → projectile/enemy bị hủy, không mất HP
- [ ] Parry sai window / đòn `canBeParried=false` → nhận damage
- [ ] Projectile homing Perfect trúng player khi không parry → damage + destroy
- [ ] Turret auto-fire đúng interval + jitter, spawn đủ projectilesPerShot
- [ ] ParryTestObject trigger chỉ gây damage 1 lần (hasHit guard)

## 3. VFX / Trail

| Harness | File | Mô tả |
|---------|------|-------|
| SwordTrailTester | `Assets/Scripts/Trail/SwordTrailTester.cs` | Auto-swing target + bật SwordMeshTrail mỗi `interval` giây; ContextMenu "Swing Once" |

## 4. Chưa có coverage (gaps)

- Combat: combo chain, damage calc, crit, knockback — chưa có test
- Movement: run/dodge/rotation ngoài jump — chưa có test
- Input: input buffering, action cancel — chưa có test
- State machine tổng quát: transition legality — chưa có test
- Không có NUnit/PlayMode test assembly nào được viết
