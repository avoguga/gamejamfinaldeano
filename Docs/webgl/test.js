// Teste do build WebGL no Chrome headless, pela fila do chrome.lock (max 8 min).
// uso: node test.js <url> <pastaSaida> [sbFinal]
const fs = require('fs'), path = require('path'), { execSync } = require('child_process');
const { chromium } = require('C:/Users/User/AppData/Local/Temp/claude/s/499805297770/scratchpad/node_modules/playwright');
const LK = 'C:/Users/User/AppData/Local/Temp/claude/s/499805297770/scratchpad/locks', LOCK = LK + '/chrome.lock', FILA = LK + '/fila_chrome.txt', ME = 'webgl';
const url = process.argv[2], out = process.argv[3], sbEnd = +(process.argv[4] || 228);
fs.mkdirSync(out, { recursive: true });
const sleep = ms => new Promise(r => setTimeout(r, ms));
const fila = () => { try { return fs.readFileSync(FILA, 'utf8').split(/\r?\n/).filter(l => l.trim()); } catch (e) { return []; } };
const log = [], t0 = Date.now(); const L = m => { const s = `${((Date.now() - t0) / 1000).toFixed(1)}s ${m}`; console.log(s); log.push(s); };

(async () => {
  if (!fila().some(l => l.split(/\s+/)[0] === ME)) fs.appendFileSync(FILA, ME + ' ' + new Date().toISOString() + '\n');
  for (;;) {
    const f = fila();
    if (f.length && f[0].split(/\s+/)[0] === ME && !fs.existsSync(LOCK)) {
      try { fs.writeFileSync(LOCK, ME + ' ' + new Date().toISOString(), { flag: 'wx' }); break; } catch (e) { }
    }
    await sleep(4000);
  }
  fs.writeFileSync(FILA, fila().filter(l => l.split(/\s+/)[0] !== ME).map(l => l + '\n').join(''));
  L('chrome.lock pego');
  const unlock = () => { try { if (fs.readFileSync(LOCK, 'utf8').startsWith(ME)) fs.unlinkSync(LOCK); } catch (e) { } };
  const hard = setTimeout(() => { L('7,5 min: cortando'); finish(1); }, 450000);
  let browser, page, finished = false;
  const consoleMsgs = [];
  async function finish(code) {
    if (finished) return; finished = true; clearTimeout(hard);
    try {
      const lbLog = page ? await page.evaluate(() => (window.__lbLog || []).map(o => Object.assign({}, o))).catch(() => []) : [];
      fs.writeFileSync(path.join(out, 'lblog.json'), JSON.stringify(lbLog));
      analyze(lbLog);
    } catch (e) { L('analise falhou ' + e); }
    fs.writeFileSync(path.join(out, 'console.txt'), consoleMsgs.join('\n'));
    fs.writeFileSync(path.join(out, 'test.txt'), log.join('\n'));
    try { await browser.close(); } catch (e) { }
    unlock(); L('chrome.lock solto'); fs.writeFileSync(path.join(out, 'test.txt'), log.join('\n'));
    process.exit(code);
  }
  try {
    browser = await chromium.launch({
      executablePath: 'C:/Program Files/Google/Chrome/Application/chrome.exe', headless: true,
      args: ['--autoplay-policy=no-user-gesture-required', '--enable-gpu', '--use-angle=d3d11', '--ignore-gpu-blocklist', '--enable-unsafe-swiftshader'],
    });
    const ctx = await browser.newContext({ viewport: { width: 960, height: 540 } });
    page = await ctx.newPage();
    page.on('console', m => { const s = `[${m.type()}] ${m.text()}`; consoleMsgs.push(s); if (m.type() === 'error' || /LBWEB|Audio context|limitador/.test(s)) L(s.slice(0, 300)); });
    page.on('pageerror', e => { consoleMsgs.push('[pageerror] ' + e.message); L('[pageerror] ' + e.message); });
    page.on('requestfailed', r => L('[reqfail] ' + r.url()));
    const tLoad = Date.now();
    await page.goto(url);
    await page.waitForFunction(() => window.unityInstance, null, { timeout: 180000, polling: 500 });
    L(`carregou em ${((Date.now() - tLoad) / 1000).toFixed(1)}s`);
    const gl = await page.evaluate(() => { const c = document.createElement('canvas').getContext('webgl2'); if (!c) return 'sem webgl2'; const d = c.getExtension('WEBGL_debug_renderer_info'); return d ? c.getParameter(d.UNMASKED_RENDERER_WEBGL) : c.getParameter(c.RENDERER); });
    L('GPU: ' + gl);
    await page.screenshot({ path: path.join(out, '00_overlay.png') });
    await page.mouse.click(480, 270);
    await sleep(3500);
    const st = () => page.evaluate(() => window.__lb ? Object.assign({}, window.__lb) : null);
    let s = await st(); L('apos clique: ' + JSON.stringify(s));
    await page.screenshot({ path: path.join(out, '01_titulo.png') });
    await page.keyboard.press('Space');
    for (let i = 0; i < 40; i++) { await sleep(250); s = await st(); if (s && s.mode !== 'Title') break; }
    L('apos ESPACO: ' + JSON.stringify(s));
    if (!s || s.mode === 'Title') { L('ESPACO nao saiu do titulo: tentando de novo'); await page.keyboard.press('Space'); await sleep(1500); }
    const waitSb = async (sb, maxS) => { const tt = Date.now(); for (;;) { s = await st(); if (s && s.sb >= sb) return true; if (Date.now() - tt > maxS * 1000) return false; await sleep(200); } };
    const shot = async n => { await page.screenshot({ path: path.join(out, n + '.png') }); s = await st(); L(`${n}: mode=${s.mode} sb=${s.sb.toFixed(2)} score=${s.score} fps=${s.fps} ctx=${s.ctxState}`); };
    if (await waitSb(36, 40)) await shot('02_corrida');
    if (await waitSb(60, 40)) {
      await page.keyboard.press('Escape'); await sleep(2000); await shot('03_pausa');
      const a = await st(); await sleep(1500); const b = await st();
      L(`pausa: sb ${a.sb.toFixed(3)} -> ${b.sb.toFixed(3)} em 1,5 s (paused=${b.paused})`);
      await page.keyboard.press('Escape'); await sleep(2500); s = await st(); L(`apos despausar: paused=${s.paused} sb=${s.sb.toFixed(2)}`);
    }
    if (await waitSb(88, 60)) await shot('04_corrida');
    if (await waitSb(200, 120)) await shot('05_roda');
    if (await waitSb(228, 60)) await shot('06_roda');
    if (sbEnd > 300) {
      if (await waitSb(330, 80)) await shot('07_roda_c');
      if (await waitSb(400, 60)) await shot('08_levanta');
      const tt = Date.now(); for (;;) { s = await st(); if (s && s.mode === 'Results') break; if (Date.now() - tt > 60000) break; await sleep(300); }
      await sleep(2500); await shot('09_resultado');
    }
    try {
      const mem = execSync('powershell -NoProfile -Command "(Get-Process chrome | Where-Object { $_.StartTime -gt (Get-Date).AddMinutes(-8) -and $_.Path -like \'*Google*\' } | Measure-Object WorkingSet64 -Sum).Sum / 1MB"').toString().trim();
      L(`memoria (Chrome iniciado nos ultimos 8 min, inclui outros se houver): ${(+mem).toFixed(0)} MB`);
    } catch (e) { }
    await finish(0);
  } catch (e) { L('ERRO ' + (e.stack || e)); try { await page.screenshot({ path: path.join(out, 'zz_erro.png') }); } catch (x) { } await finish(1); }
})();

