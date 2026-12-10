#!/usr/bin/env node
// Fast Unity-MCP caller cho project Demo1.
//
// Vì sao có file này: `unity-mcp-cli run-tool` mỗi lần gọi phải spawn một tiến trình
// node mới, nạp toàn bộ bundle CLI, đọc config/credential rồi mới POST tới plugin —
// đo thực tế mất ~0,45–0,64s cho một call tầm thường, trong khi POST thô tới plugin
// chỉ tốn 5–21ms. Script này POST thẳng tới HTTP API của plugin
// (`{host}/api/tools/{tool}`), tái sử dụng cách giải quyết host/token từ
// `UserSettings/AI-Game-Developer-Config.json`.
//
// Dùng:
//   node Tools/UnityMcp/invoke-unity-mcp.mjs rql-query --query "editor | select isPlaying"
//   node Tools/UnityMcp/invoke-unity-mcp.mjs csharp-exec --input-file <args.json>
//   node Tools/UnityMcp/invoke-unity-mcp.mjs --wait-ready 120     (chờ hết compile, thay cho sleep)
//   ... --use-cli        Ép đi qua unity-mcp-cli (gọi thẳng node, kèm --no-start khi server đang lên)
//   ... --idempotent     Cho phép tự retry/fallback khi kết nối đứt giữa chừng (domain reload)
//
// Exit code: 0 = tool chạy thành công, 1 = tool/server lỗi, 2 = lỗi cấu hình/cách dùng.

import { existsSync, readFileSync, writeFileSync, mkdtempSync } from 'fs';
import { tmpdir } from 'os';
import { dirname, join, resolve } from 'path';
import { spawnSync } from 'child_process';
import { fileURLToPath } from 'url';

const CONFIG_REL = join('UserSettings', 'AI-Game-Developer-Config.json');
const READONLY_TOOLS = new Set([
  'rql-query', 'rql-schema', 'script-read', 'package-list', 'package-search',
  'unity-tool-list', 'assetstore-library', 'screenshot-camera',
  'screenshot-game-view', 'screenshot-scene-view',
]);

function fail(code, message) {
  process.stderr.write(`ERROR: ${message}\n`);
  process.exit(code);
}

function resolveProjectRoot(explicit) {
  if (explicit) return resolve(explicit);
  if (existsSync(join(process.cwd(), CONFIG_REL))) return process.cwd();
  // Tools/UnityMcp/ -> project root là 2 cấp trên script.
  return resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
}

function loadConnection(projectRoot) {
  const configPath = join(projectRoot, CONFIG_REL);
  if (!existsSync(configPath)) {
    fail(2, `Không thấy ${configPath}. Hãy mở project trong Unity một lần để plugin ghi config.`);
  }
  let config;
  try {
    config = JSON.parse(readFileSync(configPath, 'utf-8'));
  } catch (err) {
    fail(2, `Config plugin không đọc được: ${err.message}`);
  }
  const host = (process.env.UNITY_MCP_HOST || config.host || 'http://localhost:26560').replace(/\/$/, '');
  const token = process.env.UNITY_MCP_TOKEN || config.token || '';
  return { host, token };
}

// ---------- args ----------
function parseArgs(argv) {
  const out = { positional: [], waitReadySec: 0, useCli: false, idempotent: false, noFallback: false, timeoutMs: 60000 };
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    const next = () => {
      if (i + 1 >= argv.length) fail(2, `Thiếu giá trị cho ${a}`);
      return argv[++i];
    };
    if (a === '--query') out.query = next();
    else if (a === '--code') out.code = next();
    else if (a === '--input-file') out.inputFile = next();
    else if (a === '--input-json') out.inputJson = next();
    else if (a === '--project') out.project = next();
    else if (a === '--timeout') out.timeoutMs = parseInt(next(), 10);
    else if (a === '--wait-ready') {
      const n = argv[i + 1] !== undefined && /^\d+$/.test(argv[i + 1]) ? parseInt(next(), 10) : 120;
      out.waitReadySec = n;
    } else if (a === '--use-cli') out.useCli = true;
    else if (a === '--idempotent') out.idempotent = true;
    else if (a === '--no-fallback') out.noFallback = true;
    else if (a === '--help' || a === '-h') out.help = true;
    else if (a.startsWith('--')) fail(2, `Không nhận flag ${a}. Chạy với --help để xem cách dùng.`);
    else out.positional.push(a);
  }
  return out;
}

