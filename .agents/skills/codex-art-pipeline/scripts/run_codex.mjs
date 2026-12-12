#!/usr/bin/env node
/**
 * CLI helper to invoke local OpenAI Codex (`codex exec` / `codex exec resume`)
 * with automatic binary discovery, UTF-8 stdin prompt delivery, and JSON summary output.
 */

import { spawn, execFileSync } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";

function parseArgs(argv) {
  const opts = {
    cwd: process.cwd(),
    sandbox: "workspace-write",
    images: [],
    addDirs: [],
    resume: null,
    model: null,
    prompt: null,
    timeoutSeconds: 300,
  };

  for (let i = 0; i < argv.length; i += 1) {
    const arg = argv[i];
    if (arg === "--cwd") opts.cwd = argv[++i];
    else if (arg === "--sandbox") opts.sandbox = argv[++i];
    else if (arg === "--image" || arg === "-i") opts.images.push(argv[++i]);
    else if (arg === "--add-dir") opts.addDirs.push(argv[++i]);
    else if (arg === "--resume") opts.resume = argv[++i];
    else if (arg === "--model" || arg === "-m") opts.model = argv[++i];
    else if (arg === "--prompt" || arg === "-p") opts.prompt = argv[++i];
    else if (arg === "--timeout") opts.timeoutSeconds = Number(argv[++i]) || 300;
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

async function main() {
  const opts = parseArgs(process.argv.slice(2));
  const prompt = opts.prompt || (await readStdin());
  if (!prompt) {
    console.error("Usage: echo 'prompt' | node run_codex.mjs [--cwd DIR] [--image FILE] [--resume THREAD_ID]");
    process.exit(1);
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

  if (opts.model) args.push("-m", opts.model);
  if (!opts.resume) {
    for (const dir of opts.addDirs) args.push("--add-dir", dir);
  }
  for (const img of opts.images) args.push("-i", img);
  if (opts.resume) args.push(opts.resume);
  args.push("-");

  const child = spawn(codexBin, args, {
    cwd: opts.cwd,
    stdio: ["pipe", "pipe", "pipe"],
    windowsHide: true,
  });

  let buf = "";
  let stderr = "";
  let threadId = null;
  const errors = [];
  let timedOut = false;

  const timer = setTimeout(() => {
    timedOut = true;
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
        if (evt.type === "thread.started" && evt.thread_id) threadId = evt.thread_id;
        else if (evt.type === "error" && evt.message) errors.push(evt.message);
        else if (evt.type === "turn.failed" && evt.error?.message) errors.push(evt.error.message);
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

    const summary = {
      ok: !timedOut && code === 0 && errors.length === 0,
      timedOut,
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
