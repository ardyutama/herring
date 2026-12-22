import { spawn, spawnSync } from 'node:child_process'
import { randomBytes } from 'node:crypto'
import fs from 'node:fs'
import net from 'node:net'
import path from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'

const SCRIPT_DIR = path.dirname(fileURLToPath(import.meta.url))
const REPO_ROOT = path.resolve(SCRIPT_DIR, '../../../..')
const RUNTIME_BASE = '/tmp/herring-verify'
const EVIDENCE_BASE = '/tmp/herring-verify-evidence'

const SEEDED_VACANCIES = [
  'Field Technician — Surabaya',
  'Warehouse Supervisor — Bekasi',
  'People Operations Specialist',
  'Product Designer',
]

function fail(message, details) {
  const out = { ok: false, error: message, ...(details ? { details } : {}) }
  console.error(JSON.stringify(out, null, 2))
  process.exit(1)
}

function parseFlags(args) {
  const flags = {}
  const positionals = []
  for (let i = 0; i < args.length; i++) {
    const arg = args[i]
    if (arg.startsWith('--')) {
      const key = arg.slice(2)
      const next = args[i + 1]
      if (next === undefined || next.startsWith('--')) {
        flags[key] = true
      } else {
        flags[key] = next
        i++
      }
    } else {
      positionals.push(arg)
    }
  }
  return { flags, positionals }
}

function gitHead() {
  const res = spawnSync('git', ['rev-parse', 'HEAD'], {
    cwd: REPO_ROOT,
    encoding: 'utf8',
  })
  return res.status === 0 ? res.stdout.trim() : 'unknown'
}

function getFreePort() {
  return new Promise((resolve, reject) => {
    const server = net.createServer()
    server.unref()
    server.on('error', reject)
    server.listen(0, '127.0.0.1', () => {
      const { port } = server.address()
      server.close(() => resolve(port))
    })
  })
}

function sleep(ms) {
  return new Promise((resolve) => setTimeout(resolve, ms))
}

function isPidAlive(pid) {
  if (!pid || typeof pid !== 'number') return false
  try {
    process.kill(pid, 0)
    return true
  } catch {
    return false
  }
}

function killProcessGroup(pid) {
  if (!pid || typeof pid !== 'number') return
  const targets = [-pid, pid]
  for (const target of targets) {
    try {
      process.kill(target, 'SIGTERM')
    } catch {}
  }
  const deadline = Date.now() + 3000
  while (Date.now() < deadline && isPidAlive(pid)) {
    spawnSync('sleep', ['0.1'])
  }
  if (isPidAlive(pid)) {
    for (const target of targets) {
      try {
        process.kill(target, 'SIGKILL')
      } catch {}
    }
  }
}

function findChromeBinary() {
  const candidates = [
    process.env.CHROME_BIN,
    '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome',
    '/Applications/Chromium.app/Contents/MacOS/Chromium',
    '/usr/bin/google-chrome',
    '/usr/bin/chromium',
    '/usr/bin/chromium-browser',
  ].filter(Boolean)

  for (const candidate of candidates) {
    if (fs.existsSync(candidate)) return candidate
  }

  for (const name of ['google-chrome', 'chromium', 'chromium-browser']) {
    const res = spawnSync('which', [name], { encoding: 'utf8' })
    if (res.status === 0 && res.stdout.trim()) return res.stdout.trim()
  }

  fail('Could not find Google Chrome or Chromium. Set CHROME_BIN to a Chrome executable path.')
}

function stateFilePath(runId) {
  return path.join(RUNTIME_BASE, runId, 'state.json')
}

function loadState(runId) {
  if (!runId) fail('Missing required --run <run-id> flag.')
  const file = stateFilePath(runId)
  if (!fs.existsSync(file)) {
    fail(`No verification run found for id "${runId}". Expected ${file}.`)
  }
  return JSON.parse(fs.readFileSync(file, 'utf8'))
}

function spawnDetached(command, args, options, logPath) {
  const logFd = fs.openSync(logPath, 'a')
  const child = spawn(command, args, {
    ...options,
    detached: true,
    stdio: ['ignore', logFd, logFd],
  })
  child.unref()
  fs.closeSync(logFd)
  return child.pid
}

function readTail(filePath, lines = 40) {
  if (!fs.existsSync(filePath)) return ''
  return fs.readFileSync(filePath, 'utf8').split('\n').slice(-lines).join('\n')
}

