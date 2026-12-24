// The Demo's test page in the real Safari, on a Mac, or in Firefox or Chrome: [BROWSER=firefox|chrome] node Tools/browser_tests.mjs <published wwwroot> [filter]
// Serves the page itself, cross-origin isolated, and drives the browser over WebDriver ("sudo safaridriver --enable" once; geckodriver, chromedriver). Playwright (PlaywrightTestRunner) has WebKit,
// but not Safari: files, workers and permissions differ. Every test is run, also after one has failed.
import http from 'node:http'; import fs from 'node:fs'; import path from 'node:path'; import { spawn } from 'node:child_process'
const root = path.resolve(process.argv[2]), filter = process.argv[3] ?? '', port = 8123, driverPort = 4456, sleep = s => new Promise(r => setTimeout(r, s * 1000))
const types = { '.html': 'text/html', '.js': 'text/javascript', '.mjs': 'text/javascript', '.wasm': 'application/wasm', '.json': 'application/json', '.css': 'text/css', '.svg': 'image/svg+xml', '.png': 'image/png' }
http.createServer((q, r) => {
  let file = path.join(root, decodeURIComponent(new URL(q.url, 'http://x').pathname)); if (!file.startsWith(root)) { r.writeHead(403).end(); return }
  if (!fs.existsSync(file) || fs.statSync(file).isDirectory()) { if (path.extname(file)) { r.writeHead(404).end(); return } file = path.join(root, 'index.html') }
  r.writeHead(200, { 'Content-Type': types[path.extname(file)] ?? 'application/octet-stream', 'Cross-Origin-Opener-Policy': 'same-origin', 'Cross-Origin-Embedder-Policy': 'require-corp', 'Cross-Origin-Resource-Policy': 'same-origin', 'Cache-Control': 'no-store' }).end(fs.readFileSync(file))
}).listen(port, '127.0.0.1')
const which = process.env.BROWSER ?? 'safari', at = (folder, name) => folder ? path.join(folder, name) : name
const driver = { safari: () => spawn('safaridriver', ['-p', `${driverPort}`], { stdio: 'ignore' }), firefox: () => spawn(at(process.env.GECKOWEBDRIVER, 'geckodriver'), ['--port', `${driverPort}`], { stdio: 'ignore' }), chrome: () => spawn(at(process.env.CHROMEWEBDRIVER, 'chromedriver'), [`--port=${driverPort}`], { stdio: 'ignore' }) }[which](); await sleep(2)
const call = async (method, at, body) => { const r = await fetch(`http://localhost:${driverPort}${at}`, { method, headers: { 'content-type': 'application/json' }, body: body && JSON.stringify(body) }), j = await r.json(); if (j.value?.error) throw new Error(`${j.value.error}: ${j.value.message}`); return j.value }
const count = { ok: 0, failed: 0, skipped: 0 }; let session = '', ended = false
const run = (script, ...args) => call('POST', session + '/execute/sync', { script, args })
try {
  const s = await call('POST', '/session', { capabilities: { alwaysMatch: { safari: { browserName: 'safari' }, firefox: { browserName: 'firefox', 'moz:firefoxOptions': { args: ['-headless'], prefs: { 'media.navigator.streams.fake': true, 'media.navigator.permission.disabled': true } } }, chrome: { browserName: 'chrome', 'goog:chromeOptions': { args: ['--headless=new', '--use-fake-device-for-media-stream', '--use-fake-ui-for-media-stream'] } } }[which] } }); session = `/session/${s.sessionId}`; console.log(`${which} ${s.capabilities.browserVersion} on ${s.capabilities['safari:platformVersion'] ?? s.capabilities.platformName}`)
  await call('POST', session + '/url', { url: `http://localhost:${port}/tests` })
  let rows = 0; for (let i = 0; i < 60 && !rows; i++) { await sleep(1); rows = await run(`return document.querySelector('table.unit-test-view.unit-test-ready')?.querySelectorAll('tbody tr').length ?? 0`) }
  if (!rows) throw new Error('the table of the tests did not come within 60 s')
  console.log(`cross-origin isolated: ${await run('return self.crossOriginIsolated')}, ${rows} tests`)
  for (let i = 0; i < rows; i++) {
    const row = `const row = document.querySelectorAll('table.unit-test-view tbody tr')[${i}], text = c => row.querySelector(c)?.textContent.trim() ?? '';`
    const name = await run(`${row} return text('.test-type-name') + '.' + text('.test-method-name')`)
    if (!name.toLowerCase().includes(filter.toLowerCase())) continue
    await run(`${row} [...row.querySelectorAll('button')].find(b => b.textContent.trim() === 'Run').click()`)
    const start = Date.now(); let state = null
    while (!state && Date.now() - start < 60000) { await sleep(0.05); state = await run(`${row} return row.classList.contains('test-state-done') ? [row.className, text('.test-state')] : null`) }
    const kind = !state || /\btest-error\b/.test(state[0]) ? 'failed' : /unsupported/i.test(state[0]) ? 'skipped' : 'ok'; count[kind]++
    console.log(`  ${kind.toUpperCase().padEnd(7)} ${name} (${Date.now() - start} ms)${kind === 'ok' ? '' : '\n          ' + (state?.[1] ?? 'did not end within 60 s').slice(0, 900)}`)
  }
  ended = true
} catch (e) { console.log('FAILED ' + e.message) } finally { if (session) await call('DELETE', session).catch(() => {}); driver.kill() }
console.log(`RESULTS: Failed: ${count.failed} Passed: ${count.ok} Skipped: ${count.skipped}${ended ? '' : ', did not reach the end'}`)
process.exit(ended && !count.failed && count.ok ? 0 : 1)
