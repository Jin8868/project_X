#!/usr/bin/env node
/**
 * CLI helper to invoke local OpenAI Codex (`codex exec` / `codex exec resume`)
 * with automatic binary discovery, UTF-8 prompt file/stdin delivery,
 * real-time threadId/progress logging (for safe resume), reasoning effort override,
 * and quota-exhaustion detection.
 */

import { spawn, execFileSync } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";

const VALID_EFFORTS = new Set(["low", "medium", "high", "xhigh"]);
const QUOTA_PATTERN = /(usage\s*limit|quota|rate\s*limit|too\s*many\s*requests|429|credit|limit\s*reached)/i;

function printUsage() {
  console.error(
    [
      "Usage:",
      "  node run_codex.mjs --prompt-file <file> [options]",
      "  node run_codex.mjs --prompt <text> [options]",
      "  Get-Content brief.txt -Raw | node run_codex.mjs [options]",
      "",
      "Options:",
      "  --cwd <dir>            Working directory (default: process.cwd())",
      "  --sandbox <mode>       read-only | workspace-write | danger-full-access (default: workspace-write)",
      "  --image, -i <file>     Attach reference image (repeatable)",
      "  --add-dir <dir>        Extra writable directory (repeatable)",
      "  --resume <threadId>    Resume an existing Codex thread instead of starting fresh",
      "  --model, -m <model>    Model override",
      "  --effort <level>       Reasoning effort override: low | medium | high | xhigh",
      "  --prompt, -p <text>    Inline prompt string",
      "  --prompt-file <file>   UTF-8 prompt file path",
      "  --timeout <seconds>    Timeout in seconds (default: 600)",
      "  --help, -h             Show this help",
    ].join("\n")
  );
}

function parseArgs(argv) {
  const opts = {
    cwd: process.cwd(),
    sandbox: "workspace-write",
    images: [],
    addDirs: [],
    resume: null,
    model: null,
    effort: null,
    prompt: null,
    promptFile: null,
    timeoutSeconds: 600,
    help: false,
  };

  function requireValue(flag, idx) {
    if (idx + 1 >= argv.length) {
      throw new Error(`Missing value for flag: ${flag}`);
    }
    return argv[idx + 1];
  }

  for (let i = 0; i < argv.length; i += 1) {
    const arg = argv[i];
    if (arg === "--help" || arg === "-h") {
      opts.help = true;
    } else if (arg === "--cwd") {
      opts.cwd = requireValue(arg, i++);
    } else if (arg === "--sandbox") {
      opts.sandbox = requireValue(arg, i++);
    } else if (arg === "--image" || arg === "-i") {
      opts.images.push(requireValue(arg, i++));
    } else if (arg === "--add-dir") {
      opts.addDirs.push(requireValue(arg, i++));
    } else if (arg === "--resume") {
      opts.resume = requireValue(arg, i++);
    } else if (arg === "--model" || arg === "-m") {
      opts.model = requireValue(arg, i++);
    } else if (arg === "--effort") {
      opts.effort = requireValue(arg, i++).toLowerCase();
      if (!VALID_EFFORTS.has(opts.effort)) {
        throw new Error(`Invalid --effort "${opts.effort}". Expected one of: low, medium, high, xhigh.`);
      }
    } else if (arg === "--prompt" || arg === "-p") {
      opts.prompt = requireValue(arg, i++);
    } else if (arg === "--prompt-file") {
      opts.promptFile = requireValue(arg, i++);
    } else if (arg === "--timeout") {
      const val = Number(requireValue(arg, i++));
      if (!Number.isFinite(val) || val <= 0) {
        throw new Error(`Invalid --timeout value.`);
      }
      opts.timeoutSeconds = val;
    } else {
      throw new Error(`Unknown argument: ${arg}`);
    }
  }
  return opts;
}