async function waitFor(label, timeoutMs, fn) {
  const deadline = Date.now() + timeoutMs
  let lastError = null
  while (Date.now() < deadline) {
    try {
      const value = await fn()
      if (value) return value
    } catch (err) {
      lastError = err
    }
    await sleep(300)
  }
  throw new Error(
    `Timed out waiting for ${label} after ${timeoutMs}ms${lastError ? `: ${lastError.message}` : ''}`,
  )
}

function performCleanup(state) {
  const actions = []
  if (state.chromePid) {
    killProcessGroup(state.chromePid)
    actions.push(`stopped chrome pid ${state.chromePid}`)
  }
  if (state.uiPid) {
    killProcessGroup(state.uiPid)
    actions.push(`stopped ui pid ${state.uiPid}`)
  }
  if (state.apiPid) {
    killProcessGroup(state.apiPid)
    actions.push(`stopped api pid ${state.apiPid}`)
  }
  if (state.pgContainerName) {
    spawnSync('docker', ['rm', '-f', state.pgContainerName], { stdio: 'ignore' })
    actions.push(`removed docker container ${state.pgContainerName}`)
  }
  if (state.runDir && state.runDir.startsWith(RUNTIME_BASE) && fs.existsSync(state.runDir)) {
    fs.rmSync(state.runDir, { recursive: true, force: true })
    actions.push(`removed runtime dir ${state.runDir}`)
  }
  return actions
}