function analyze(lb) {
  const run = lb.filter(o => o.playing && !o.paused && o.stemSec !== undefined && o.ctxState === 'running');
  if (!run.length) { L('sync: sem amostras com stem tocando'); return; }
  const rows = run.map(o => ({ rt: o.rt, sb: o.sb, errSched: (o.stemSec - o.secSched) * 1000, errHeard: ((o.stemSec - o.lat) - (o.secHeard + o.audioOffset)) * 1000, off: (o.dsp - o.ctx) * 1000, lat: o.lat * 1000, outLat: o.outLat * 1000, fps: o.fps }));
  const st = a => { const s = a.slice().sort((x, y) => x - y); const m = a.reduce((p, c) => p + c, 0) / a.length; return `media ${m.toFixed(1)} ms, mediana ${s[s.length >> 1].toFixed(1)}, min ${s[0].toFixed(1)}, max ${s[s.length - 1].toFixed(1)}`; };
  L(`sync (${rows.length} amostras, sb ${rows[0].sb.toFixed(1)}..${rows[rows.length - 1].sb.toFixed(1)}):`);
  L('  stem real - posicao agendada do jogo: ' + st(rows.map(r => r.errSched)));
  L('  ouvido real - sb ouvido do jogo:      ' + st(rows.map(r => r.errHeard)));
  L('  dsp Unity - AudioContext.currentTime: ' + st(rows.map(r => r.off)) + ` (deriva: ${(rows[rows.length - 1].off - rows[0].off).toFixed(1)} ms em ${(rows[rows.length - 1].rt - rows[0].rt).toFixed(0)} s)`);
  L(`  latencia do contexto ${rows[0].lat.toFixed(1)} ms, OutputLatency do jogo ${rows[0].outLat.toFixed(1)} ms, fps ${st(rows.map(r => r.fps))}`);
  const n = Math.max(1, rows.length / 12 | 0);
  for (let i = 0; i < rows.length; i += n) { const r = rows[i]; L(`    sb ${r.sb.toFixed(1).padStart(6)}  errSched ${r.errSched.toFixed(1).padStart(7)}  errHeard ${r.errHeard.toFixed(1).padStart(7)}  dsp-ctx ${r.off.toFixed(1)}`); }
}