function resolveCodexBinary() {
  if (process.env.CODEX_BIN && fs.existsSync(process.env.CODEX_BIN)) {
    return process.env.CODEX_BIN;
  }

  try {
    const cmd = process.platform === "win32" ? "where" : "which";
    const out = execFileSync(cmd, ["codex"], {
      encoding: "utf8",
      stdio: ["ignore", "pipe", "ignore"],
    }).trim();
    const first = out.split(/\r?\n/).map((l) => l.trim()).find(Boolean);
    if (first && fs.existsSync(first)) return first;
  } catch {
    // fallback to bundled binaries
  }

  const candidates = [];
  if (process.platform === "win32") {
    const localAppData = process.env.LOCALAPPDATA || path.join(os.homedir(), "AppData", "Local");
    const desktopBinRoot = path.join(localAppData, "OpenAI", "Codex", "bin");
    collect(desktopBinRoot, "codex.exe", 2, candidates);

    for (const root of [
      path.join(os.homedir(), ".vscode", "extensions"),
      path.join(os.homedir(), ".antigravity", "extensions"),
    ]) {
      if (!fs.existsSync(root)) continue;
      for (const entry of safeReadDir(root)) {
        if (!entry.toLowerCase().startsWith("openai.chatgpt-")) continue;
        const bin = path.join(root, entry, "bin", "windows-x86_64", "codex.exe");
        if (fs.existsSync(bin)) candidates.push(bin);
      }
    }
  }

  if (candidates.length === 0) {
    throw new Error("Unable to locate codex executable.");
  }
  candidates.sort((a, b) => safeMtime(b) - safeMtime(a));
  return candidates[0];
}

function collect(dir, targetName, depth, out) {
  if (depth < 0 || !fs.existsSync(dir)) return;
  for (const entry of safeReadDir(dir)) {
    const full = path.join(dir, entry);
    let stat;
    try {
      stat = fs.statSync(full);
    } catch {
      continue;
    }
    if (stat.isFile() && entry.toLowerCase() === targetName.toLowerCase()) out.push(full);
    else if (stat.isDirectory() && depth > 0) collect(full, targetName, depth - 1, out);
  }
}

function safeReadDir(dir) {
  try {
    return fs.readdirSync(dir);
  } catch {
    return [];
  }
}

function safeMtime(p) {
  try {
    return fs.statSync(p).mtimeMs;
  } catch {
    return 0;
  }
}

async function readStdin() {
  if (process.stdin.isTTY) return "";
  const chunks = [];
  for await (const chunk of process.stdin) {
    chunks.push(chunk);
  }
  return Buffer.concat(chunks).toString("utf8").trim();
}

function resolvePrompt(opts) {
  if (opts.promptFile) {
    if (!fs.existsSync(opts.promptFile)) {
      throw new Error(`Prompt file not found: ${opts.promptFile}`);
    }
    return fs.readFileSync(opts.promptFile, "utf8").trim();
  }
  return opts.prompt || "";
}