async function cmdLaunch(flags) {
  const dockerCheck = spawnSync('docker', ['info'], { stdio: 'ignore' })
  if (dockerCheck.status !== 0) {
    fail('Docker daemon is not running. Start Docker Desktop (or your Docker daemon) before launching.')
  }

  const chromeBin = findChromeBinary()
  const runId =
    flags.run ||
    `run-${new Date().toISOString().replace(/[:.]/g, '-').slice(0, 19)}-${process.pid}`
  if (!/^[a-zA-Z0-9._-]+$/.test(runId)) {
    fail(`Invalid --run id "${runId}". Use alphanumeric characters, dots, dashes, or underscores.`)
  }

  const runDir = path.join(RUNTIME_BASE, runId)
  if (fs.existsSync(runDir)) {
    fail(`Runtime directory ${runDir} already exists. Choose a new --run id or run cleanup first.`)
  }

  const evidenceDir = path.join(EVIDENCE_BASE, runId)
  const storageDir = path.join(runDir, 'private-files')
  const chromeProfileDir = path.join(runDir, 'chrome-profile')
  fs.mkdirSync(storageDir, { recursive: true })
  fs.mkdirSync(chromeProfileDir, { recursive: true })
  fs.mkdirSync(evidenceDir, { recursive: true })

  const pgPort = await getFreePort()
  const apiPort = await getFreePort()
  const uiPort = await getFreePort()
  const cdpPort = await getFreePort()

  const pgPassword = randomBytes(16).toString('hex')
  const pgContainerName = `herring-verify-${runId.replace(/[^a-zA-Z0-9_.-]/g, '-')}`
  const apiUrl = `http://127.0.0.1:${apiPort}`
  const uiUrl = `http://127.0.0.1:${uiPort}`
  const apiLog = path.join(runDir, 'api.log')
  const uiLog = path.join(runDir, 'ui.log')
  const chromeLog = path.join(runDir, 'chrome.log')

  const state = {
    runId,
    gitCommit: gitHead(),
    startedAt: new Date().toISOString(),
    runDir,
    evidenceDir,
    storageDir,
    pgContainerName,
    pgPort,
    apiUrl,
    uiUrl,
    cdpPort,
    apiPid: null,
    uiPid: null,
    chromePid: null,
    logs: { apiLog, uiLog, chromeLog },
  }

  try {
    const pgStart = spawnSync(
      'docker',
      [
        'run',
        '-d',
        '--rm',
        '--name',
        pgContainerName,
        '-p',
        `127.0.0.1:${pgPort}:5432`,
        '-e',
        'POSTGRES_USER=postgres',
        '-e',
        `POSTGRES_PASSWORD=${pgPassword}`,
        '-e',
        'POSTGRES_DB=herring',
        'postgres:18-alpine',
      ],
      { encoding: 'utf8' },
    )
    if (pgStart.status !== 0) {
      throw new Error(`Failed to start PostgreSQL container: ${pgStart.stderr || pgStart.stdout}`)
    }

    await waitFor('PostgreSQL to accept queries', 30000, () => {
      const ready = spawnSync(
        'docker',
        [
          'exec',
          pgContainerName,
          'psql',
          '-U',
          'postgres',
          '-d',
          'herring',
          '-tAc',
          'SELECT 1',
        ],
        { encoding: 'utf8' },
      )
      return ready.status === 0 && ready.stdout.trim() === '1'
    })

    const clientDir = path.join(REPO_ROOT, 'src/Herring.Client')
    if (!fs.existsSync(path.join(clientDir, 'node_modules/.bin/vite'))) {
      const install = spawnSync('npm', ['install'], {
        cwd: clientDir,
        encoding: 'utf8',
      })
      if (install.status !== 0) {
        throw new Error(`npm install failed:\n${install.stderr || install.stdout}`)
      }
    }

    const build = spawnSync(
      'dotnet',
      ['build', 'src/Herring.Web.Api/Herring.Web.Api.csproj', '--nologo', '-v', 'quiet'],
      { cwd: REPO_ROOT, encoding: 'utf8' },
    )
    if (build.status !== 0) {
      throw new Error(`dotnet build failed:\n${build.stdout}\n${build.stderr}`)
    }

    const connStr = `Host=127.0.0.1;Port=${pgPort};Database=herring;Username=postgres;Password=${pgPassword}`
    state.apiPid = spawnDetached(
      'dotnet',
      [
        'run',
        '--no-build',
        '--no-launch-profile',
        '--project',
        'src/Herring.Web.Api/Herring.Web.Api.csproj',
      ],
      {
        cwd: REPO_ROOT,
        env: {
          ...process.env,
          ASPNETCORE_ENVIRONMENT: 'Development',
          ASPNETCORE_URLS: apiUrl,
          ConnectionStrings__Database: connStr,
          FileStorage__RootPath: storageDir,
        },
      },
      apiLog,
    )

    await waitFor('Web API migrations and seed data', 45000, async () => {
      if (!isPidAlive(state.apiPid)) {
        throw new Error(`API process exited early.\n${readTail(apiLog)}`)
      }
      const res = await fetch(`${apiUrl}/api/vacancies`)
      if (!res.ok) return false
      const items = await res.json()
      if (!Array.isArray(items)) return false
      const titles = new Set(items.map((v) => v.title))
      return SEEDED_VACANCIES.every((title) => titles.has(title))
    })

    const viteConfigPath = path.join(runDir, 'vite.verify.config.mjs')
    const baseViteConfigUrl = pathToFileURL(path.join(clientDir, 'vite.config.ts')).href
    fs.writeFileSync(
      viteConfigPath,
      [
        `import baseConfig from ${JSON.stringify(baseViteConfigUrl)};`,
        'export default {',
        '  ...baseConfig,',
        '  server: {',
        '    ...(baseConfig.server ?? {}),',
        `    host: '127.0.0.1',`,
        `    port: ${uiPort},`,
        '    strictPort: true,',
        '    proxy: {',
        `      '/api': { target: ${JSON.stringify(apiUrl)} },`,
        '    },',
        '  },',
        '};',
        '',
      ].join('\n'),
    )

    state.uiPid = spawnDetached(
      path.join(clientDir, 'node_modules/.bin/vite'),
      ['--config', viteConfigPath, '--host', '127.0.0.1', '--port', String(uiPort), '--strictPort'],
      { cwd: clientDir, env: process.env },
      uiLog,
    )

    await waitFor('Vite dev server and /api proxy', 30000, async () => {
      if (!isPidAlive(state.uiPid)) {
        throw new Error(`Vite process exited early.\n${readTail(uiLog)}`)
      }
      const [pageRes, apiRes] = await Promise.all([
        fetch(`${uiUrl}/`),
        fetch(`${uiUrl}/api/vacancies`),
      ])
      return pageRes.ok && apiRes.ok
    })

    state.chromePid = spawnDetached(
      chromeBin,
      [
        '--headless=new',
        `--remote-debugging-port=${cdpPort}`,
        `--user-data-dir=${chromeProfileDir}`,
        '--window-size=1440,900',
        '--no-first-run',
        '--no-default-browser-check',
        '--disable-gpu',
        'about:blank',
      ],
      { cwd: runDir, env: process.env },
      chromeLog,
    )

    await waitFor('Headless Chrome CDP target', 20000, async () => {
      if (!isPidAlive(state.chromePid)) {
        throw new Error(`Chrome exited early.\n${readTail(chromeLog)}`)
      }
      const res = await fetch(`http://127.0.0.1:${cdpPort}/json/list`)
      if (!res.ok) return false
      const targets = await res.json()
      return targets.some((t) => t.type === 'page' && t.webSocketDebuggerUrl)
    })

    fs.writeFileSync(stateFilePath(runId), JSON.stringify(state, null, 2))
    console.log(
      JSON.stringify(
        {
          ok: true,
          runId,
          gitCommit: state.gitCommit,
          uiUrl,
          apiUrl,
          pgContainerName,
          pgPort,
          cdpPort,
          storageDir,
          evidenceDir,
        },
        null,
        2,
      ),
    )
  } catch (err) {
    performCleanup(state)
    fail(err.message, {
      apiLogTail: readTail(apiLog),
      uiLogTail: readTail(uiLog),
      chromeLogTail: readTail(chromeLog),
    })
  }
}

