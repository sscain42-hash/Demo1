---
name: "unity-post-task-testing"
description: "Mandatory post-task verification workflow requiring unit and integration test cases (Unity Test Framework) after every code modification or feature implementation."
---

# Post-Task Test Case & Verification Workflow

## 1. Mandatory Test Gate (Chốt chặn kiểm thử bắt buộc)
- **No task is complete without tests:** After writing or modifying any C# gameplay, state machine, math helper, or detection script, you **must** write corresponding test cases before reporting completion.
- **Test Location:** Place pure logic/data tests in `Assets/Tests/EditMode/` and physics/combat/frame-dependent tests in `Assets/Tests/PlayMode/`. Ensure assembly definition references (`.asmdef`) include `UnityEngine.TestRunner` and `UnityEditor.TestRunner`.

## 2. Test Coverage Requirements (Phạm vi bao phủ)
For every modified or newly created class/method, write at least 3 targeted `[Test]` or `[UnityTest]` cases:
1. **Nominal / Happy Path:** Expected behavior under standard combat or movement inputs (e.g., valid hitbox overlap via `DetectionBase`, combo window transition).
2. **Boundary & Edge Cases:** Zero/negative values, null targets, max cooldowns, or out-of-range vectors.
3. **Regression & Baseline Integrity:** Verify that untouched core mechanics (such as `lunge` state transitions and existing serialized configurations) continue to behave identically.

## 3. Zero-GC & Performance Assertions
- For hot-path methods (`Update`, `FixedUpdate`, spatial detection, object pooling), include a GC allocation check using `UnityEngine.TestTools.Constraints.Is.AllocatingGCMemory()` (`Assert.That(() => target.Tick(), Is.Not.AllocatingGCMemory());`) to enforce Zero-GC compliance.

## 4. Execution & Log Filtering
- Run the newly written tests immediately via Unity MCP (`run_tests`) or headless Unity CLI:
  ```bash
  Unity.exe -batchmode -projectPath "<ProjectPath>" -runTests -testPlatform EditMode -testFilter "<TestClassName>" -logFile Temp/test_results.log
  ```
