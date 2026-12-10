---
name: "token-budget-optimizer"
description: "Minimize token consumption and context bloat during coding, debugging, and multi-step agent sessions using progressive disclosure, targeted file reads, and session handoffs."
---

# Token & Context Budget Optimization

## 1. Progressive Disclosure (Nạp tài liệu theo nhu cầu)
- **Never preload all reference files:** Read only the `SKILL.md` frontmatter and core rules at session start. Load auxiliary docs, shader specs, or API schemas only when actively editing that specific subsystem.
- **Keep `SKILL.md` lean:** Write directives as concise, imperative rules. Do not include long boilerplate code examples inside `SKILL.md` unless strictly required to prevent syntax errors.

## 2. Targeted Codebase Inspection (Đọc code có chọn lọc)
- **Avoid full-file dumps:** Never read entire large C# scripts or scan all 111 files indiscriminately. Use symbol search (`grep` / `ripgrep`) to locate class signatures, interfaces, and method headers first.
- **Line-range reads:** Read only the specific line ranges (`±30 lines`) around target methods (e.g., `DetectionBase` overrides or `lunge` state transitions).
- **Filter build & log noise:** When reading `Editor.log` or Unity MCP console outputs, filter strictly for `error CS`, `Exception`, or `Failed`. Never dump raw stack traces or verbose Unity import logs into context.

## 3. Concise Execution & Output (Tối giản phản hồi & Diff)
- **Patch over full rewrite:** Output minimal diffs or targeted method replacements instead of repeating unchanged hundreds of lines of C# code.
- **Zero conversational filler:** Omit introductory pleasantries, restatements of the prompt, and post-task summaries. Report only: modified file path, root cause/change, and verification status.

## 4. Micro-Sessions & Handoff Protocol (Ngắt phiên & Bàn giao gọn)
- **One task per session:** Close and reset the session immediately after completing a single self-contained deliverable (1 script, 1 bug fix, or 1 asset).
- **Compact Handoff Block:** When context grows long or switching tasks, output a structured summary (under 150 words) before resetting:
  - **Completed:** `[Files modified & core changes]`
  - **Current State:** `[Compile status / PlayMode test result]`
  - **Next Step:** `[Exact next file and target method]`