async function cmdDoctor(flags) {
  const state = loadState(flags.run)
  const checks = {}
  let ok = true

  const currentCommit = gitHead()
  checks.gitCommit = {
    expected: state.gitCommit,
    current: currentCommit,
    matches: state.gitCommit === currentCommit,
  }
  if (!checks.gitCommit.matches) ok = false

  const containerInspect = spawnSync(
    'docker',
    ['inspect', '-f', '{{.State.Running}}', state.pgContainerName],
    { encoding: 'utf8' },
  )
  checks.postgres = {
    container: state.pgContainerName,
    running: containerInspect.status === 0 && containerInspect.stdout.trim() === 'true',
  }
  if (!checks.postgres.running) ok = false

  checks.processes = {
    apiAlive: isPidAlive(state.apiPid),
    uiAlive: isPidAlive(state.uiPid),
    chromeAlive: isPidAlive(state.chromePid),
  }
  if (!checks.processes.apiAlive || !checks.processes.uiAlive || !checks.processes.chromeAlive) {
    ok = false
  }

  try {
    const res = await fetch(`${state.uiUrl}/api/vacancies`)
    const body = res.ok ? await res.json() : null
    checks.uiAndApiProxy = {
      url: `${state.uiUrl}/api/vacancies`,
      status: res.status,
      vacancyCount: Array.isArray(body) ? body.length : null,
      ok: res.ok && Array.isArray(body),
    }
    if (!checks.uiAndApiProxy.ok) ok = false
  } catch (err) {
    checks.uiAndApiProxy = { ok: false, error: err.message }
    ok = false
  }

  try {
    const res = await fetch(`http://127.0.0.1:${state.cdpPort}/json/version`)
    const version = res.ok ? await res.json() : null
    checks.chromeCdp = {
      ok: res.ok && Boolean(version?.Browser),
      browser: version?.Browser ?? null,
    }
    if (!checks.chromeCdp.ok) ok = false
  } catch (err) {
    checks.chromeCdp = { ok: false, error: err.message }
    ok = false
  }

  const report = {
    ok,
    runId: state.runId,
    uiUrl: state.uiUrl,
    apiUrl: state.apiUrl,
    storageDir: state.storageDir,
    evidenceDir: state.evidenceDir,
    checks,
  }
  console.log(JSON.stringify(report, null, 2))
  if (!ok) process.exit(1)
}

function cmdCleanup(flags) {
  const state = loadState(flags.run)
  const actions = performCleanup(state)
  console.log(
    JSON.stringify(
      {
        ok: true,
        runId: state.runId,
        actions,
        evidenceDirRetained: state.evidenceDir,
      },
      null,
      2,
    ),
  )
}

async function cmdApi(flags) {
  const state = loadState(flags.run)
  const reqPath = flags.path
  if (!reqPath) fail('Missing --path </api/...> for api command.')
  const method = (flags.method || 'GET').toUpperCase()
  const url = `${state.uiUrl}${reqPath.startsWith('/') ? reqPath : `/${reqPath}`}`
  const res = await fetch(url, { method })
  const text = await res.text()
  let parsed = text
  try {
    parsed = JSON.parse(text)
  } catch {}
  console.log(JSON.stringify({ ok: res.ok, status: res.status, url, body: parsed }, null, 2))
  if (!res.ok) process.exit(1)
}

class CdpClient {
  constructor(ws) {
    this.ws = ws
    this.nextId = 1
    this.pending = new Map()
    ws.addEventListener('message', (event) => {
      const msg = JSON.parse(event.data)
      if (msg.id && this.pending.has(msg.id)) {
        const { resolve, reject } = this.pending.get(msg.id)
        this.pending.delete(msg.id)
        if (msg.error) reject(new Error(`${msg.error.message} (${msg.error.code})`))
        else resolve(msg.result)
      }
    })
  }