function printHelp() {
  process.stdout.write(`Cách dùng:
  node invoke-unity-mcp.mjs <tool> [--query <rql> | --code <csharp> | --input-file <json> | --input-json <json>]
                            [--wait-ready [giây]] [--use-cli] [--idempotent] [--no-fallback]
                            [--timeout <ms>] [--project <path>]
  node invoke-unity-mcp.mjs --wait-ready [giây]    Chỉ chờ Editor hết compile rồi thoát

Ví dụ:
  node invoke-unity-mcp.mjs rql-query --query "editor | select isPlaying isCompiling"
  node invoke-unity-mcp.mjs csharp-exec --input-file args.json
`);
}

// ---------- HTTP tới plugin ----------
function sleep(ms) { return new Promise((r) => setTimeout(r, ms)); }

async function postTool(host, token, tool, body, timeoutMs) {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), timeoutMs);
  try {
    const res = await fetch(`${host}/api/tools/${encodeURIComponent(tool)}`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
      },
      body: JSON.stringify(body),
      signal: controller.signal,
    });
    const text = await res.text();
    let json = null;
    try { json = JSON.parse(text); } catch { /* giữ text thô */ }
    return { ok: res.ok, json, text };
  } finally {
    clearTimeout(timer);
  }
}

function printToolResult(result) {
  const { json, text } = result;
  if (json && Array.isArray(json.content)) {
    const parts = [];
    for (const item of json.content) {
      if (item.type === 'text' && typeof item.text === 'string') parts.push(item.text);
      else if (item.type) parts.push(`[${item.type} content omitted — ${JSON.stringify(item).length} chars; dùng --use-cli hoặc tool chụp ra file]`);
    }
    if (parts.length) { process.stdout.write(parts.join('\n') + '\n'); return; }
  }
  process.stdout.write(text.endsWith('\n') || text === '' ? text : text + '\n');
}

function toolErrorMessage(result) {
  const { json, text } = result;
  if (json && typeof json.error === 'string') return json.error;
  if (json && Array.isArray(json.content)) {
    const t = json.content.find((c) => c.type === 'text');
    if (t) return t.text;
  }
  return text.slice(0, 500);
}

// Chờ tới khi Editor hết compile (server trả lời + isCompiling=false). Poll 250ms —
// rẻ hơn nhiều so với ngủ mù một khoảng cố định, và không tốn chi phí cold-start CLI.
async function waitReady(host, token, timeoutSec) {
  const deadline = Date.now() + timeoutSec * 1000;
  for (;;) {
    try {
      const r = await postTool(host, token, 'rql-query', { query: 'editor | select isCompiling' }, 3000);
      if (r.ok && r.json && Array.isArray(r.json.content)) {
        const text = r.json.content.map((c) => c.text || '').join('\n');
        if (text.split('\n').map((s) => s.trim()).includes('false')) return true;
      }
    } catch { /* server đang reload — thử tiếp */ }
    if (Date.now() >= deadline) return false;
    await sleep(250);
  }
}

