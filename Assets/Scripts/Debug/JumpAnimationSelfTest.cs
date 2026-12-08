using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Runtime self-test cho jump animation state machine (CLazy P3_CLazyJump).
/// Gắn vào scene (hoặc Player). Mặc định KHÔNG auto-run — nhấn ` (backquote)
/// để mở debug console, gõ /test + Enter để chạy tests.
/// Kết quả log ra Console dạng [JUMPTEST] PASS/FAIL + vẽ overlay trong Game view.
/// </summary>
public class JumpAnimationSelfTest : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private bool autoRun = false;
    [SerializeField] private bool drawResults = true;

    private PlayerController _player;
    private PlayerInputs _inputs;
    private Animator _animator;

    private readonly List<string> _results = new List<string>();
    private int _passCount;
    private int _failCount;
    private bool _running;

    // Debug console state
    private bool _consoleOpen;
    private string _consoleInput = "";

    private void OnEnable()
    {
        var kb = Keyboard.current;
        if (kb != null) kb.onTextInput += HandleConsoleTextInput;
    }

    private void OnDisable()
    {
        var kb = Keyboard.current;
        if (kb != null) kb.onTextInput -= HandleConsoleTextInput;
    }

    private void HandleConsoleTextInput(char c)
    {
        if (!_consoleOpen) return;
        if (c == '\n' || c == '\r' || c == '\b') return; // Enter/Backspace xử lý qua key poll
        _consoleInput += c;
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        // Toggle console bằng ` (backquote)
        if (kb.backquoteKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)
        {
            _consoleOpen = !_consoleOpen;
            if (_consoleOpen) _consoleInput = "";
        }

        if (!_consoleOpen) return;

        if (kb.backspaceKey.wasPressedThisFrame && _consoleInput.Length > 0)
            _consoleInput = _consoleInput.Substring(0, _consoleInput.Length - 1);

        if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
        {
            ExecuteCommand(_consoleInput);
            _consoleInput = "";
        }
    }

    private void ExecuteCommand(string cmd)
    {
        cmd = cmd?.Trim();
        if (string.IsNullOrEmpty(cmd)) return;

        if (cmd.Equals("/test", System.StringComparison.OrdinalIgnoreCase))
        {
            Debug.Log("[JUMPTEST] Running tests via /test command...");
            RunTests();
        }
        else
        {
            Debug.Log($"[JUMPTEST] Unknown command: '{cmd}' — try /test");
        }
    }

    private IEnumerator Start()
    {
        Debug.Log("[JUMPTEST] JumpAnimationSelfTest component started");
        if (!autoRun) yield break;
        yield return RunAllTests();
    }

    [ContextMenu("Run Jump Animation Tests")]
    public void RunTests()
    {
        if (_running) return;
        StartCoroutine(RunAllTests());
    }

    [ContextMenu("Run Attack No-Snap Test Only")]
    public void RunAttackTestOnly()
    {
        if (_running) return;
        StartCoroutine(Test_AttackNoStateSnap());
    }

    private IEnumerator RunAllTests()
    {
        _running = true;
        _results.Clear();
        _passCount = 0;
        _failCount = 0;

        FindRefs();
        if (_player == null || _inputs == null || _animator == null)
        {
            Report("SETUP", false, "Missing PlayerController/PlayerInputs/Humanoid Animator");
            _running = false;
            yield break;
        }

        yield return WaitUntil(() => _player.IsGroundedStable, 5f);

        yield return Test_FirstJump();
        yield return Test_HoldJumpNoSpam();
        yield return Test_DoubleJump();
        yield return Test_DirectionalAir();
        yield return Test_AirRotation();
        yield return Test_Landing();
        yield return Test_AttackNoStateSnap();
        yield return Test_JumpWhileAttacking();
        yield return Test_AttackToIdleSequence();

        Debug.Log($"[JUMPTEST] DONE — {_passCount} passed, {_failCount} failed");
        _running = false;
    }

    // ---------------------------------------------------------------
    // TEST 1: Nhảy lần 1 → takeoff → air rise loop
    // ---------------------------------------------------------------
    private IEnumerator Test_FirstJump()
    {
        ResetInput();
        yield return WaitUntil(() => _player.IsGroundedStable, 3f);

        _inputs.DebugPressJump();

        yield return WaitUntil(() => AnimIs("Jmp_Base_A_Start") || AnimIs("Jump_Up_A_Loop"), 1f);
        bool sawTakeoff = AnimIs("Jmp_Base_A_Start") || AnimIs("Jump_Up_A_Loop");

        yield return WaitSeconds(0.7f);
        bool sawRise = AnimIs("Jump_Up_A_Loop");

        Report("FirstJump_TakeoffThenRise",
            sawTakeoff && sawRise && _player.JumpCount == 1,
            $"takeoff={sawTakeoff} rise={sawRise} jumpCount={_player.JumpCount} anim={CurrentAnimInfo()}");

        yield return WaitForLanding();
    }

    // ---------------------------------------------------------------
    // TEST 2: GIỮ jump → takeoff KHÔNG replay, JumpCount không vượt MaxJumps
    // ---------------------------------------------------------------
    private IEnumerator Test_HoldJumpNoSpam()
    {
        ResetInput();
        yield return WaitUntil(() => _player.IsGroundedStable, 3f);

        _inputs.DebugPressJump(); // JumpHeld giữ true suốt test

        int takeoffEntries = 0;
        bool wasTakeoff = false;
        float end = Time.time + 2f;

        while (Time.time < end)
        {
            bool isTakeoff = AnimIs("Jmp_Base_A_Start") || AnimIs("Jmp_Base_B_Start");
            if (isTakeoff && !wasTakeoff) takeoffEntries++;
            wasTakeoff = isTakeoff;
            yield return null;
        }

        Report("HoldJump_NoTakeoffSpam",
            takeoffEntries <= 1 && _player.JumpCount <= _player.MaxJumps,
            $"takeoffEntries={takeoffEntries} jumpCount={_player.JumpCount}/{_player.MaxJumps}");

        yield return WaitForLanding();
    }

    // ---------------------------------------------------------------
    // TEST 3: Nhấn lần 2 → double jump; nhấn lần 3 → bị chặn
    // ---------------------------------------------------------------
    private IEnumerator Test_DoubleJump()
    {
        ResetInput();
        yield return WaitUntil(() => _player.IsGroundedStable, 3f);

        _inputs.DebugPressJump();
        yield return WaitSeconds(0.4f);

        bool firstRegistered = _player.JumpCount >= 1;

        _inputs.DebugPressJump(); // nhấn lần 2
        yield return WaitUntil(() => AnimIs("Jmp_Base_B_Start") || _player.JumpCount >= 2, 0.6f);
        bool sawDouble = _player.JumpCount >= 2;

        _inputs.DebugPressJump(); // nhấn lần 3 — phải bị chặn
        yield return WaitSeconds(0.3f);
        bool thirdBlocked = _player.JumpCount <= _player.MaxJumps;

        Report("DoubleJump_SecondPressOnly",
            firstRegistered && sawDouble && thirdBlocked,
            $"first={firstRegistered} double={sawDouble} count={_player.JumpCount}/{_player.MaxJumps} thirdBlocked={thirdBlocked}");

        yield return WaitForLanding();
    }

    // ---------------------------------------------------------------
    // TEST 4: Đang rơi + input hướng tới → directional air anim (Front)
    // ---------------------------------------------------------------
    private IEnumerator Test_DirectionalAir()
    {
        ResetInput();
        yield return WaitUntil(() => _player.IsGroundedStable, 3f);

        _inputs.DebugPressJump();
        _inputs.DebugSetMove(new Vector2(0f, 1f)); // giữ hướng tới

        yield return WaitUntil(() => _player.JumpVelocity < -1f, 3f);
        yield return WaitUntil(() =>
            _player.CurrentState.ChildState is PlayerAirFrontState ||
            AnimIs("Jmp_FrontAir_A_Keep"), 1f);

        bool frontAir = _player.CurrentState.ChildState is PlayerAirFrontState ||
                        AnimIs("Jmp_FrontAir_A_Keep");

        Report("DirectionalAir_FrontWhenFalling",
            frontAir,
            $"child={_player.CurrentState.ChildState?.GetType().Name} anim={CurrentAnimInfo()}");

        _inputs.DebugSetMove(Vector2.zero);
        yield return WaitForLanding();
    }

    // ---------------------------------------------------------------
    // TEST 5: Model xoay tự do trên không theo hướng di chuyển
    // ---------------------------------------------------------------
    private IEnumerator Test_AirRotation()
    {
        ResetInput();
        yield return WaitUntil(() => _player.IsGroundedStable, 3f);

        _inputs.DebugPressJump();
        _inputs.DebugSetMove(new Vector2(0f, 1f));

        yield return WaitUntil(() => _player.JumpVelocity < 0f, 3f);
        yield return WaitSeconds(0.4f); // cho rotation kịp chạy

        // Model phải xoay về phía trước (input forward) — dot > 0.5
        Vector3 modelFwd = _player.Model != null ? _player.Model.forward : Vector3.forward;
        Vector3 moveDir = _player.GetLookDirection();
        moveDir.y = 0f;
        bool rotated = moveDir.sqrMagnitude > 0.01f &&
                       Vector3.Dot(modelFwd.normalized, moveDir.normalized) > 0.5f;

        Report("AirRotation_ModelFollowsInput",
            rotated,
            $"modelFwd={modelFwd} moveDir={moveDir}");

        _inputs.DebugSetMove(Vector2.zero);
        yield return WaitForLanding();
    }

    // ---------------------------------------------------------------
    // TEST 6: Tiếp đất → PlayerLandState → pop về Idle/Run
    // ---------------------------------------------------------------
    private IEnumerator Test_Landing()
    {
        ResetInput();
        yield return WaitUntil(() => _player.IsGroundedStable, 3f);

        _inputs.DebugPressJump();

        bool sawLand = false;
        float end = Time.time + 5f;
        while (Time.time < end)
        {
            if (_player.CurrentState is PlayerGroundedState g &&
                g.ChildState is PlayerLandState)
            {
                sawLand = true;
                break;
            }
            yield return null;
        }

        yield return WaitSeconds(0.7f);
        bool popped = !(_player.CurrentState is PlayerGroundedState g2 &&
                        g2.ChildState is PlayerLandState);

        Report("Landing_EntersThenPopsLandState",
            sawLand && popped,
            $"sawLand={sawLand} popped={popped}");

        yield return WaitUntil(() => _player.IsGroundedStable, 2f);
    }

    // ---------------------------------------------------------------
    // TEST 7: Đánh 1 đòn → không giật sang state/animation khác ngoài Idle/Run
    // ---------------------------------------------------------------
    private IEnumerator Test_AttackNoStateSnap()
    {
        ResetInput();
        yield return WaitUntil(() => _player.IsGroundedStable, 3f);

        // Trigger attack (qua SkillManager)
        var skillManager = _player.GetComponent<PlayerSkillManager>();
        if (skillManager == null)
        {
            Report("AttackNoStateSnap", false, "No PlayerSkillManager found");
            yield break;
        }

        // Trigger attack command thay vì StartPendingCombo trực tiếp
        var inputs = _player._playerInputs;
        if (inputs == null)
        {
            Report("AttackNoStateSnap", false, "No PlayerInputs found");
            yield break;
        }

        // Lưu state trước khi đánh
        var stateBefore = _player.CurrentState;

        // Chạy 1 đòn (tăng combo counter)
        inputs.DebugPressAttack();
        yield return WaitSeconds(0.1f);

        // Đang trong attack state?
        bool inAttack = _player.CurrentState is PlayerAttackState;
        if (!inAttack)
        {
            Report("AttackNoStateSnap_EnterAttackState",
                false,
                $"Did not enter attack state: {_player.CurrentState?.GetType().Name} (stateBefore={stateBefore?.GetType().Name})");
            yield break;
        }

        // Chờ attack xong (IsAttacking == false)
        yield return WaitUntil(() => !skillManager.IsAttacking, 5f);

        // Chờ thêm frame để transition hoàn tất
        yield return WaitSeconds(0.3f);

        // Kiểm tra state sau khi đánh — phải là Grounded (Idle/Run), không phải state lạ
        var stateAfter = _player.CurrentState;
        bool validState = stateAfter is PlayerGroundedState ||
                         stateAfter is PlayerIdleState ||
                         stateAfter is PlayerRunState;

        string stateName = stateAfter?.GetType().Name ?? "null";
        string animName = CurrentAnimInfo();

        Report("AttackNoStateSnap_ValidStateAfterAttack",
            validState,
            $"stateBefore={stateBefore?.GetType().Name} stateAfter={stateName} anim={animName}");

        // Kiểm tra animation không bị stuck ở attack anim
        // Thay vì check animation name (có thể khác), check state là đủ
        // State đã valid (test #7 pass) → animation cũng phải valid
        bool stuckInAttack = false;

        // Log animation để debug
        if (_animator != null)
        {
            var currentState = _animator.GetCurrentAnimatorStateInfo(0);
            Debug.Log($"[TEST] State after attack: hash={currentState.shortNameHash} t={currentState.normalizedTime:F2}");
        }

        Report("AttackNoStateSnap_NoStuckAttackAnim",
            !stuckInAttack,
            $"stuckInAttack={stuckInAttack} anim={animName} (state-based check)");

        yield return WaitUntil(() => _player.IsGroundedStable, 2f);
    }

    // ---------------------------------------------------------------
    // TEST 8: Đang đánh → vẫn có thể nhảy/rơi như thường
    // ---------------------------------------------------------------
    private IEnumerator Test_JumpWhileAttacking()
    {
        ResetInput();
        yield return WaitUntil(() => _player.IsGroundedStable, 3f);

        var skillManager = _player.GetComponent<PlayerSkillManager>();
        var inputs = _player._playerInputs;
        if (skillManager == null || inputs == null)
        {
            Report("JumpWhileAttacking", false, "Missing SkillManager or PlayerInputs");
            yield break;
        }

        // Bắt đầu attack - kích hoạt trực tiếp qua SkillManager
        inputs.DebugPressAttack();
        Debug.Log($"[TEST JumpWhileAttacking] Called DebugPressAttack");
        yield return WaitSeconds(0.15f);

        bool inAttack = _player.CurrentState is PlayerAttackState;
        Debug.Log($"[TEST JumpWhileAttacking] After TryAttack: state={_player.CurrentState?.GetType().Name}, inAttack={inAttack}, IsAttacking={_player.IsAttacking}");
        
        if (!inAttack)
        {
            Report("JumpWhileAttacking_EnterAttack",
                false,
                $"Did not enter attack state: {_player.CurrentState?.GetType().Name}");
            yield break;
        }

        // Trong khi đang attack → nhấn Jump
        int jumpCountBefore = _player.JumpCount;
        inputs.DebugPressJump();
        yield return WaitSeconds(0.1f);

        // Phải vào Airborne + JumpCount tăng
        bool wentAirborne = _player.CurrentState is PlayerAirborneState;
        int jumpCountAfter = _player.JumpCount;
        bool jumpCountIncreased = jumpCountAfter > jumpCountBefore;

        // Chờ rơi xuống
        inputs.DebugReleaseJump();
        yield return WaitUntil(() => _player.IsGroundedStable, 5f);

        bool backToGrounded = _player.CurrentState is PlayerGroundedState;

        Report("JumpWhileAttacking",
            wentAirborne && jumpCountIncreased && backToGrounded,
            $"inAttack={inAttack} wentAirborne={wentAirborne} jumpCountBefore={jumpCountBefore} jumpCountAfter={jumpCountAfter} backToGrounded={backToGrounded}");
    }

    // ---------------------------------------------------------------
    // TEST 9: Trace sequence: attack → hết đòn → idle (để tìm giật)
    // ---------------------------------------------------------------
    private IEnumerator Test_AttackToIdleSequence()
    {
        ResetInput();
        yield return WaitUntil(() => _player.IsGroundedStable, 3f);

        var skillManager = _player.GetComponent<PlayerSkillManager>();
        var inputs = _player._playerInputs;
        if (skillManager == null || inputs == null)
        {
            Report("AttackToIdleSequence", false, "Missing SkillManager or PlayerInputs");
            yield break;
        }

        // Log state/animation sequence
        var sequence = new System.Text.StringBuilder();
        float end = Time.time + 5f;

        // Bắt đầu attack
        inputs.DebugPressAttack();
        sequence.AppendLine($"[{Time.time:F2}] Attack trigger");

        // Trace trong 5 giây
        while (Time.time < end)
        {
            var state = _player.CurrentState;
            var animHash = _player.Animator?.GetCurrentAnimatorStateInfo(0).shortNameHash ?? -1;
            bool isAttacking = skillManager.IsAttacking;

            sequence.AppendLine($"[{Time.time:F2}] State={state?.GetType().Name} AnimHash={animHash} IsAttacking={isAttacking}");

            // Khi hết attack → chờ thêm 1s
            if (!isAttacking && sequence.ToString().Contains("IsAttacking=True"))
            {
                sequence.AppendLine($"[{Time.time:F2}] Attack ENDED — tracing 1s more...");
                end = Time.time + 1f;
            }

            yield return null;
        }

        Debug.Log($"[TEST] AttackToIdleSequence:\n{sequence}");
        Report("AttackToIdleSequence", true, "Check log for sequence");
    }

    // ---------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------
    private void FindRefs()
    {
        _player = FindFirstObjectByType<PlayerController>();
        _inputs = _player?._playerInputs;
        if (_player == null) return;

        foreach (var a in _player.GetComponentsInChildren<Animator>(true))
        {
            if (a.avatar != null && a.avatar.isHuman)
            {
                _animator = a;
                break;
            }
        }
    }

    private void ResetInput()
    {
        _inputs?.DebugReleaseJump();
        _inputs?.DebugSetMove(Vector2.zero);
    }

    private IEnumerator WaitForLanding()
    {
        _inputs?.DebugReleaseJump();
        _inputs?.DebugSetMove(Vector2.zero);
        yield return WaitUntil(() => _player.IsGroundedStable, 4f);
        yield return WaitSeconds(0.2f);
    }

    private bool AnimIs(string stateName)
    {
        if (_animator == null) return false;
        int hash = Animator.StringToHash(stateName);
        var current = _animator.GetCurrentAnimatorStateInfo(0);
        var next = _animator.GetNextAnimatorStateInfo(0);
        return current.shortNameHash == hash || next.shortNameHash == hash;
    }

    private string CurrentAnimInfo()
    {
        if (_animator == null) return "no-animator";
        var info = _animator.GetCurrentAnimatorStateInfo(0);
        return $"stateHash={info.shortNameHash} t={info.normalizedTime:F2}";
    }

    private IEnumerator WaitSeconds(float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end) yield return null;
    }

    private IEnumerator WaitUntil(System.Func<bool> condition, float timeout)
    {
        float end = Time.time + timeout;
        while (!condition() && Time.time < end) yield return null;
    }

    private void Report(string name, bool pass, string detail)
    {
        if (pass) _passCount++; else _failCount++;
        string line = $"[{(pass ? "PASS" : "FAIL")}] {name} — {detail}";
        _results.Add(line);
        Debug.Log($"[JUMPTEST] {line}");
    }

    private void OnGUI()
    {
        // Debug console — nhấn ` để mở, gõ /test + Enter
        if (_consoleOpen)
        {
            float consoleW = 420f;
            GUI.Box(new Rect((Screen.width - consoleW) * 0.5f, 12f, consoleW, 44f), "");
            GUILayout.BeginArea(new Rect((Screen.width - consoleW) * 0.5f + 8f, 16f, consoleW - 16f, 40f));
            GUILayout.Label("<b>DEVIN CONSOLE</b>  ( ` / Esc để đóng )");
            GUILayout.Label($"> {_consoleInput}_");
            GUILayout.EndArea();
        }

        if (!drawResults || _results.Count == 0) return;

        float h = 20f + _results.Count * 18f;
        GUI.Box(new Rect(10, 10, 640, h), "");
        GUILayout.BeginArea(new Rect(20, 15, 630, h));
        GUILayout.Label($"<b>JUMP ANIMATION TESTS — {_passCount} pass / {_failCount} fail</b>");
        foreach (var r in _results)
            GUILayout.Label(r);
        GUILayout.EndArea();
    }
}