  static async connect(cdpPort) {
    const res = await fetch(`http://127.0.0.1:${cdpPort}/json/list`)
    if (!res.ok) throw new Error(`CDP target list failed (${res.status})`)
    const targets = await res.json()
    const page = targets.find((t) => t.type === 'page' && t.webSocketDebuggerUrl)
    if (!page) throw new Error('No open Chrome page target found.')

    const ws = new WebSocket(page.webSocketDebuggerUrl)
    await new Promise((resolve, reject) => {
      ws.addEventListener('open', resolve, { once: true })
      ws.addEventListener('error', (err) => reject(new Error(`CDP WebSocket error: ${err.message || err}`)), {
        once: true,
      })
    })
    const client = new CdpClient(ws)
    await client.send('Page.enable')
    await client.send('Runtime.enable')
    await client.send('DOM.enable')
    await client.send('Accessibility.enable')
    return client
  }

  send(method, params = {}) {
    const id = this.nextId++
    return new Promise((resolve, reject) => {
      this.pending.set(id, { resolve, reject })
      this.ws.send(JSON.stringify({ id, method, params }))
    })
  }

  async evalJson(expression) {
    const result = await this.send('Runtime.evaluate', {
      expression,
      awaitPromise: true,
      returnByValue: true,
    })
    if (result.exceptionDetails) {
      throw new Error(
        result.exceptionDetails.exception?.description ||
          result.exceptionDetails.text ||
          'Page evaluation error',
      )
    }
    return result.result?.value
  }

  close() {
    this.ws.close()
  }
}

const FINDER_HELPER = `
  function normalize(text) {
    return String(text ?? '').replace(/\\s+/g, ' ').trim();
  }
  function isVisible(el) {
    if (!el || !(el instanceof Element)) return false;
    const style = window.getComputedStyle(el);
    if (style.display === 'none' || style.visibility === 'hidden' || style.opacity === '0') return false;
    const rect = el.getBoundingClientRect();
    return rect.width > 0 && rect.height > 0;
  }
  function implicitRole(el) {
    const explicit = el.getAttribute('role');
    if (explicit) return explicit;
    const tag = el.tagName.toLowerCase();
    if (tag === 'button') return 'button';
    if (tag === 'a' && el.hasAttribute('href')) return 'link';
    if (tag === 'textarea') return 'textbox';
    if (tag === 'select') return 'combobox';
    if (tag === 'tr') return 'row';
    if (tag === 'input') {
      const type = (el.getAttribute('type') || 'text').toLowerCase();
      if (type === 'checkbox') return 'checkbox';
      if (type === 'radio') return 'radio';
      if (type === 'number') return 'spinbutton';
      if (type === 'search') return 'searchbox';
      if (['button', 'submit', 'reset'].includes(type)) return 'button';
      return 'textbox';
    }
    return '';
  }
  function accessibleName(el) {
    const ariaLabel = el.getAttribute('aria-label');
    if (ariaLabel) return normalize(ariaLabel);
    const labelledBy = el.getAttribute('aria-labelledby');
    if (labelledBy) {
      const text = labelledBy
        .split(/\\s+/)
        .map((id) => document.getElementById(id)?.textContent || '')
        .join(' ');
      if (normalize(text)) return normalize(text);
    }
    if (el.id) {
      const label = document.querySelector('label[for="' + CSS.escape(el.id) + '"]');
      if (label && normalize(label.textContent)) return normalize(label.textContent);
    }
    const parentLabel = el.closest('label');
    if (parentLabel && ['INPUT', 'TEXTAREA', 'SELECT'].includes(el.tagName)) {
      const clone = parentLabel.cloneNode(true);
      clone.querySelectorAll('input,textarea,select').forEach((n) => n.remove());
      if (normalize(clone.textContent)) return normalize(clone.textContent);
    }
    const title = el.getAttribute('title');
    const placeholder = el.getAttribute('placeholder');
    if (['INPUT', 'TEXTAREA', 'SELECT'].includes(el.tagName)) {
      return normalize(placeholder || title || '');
    }
    return normalize(el.innerText || el.textContent || title || '');
  }
  function roleMatches(el, wanted) {
    const actual = implicitRole(el);
    if (!wanted) return true;
    if (actual === wanted) return true;
    if (wanted === 'textbox' && ['textbox', 'searchbox', 'spinbutton'].includes(actual)) return true;
    return false;
  }
  function findElement(role, name, exact) {
    const all = Array.from(document.querySelectorAll('*'));
    const wanted = normalize(name);
    const matches = all.filter((el) => {
      if (!isVisible(el)) return false;
      if (!roleMatches(el, role)) return false;
      const actualName = accessibleName(el);
      if (!wanted) return true;
      return exact ? actualName === wanted : actualName.toLowerCase().includes(wanted.toLowerCase());
    });
    const inDialog = matches.filter((el) => el.closest('[role="dialog"]'));
    const pool = inDialog.length > 0 ? inDialog : matches;
    const exactMatch = pool.find((el) => accessibleName(el).toLowerCase() === wanted.toLowerCase());
    return exactMatch || pool[0] || null;
  }
`