async function main() {
  let opts;
  try {
    opts = parseArgs(process.argv.slice(2));
  } catch (err) {
    console.error(`[run_codex] ${err instanceof Error ? err.message : String(err)}`);
    printUsage();
    process.exit(1);
  }

  if (opts.help) {
    printUsage();
    process.exit(0);
  }

  const prompt = resolvePrompt(opts) || (await readStdin());
  if (!prompt) {
    console.error("[run_codex] Empty prompt. Provide --prompt-file, --prompt, or pipe UTF-8 stdin.");
    printUsage();
    process.exit(1);
  }

  for (const img of opts.images) {
    if (!fs.existsSync(img)) {
      throw new Error(`Reference image not found: ${img}`);
    }
  }

  const codexBin = resolveCodexBinary();
  const tempDir = fs.mkdtempSync(path.join(os.tmpdir(), "codex-art-"));
  const lastMsgFile = path.join(tempDir, "last_message.txt");

  const args = opts.resume
    ? [
        "exec",
        "resume",
        "--skip-git-repo-check",
        "-c",
        'approval_policy="never"',
        "--json",
        "-o",
        lastMsgFile,
      ]
    : [
        "exec",
        "--skip-git-repo-check",
        "-C",
        opts.cwd,
        "-s",
        opts.sandbox,
        "-c",
        'approval_policy="never"',
        "--json",
        "-o",
        lastMsgFile,
      ];

  if (opts.effort) {
    args.push("-c", `model_reasoning_effort="${opts.effort}"`);
  }
  if (opts.model) args.push("-m", opts.model);
  if (!opts.resume) {
    for (const dir of opts.addDirs) args.push("--add-dir", dir);
  }
  for (const img of opts.images) args.push("-i", img);
  if (opts.resume) args.push(opts.resume);
  args.push("-");

  console.error(
    `[codex] starting mode=${opts.resume ? "resume" : "new"} effort=${opts.effort || "config-default"} timeout=${opts.timeoutSeconds}s images=${opts.images.length}`
  );

  const child = spawn(codexBin, args, {
    cwd: opts.cwd,
    stdio: ["pipe", "pipe", "pipe"],
    windowsHide: true,
  });

  let buf = "";
  let stderr = "";
  let threadId = opts.resume || null;
  const errors = [];
  let timedOut = false;

  const timer = setTimeout(() => {
    timedOut = true;
    console.error(
      `[codex] timeout after ${opts.timeoutSeconds}s (threadId=${threadId || "none"}). Do NOT blind-retry; inspect outputs or resume.`
    );
    try {
      child.kill();
    } catch {
      // ignore
    }
  }, opts.timeoutSeconds * 1000);

  child.stdout.setEncoding("utf8");
  child.stdout.on("data", (chunk) => {
    buf += chunk;
    let idx;
    while ((idx = buf.indexOf("\n")) !== -1) {
      const line = buf.slice(0, idx).trim();
      buf = buf.slice(idx + 1);
      if (!line) continue;
      try {
        const evt = JSON.parse(line);
        if (evt.type === "thread.started" && evt.thread_id) {
          threadId = evt.thread_id;
          console.error(`[codex] threadId=${threadId}`);
        } else if (evt.type === "turn.started") {
          console.error(`[codex] turn.started`);
        } else if (evt.type === "item.completed" && evt.item?.type) {
          console.error(`[codex] item.completed type=${evt.item.type}`);
        } else if (evt.type === "error" && evt.message) {
          errors.push(evt.message);
          console.error(`[codex] error=${evt.message}`);
        } else if (evt.type === "turn.failed" && evt.error?.message) {
          errors.push(evt.error.message);
          console.error(`[codex] turn.failed=${evt.error.message}`);
        }
      } catch {
        // ignore non-JSON line
      }
    }
  });

  child.stderr.setEncoding("utf8");
  child.stderr.on("data", (chunk) => {
    stderr += chunk;
  });

  child.on("close", (code) => {
    clearTimeout(timer);
    let finalMessage = "";
    try {
      if (fs.existsSync(lastMsgFile)) {
        finalMessage = fs.readFileSync(lastMsgFile, "utf8").trim();
      }
    } catch {
      // ignore
    }
    try {
      fs.rmSync(tempDir, { recursive: true, force: true });
    } catch {
      // ignore
    }

    const combinedErrors = `${errors.join("\n")}\n${stderr}`;
    const quotaExhausted = QUOTA_PATTERN.test(combinedErrors);

    const summary = {
      ok: !timedOut && code === 0 && errors.length === 0,
      timedOut,
      quotaExhausted,
      exitCode: code,
      codexBinary: codexBin,
      threadId,
      finalMessage,
      errors,
      stderr: stderr.trim(),
    };
    console.log(JSON.stringify(summary, null, 2));
    process.exit(summary.ok ? 0 : 1);
  });

  child.stdin.write(prompt, "utf8");
  child.stdin.end();
}

main().catch((err) => {
  console.error(err instanceof Error ? err.message : String(err));
  process.exit(1);
});