// ---------- CLI fallback (đi qua unity-mcp-cli, nhưng gọi thẳng node và kèm --no-start) ----------
function runViaCli(projectRoot, host, token, tool, body, serverUp) {
  const cliBin = process.env.UNITY_MCP_CLI_BIN
    || join(process.env.APPDATA || '', 'npm', 'node_modules', 'unity-mcp-cli', 'bin', 'unity-mcp-cli.js');
  if (!existsSync(cliBin)) fail(2, `Không thấy unity-mcp-cli tại ${cliBin}; đặt biến UNITY_MCP_CLI_BIN nếu CLI nằm chỗ khác.`);
  const tmp = mkdtempSync(join(tmpdir(), 'unity-mcp-')) + '/input.json';
  writeFileSync(tmp, JSON.stringify(body));
  const args = [cliBin, 'run-tool', tool, '--input-file', tmp];
  if (serverUp) args.push('--no-start', '--url', host, ...(token ? ['--token', token] : []));
  const r = spawnSync(process.execPath, args, { cwd: projectRoot, encoding: 'utf-8' });
  if (r.stdout) process.stdout.write(r.stdout);
  if (r.stderr) process.stderr.write(r.stderr);
  const out = (r.stdout || '') + (r.stderr || '');
  return out;
}

async function main() {
  const opts = parseArgs(process.argv.slice(2));
  if (opts.help) { printHelp(); return; }
  const projectRoot = resolveProjectRoot(opts.project);
  const { host, token } = loadConnection(projectRoot);

  if (opts.waitReadySec > 0) {
    const ready = await waitReady(host, token, opts.waitReadySec);
    if (!ready) fail(1, `Hết ${opts.waitReadySec}s mà Editor vẫn chưa sẵn sàng (đang compile/reload?).`);
    process.stderr.write('[unity-mcp] editor ready (not compiling)\n');
    if (!opts.positional[0]) return; // chỉ chờ, không gọi tool
  }

  const tool = opts.positional[0];
  if (!tool) { printHelp(); process.exit(2); }

  let body = {};
  if (opts.inputFile) body = JSON.parse(readFileSync(opts.inputFile, 'utf-8'));
  if (opts.inputJson) body = JSON.parse(opts.inputJson);
  if (opts.query !== undefined) body.query = opts.query;
  if (opts.code !== undefined) body.csharpCode = opts.code;

  const mayRetry = opts.idempotent || READONLY_TOOLS.has(tool);

  if (opts.useCli) {
    const up = await waitReady(host, token, 1);
    let out = runViaCli(projectRoot, host, token, tool, body, up);
    if (out.includes('plugin_reconnected') && mayRetry) {
      process.stderr.write('[unity-mcp] plugin reconnected — chờ Editor ổn định rồi retry 1 lần\n');
      await waitReady(host, token, 60);
      out = runViaCli(projectRoot, host, token, tool, body, true);
    }
    process.exit(out.includes('plugin_reconnected') || /(^|\n)ERROR:/.test(out) ? 1 : 0);
  }

  // Fast path: POST thẳng.
  let result;
  try {
    result = await postTool(host, token, tool, body, opts.timeoutMs);
  } catch (err) {
    const timedOut = err.name === 'AbortError';
    if (!timedOut && mayRetry && !opts.noFallback) {
      process.stderr.write('[unity-mcp] kết nối đứt trước khi có trả lời — chờ Editor rồi thử lại qua HTTP, sau đó mới fallback CLI\n');
      const ready = await waitReady(host, token, 90);
      if (ready) {
        try {
          result = await postTool(host, token, tool, body, opts.timeoutMs);
        } catch { result = null; }
      }
    }
    if (!result) {
      if (timedOut) fail(1, `Tool '${tool}' quá ${opts.timeoutMs}ms mà không trả lời (có thể vẫn đang chạy phía Editor).`);
      if (opts.noFallback) fail(1, `Không kết nối được tới plugin tại ${host}: ${err.message}`);
      process.stderr.write(`[unity-mcp] fast path không tới được server (${err.message}); fallback sang unity-mcp-cli (có thể tự khởi động Editor)\n`);
      const out = runViaCli(projectRoot, host, token, tool, body, false);
      process.exit(out.includes('plugin_reconnected') || /(^|\n)ERROR:/.test(out) ? 1 : 0);
    }
  }

  if (!result.ok || (result.json && result.json.status && result.json.status !== 'success') || (result.json && result.json.error)) {
    fail(1, toolErrorMessage(result));
  }
  printToolResult(result);
}

main().catch((err) => fail(1, err.stack || String(err)));