function formatAxTree(nodes) {
  const byId = new Map(nodes.map((n) => [n.nodeId, n]))
  const lines = []

  function walk(nodeId, depth) {
    const node = byId.get(nodeId)
    if (!node || node.ignored) {
      for (const childId of node?.childIds || []) walk(childId, depth)
      return
    }
    const role = node.role?.value || ''
    const name = (node.name?.value || '').replace(/\s+/g, ' ').trim()
    const props = []
    for (const prop of node.properties || []) {
      if (['checked', 'pressed', 'disabled', 'expanded', 'selected', 'level', 'focused'].includes(prop.name)) {
        if (prop.value?.value !== false && prop.value?.value !== undefined) {
          props.push(`${prop.name}=${prop.value.value}`)
        }
      }
    }
    const skipWrapper =
      ['generic', 'none', 'presentation', 'InlineTextBox', 'StaticText'].includes(role) &&
      props.length === 0 &&
      !name
    const isTextLeaf = role === 'StaticText' || role === 'InlineTextBox'
    if (isTextLeaf) {
      return
    }
    let nextDepth = depth
    if (!skipWrapper && (name || role !== 'generic')) {
      const indent = '  '.repeat(depth)
      const label = name ? ` "${name}"` : ''
      const propStr = props.length ? ` [${props.join(', ')}]` : ''
      lines.push(`${indent}- ${role}${label}${propStr}`)
      nextDepth = depth + 1
    }
    for (const childId of node.childIds || []) walk(childId, nextDepth)
  }

  if (nodes.length > 0) walk(nodes[0].nodeId, 0)
  return lines.join('\n')
}

const KEY_DEFS = {
  Enter: { key: 'Enter', code: 'Enter', windowsVirtualKeyCode: 13 },
  Escape: { key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 },
  Tab: { key: 'Tab', code: 'Tab', windowsVirtualKeyCode: 9 },
  ArrowLeft: { key: 'ArrowLeft', code: 'ArrowLeft', windowsVirtualKeyCode: 37 },
  ArrowRight: { key: 'ArrowRight', code: 'ArrowRight', windowsVirtualKeyCode: 39 },
  ArrowUp: { key: 'ArrowUp', code: 'ArrowUp', windowsVirtualKeyCode: 38 },
  ArrowDown: { key: 'ArrowDown', code: 'ArrowDown', windowsVirtualKeyCode: 40 },
  Space: { key: ' ', code: 'Space', text: ' ', windowsVirtualKeyCode: 32 },
}

async function dispatchKey(cdp, keySpec) {
  const parts = keySpec.split('+')
  const mainKey = parts[parts.length - 1]
  let modifiers = 0
  if (parts.includes('Alt')) modifiers |= 1
  if (parts.includes('Control') || parts.includes('Ctrl')) modifiers |= 2
  if (parts.includes('Meta')) modifiers |= 4
  if (parts.includes('Shift')) modifiers |= 8

  let def = KEY_DEFS[mainKey]
  if (!def) {
    const ch = mainKey
    const upper = ch.toUpperCase()
    const code = /^[A-Z]$/.test(upper)
      ? `Key${upper}`
      : /^[0-9]$/.test(ch)
        ? `Digit${ch}`
        : ''
    const key = modifiers & 8 ? upper : ch
    def = {
      key,
      code,
      text: key.length === 1 ? key : undefined,
      windowsVirtualKeyCode: upper.charCodeAt(0),
    }
  }

  await cdp.send('Input.dispatchKeyEvent', {
    type: def.text ? 'keyDown' : 'rawKeyDown',
    modifiers,
    key: def.key,
    code: def.code,
    text: def.text,
    unmodifiedText: def.text,
    windowsVirtualKeyCode: def.windowsVirtualKeyCode,
  })
  await cdp.send('Input.dispatchKeyEvent', {
    type: 'keyUp',
    modifiers,
    key: def.key,
    code: def.code,
    windowsVirtualKeyCode: def.windowsVirtualKeyCode,
  })
}

async function cmdBrowser(subcommand, flags) {
  const state = loadState(flags.run)
  const timeoutMs = Number(flags.timeout || 10000)
  const cdp = await CdpClient.connect(state.cdpPort)

  try {
    switch (subcommand) {
      case 'goto': {
        const targetUrl =
          flags.url ||
          `${state.uiUrl}${(flags.path || '/').startsWith('/') ? flags.path || '/' : `/${flags.path}`}`
        await cdp.send('Page.navigate', { url: targetUrl })
        await waitFor(`page ready at ${targetUrl}`, timeoutMs, async () => {
          const ready = await cdp.evalJson('document.readyState === "complete"')
          return Boolean(ready)
        })
        await sleep(300)
        const currentUrl = await cdp.evalJson('window.location.href')
        console.log(JSON.stringify({ ok: true, url: currentUrl }, null, 2))
        break
      }

      case 'wait': {
        if (!flags.text) fail('Missing --text <substring> for browser wait.')
        await waitFor(`text "${flags.text}"`, timeoutMs, async () => {
          return await cdp.evalJson(`
            (() => {
              const text = (document.body?.innerText || '').toLowerCase();
              return text.includes(${JSON.stringify(String(flags.text).toLowerCase())});
            })()
          `)
        })
        console.log(JSON.stringify({ ok: true, matchedText: flags.text }, null, 2))
        break
      }

      case 'click': {
        const role = flags.role || ''
        const name = flags.name || ''
        const exact = Boolean(flags.exact)
        const target = await waitFor(
          `clickable element role="${role}" name="${name}"`,
          timeoutMs,
          async () => {
            return await cdp.evalJson(`
              (() => {
                ${FINDER_HELPER}
                const el = findElement(${JSON.stringify(role)}, ${JSON.stringify(name)}, ${JSON.stringify(exact)});
                if (!el) return null;
                if (el.disabled || el.getAttribute('aria-disabled') === 'true') return null;
                el.scrollIntoView({ block: 'center', inline: 'center' });
                const rect = el.getBoundingClientRect();
                return {
                  tag: el.tagName.toLowerCase(),
                  role: implicitRole(el),
                  name: accessibleName(el),
                  x: rect.left + rect.width / 2,
                  y: rect.top + rect.height / 2,
                };
              })()
            `)
          },
        )
        await cdp.send('Input.dispatchMouseEvent', {
          type: 'mouseMoved',
          x: target.x,
          y: target.y,
          button: 'none',
        })
        await cdp.send('Input.dispatchMouseEvent', {
          type: 'mousePressed',
          x: target.x,
          y: target.y,
          button: 'left',
          clickCount: 1,
        })
        await cdp.send('Input.dispatchMouseEvent', {
          type: 'mouseReleased',
          x: target.x,
          y: target.y,
          button: 'left',
          clickCount: 1,
        })
        await sleep(200)
        const clicked = { tag: target.tag, role: target.role, name: target.name }
        console.log(JSON.stringify({ ok: true, clicked }, null, 2))
        break
      }

      case 'fill': {
        const role = flags.role || 'textbox'
        const name = flags.name || ''
        const value = flags.value ?? ''
        const exact = Boolean(flags.exact)
        const filled = await waitFor(
          `fillable element role="${role}" name="${name}"`,
          timeoutMs,
          async () => {
            return await cdp.evalJson(`
              (() => {
                ${FINDER_HELPER}
                const el = findElement(${JSON.stringify(role)}, ${JSON.stringify(name)}, ${JSON.stringify(exact)});
                if (!el || el.disabled || el.readOnly) return null;
                el.scrollIntoView({ block: 'center', inline: 'center' });
                el.focus();
                const proto = el.tagName === 'TEXTAREA'
                  ? window.HTMLTextAreaElement.prototype
                  : window.HTMLInputElement.prototype;
                const setter = Object.getOwnPropertyDescriptor(proto, 'value')?.set;
                if (setter) setter.call(el, ${JSON.stringify(String(value))});
                else el.value = ${JSON.stringify(String(value))};
                el.dispatchEvent(new Event('input', { bubbles: true }));
                el.dispatchEvent(new Event('change', { bubbles: true }));
                return { tag: el.tagName.toLowerCase(), name: accessibleName(el), value: el.value };
              })()
            `)
          },
        )
        await sleep(150)
        console.log(JSON.stringify({ ok: true, filled }, null, 2))
        break
      }

      case 'press': {
        if (!flags.key) fail('Missing --key <key> for browser press.')
        await dispatchKey(cdp, String(flags.key))
        await sleep(200)
        console.log(JSON.stringify({ ok: true, pressed: flags.key }, null, 2))
        break
      }

      case 'upload': {
        if (!flags.file) fail('Missing --file <path> for browser upload.')
        const absFile = path.resolve(String(flags.file))
        if (!fs.existsSync(absFile)) fail(`Upload file not found: ${absFile}`)
        const selector = flags.selector || 'input[type="file"]'
        const { root } = await cdp.send('DOM.getDocument', { depth: -1 })
        const { nodeId } = await cdp.send('DOM.querySelector', {
          nodeId: root.nodeId,
          selector,
        })
        if (!nodeId) fail(`No file input matched selector "${selector}".`)
        await cdp.send('DOM.setFileInputFiles', { nodeId, files: [absFile] })
        await sleep(300)
        console.log(JSON.stringify({ ok: true, uploaded: absFile, selector }, null, 2))
        break
      }

      case 'snapshot': {
        const outPath = flags.out
          ? path.resolve(String(flags.out))
          : path.join(state.evidenceDir, 'snapshot.aria.txt')
        fs.mkdirSync(path.dirname(outPath), { recursive: true })
        const meta = await cdp.evalJson(
          '({ url: window.location.href, title: document.title })',
        )
        const { nodes } = await cdp.send('Accessibility.getFullAXTree')
        const tree = formatAxTree(nodes)
        const content = `URL: ${meta.url}\nTitle: ${meta.title}\n\n${tree}\n`
        fs.writeFileSync(outPath, content)
        console.log(JSON.stringify({ ok: true, url: meta.url, outPath, lines: content.split('\n').length }, null, 2))
        break
      }

      case 'screenshot': {
        const outPath = flags.out
          ? path.resolve(String(flags.out))
          : path.join(state.evidenceDir, 'screenshot.png')
        fs.mkdirSync(path.dirname(outPath), { recursive: true })
        const { data } = await cdp.send('Page.captureScreenshot', { format: 'png' })
        fs.writeFileSync(outPath, Buffer.from(data, 'base64'))
        console.log(JSON.stringify({ ok: true, outPath, bytes: fs.statSync(outPath).size }, null, 2))
        break
      }

      default:
        fail(`Unknown browser subcommand "${subcommand}". Expected goto, wait, click, fill, press, upload, snapshot, or screenshot.`)
    }
  } finally {
    cdp.close()
  }
}

async function main() {
  const [, , cmd, ...rest] = process.argv
  if (!cmd || cmd === '--help' || cmd === '-h') {
    console.log(
      [
        'Usage: control-herring <command> [options]',
        '',
        'Commands:',
        '  launch [--run <id>]                                 Start isolated Postgres 18, API, Vite client, and headless Chrome',
        '  doctor --run <id>                                   Verify container, processes, git revision, /api proxy, and CDP',
        '  browser goto --run <id> --path <path>               Navigate browser to a route on the isolated UI',
        '  browser wait --run <id> --text <text>               Wait for visible text on the current page',
        '  browser click --run <id> --role <r> --name <n>      Click an accessible element by role and name',
        '  browser fill --run <id> --role <r> --name <n> --value <v>  Fill a visible input or textarea',
        '  browser press --run <id> --key <key>                Send a real keyboard event (e.g. s, f, r, Escape, ArrowRight, Shift+H)',
        '  browser upload --run <id> --file <path>             Attach a file to an <input type="file"> via CDP',
        '  browser snapshot --run <id> --out <path>            Save ARIA accessibility tree snapshot',
        '  browser screenshot --run <id> --out <path>          Save PNG screenshot',
        '  api --run <id> [--method GET] --path </api/...>     Query the isolated API directly for read-only verification',
        '  cleanup --run <id>                                  Stop processes and container; remove runtime dir; keep evidence dir',
      ].join('\n'),
    )
    return
  }

  if (cmd === 'browser') {
    const [sub, ...subRest] = rest
    const { flags } = parseFlags(subRest)
    await cmdBrowser(sub, flags)
    return
  }

  const { flags } = parseFlags(rest)
  switch (cmd) {
    case 'launch':
      await cmdLaunch(flags)
      break
    case 'doctor':
      await cmdDoctor(flags)
      break
    case 'api':
      await cmdApi(flags)
      break
    case 'cleanup':
      cmdCleanup(flags)
      break
    default:
      fail(`Unknown command "${cmd}". Run with --help for usage.`)
  }
}

main().catch((err) => fail(err.message))
