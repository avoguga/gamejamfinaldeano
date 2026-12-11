// Limitador master do LEVANTA, BOI! no navegador: porte do MasterLimiter.cs (que nao roda no WebGL).
// Makeup + lookahead curto (min-filter do ganho pedido na janela), ataque dentro do lookahead, soltura exponencial, teto.
class LbLimiter extends AudioWorkletProcessor {
  constructor() {
    super();
    this.mk = Math.pow(10, 9 / 20); this.cl = Math.pow(10, -1 / 20); this.relMs = 120; this.laMs = 2.5;
    this.setup(sampleRate, 2);
    this.worst = 1;
    this.port.onmessage = (e) => {
      const p = e.data || {};
      if (p.makeupDb !== undefined) this.mk = Math.pow(10, p.makeupDb / 20);
      if (p.ceilingDb !== undefined) this.cl = Math.pow(10, p.ceilingDb / 20);
      if (p.releaseMs !== undefined) { this.relMs = p.releaseMs; this.relCoef = Math.exp(-1 / (this.relMs * 0.001 * sampleRate)); }
      if (p.ask) { this.port.postMessage({ redDb: -20 * Math.log10(Math.max(this.worst, 1e-5)) }); this.worst = 1; }
    };
  }
  setup(rate, ch) {
    this.ch = ch; this.len = Math.max(1, Math.round(this.laMs * 0.001 * rate));
    this.delay = new Float32Array(this.len * ch); this.ring = this.len + 1; this.gReq = new Float32Array(this.ring);
    this.cap = this.len + 2; this.dq = new Float64Array(this.cap); this.dqHead = 0; this.dqTail = 0;
    this.pos = 0; this.frame = 0; this.env = 1; this.relCoef = Math.exp(-1 / (this.relMs * 0.001 * rate));
  }
  process(inputs, outputs) {
    const inp = inputs[0], out = outputs[0];
    const n = out[0].length, ch = out.length;
    if (ch !== this.ch) this.setup(sampleRate, ch);
    const mk = this.mk, cl = this.cl, ring = this.ring, cap = this.cap, len = this.len, d = this.delay, gq = this.gReq, dq = this.dq;
    for (let f = 0; f < n; f++) {
      let peak = 0;
      for (let c = 0; c < ch; c++) {
        const src = inp && inp[c] ? inp[c] : (inp && inp[0] ? inp[0] : null);
        const x = (src ? src[f] : 0) * mk; out[c][f] = x; const a = x < 0 ? -x : x; if (a > peak) peak = a;
      }
      const g = peak > cl ? cl / peak : 1;
      gq[this.frame % ring] = g;
      while (this.dqTail !== this.dqHead) { const b = (this.dqTail - 1 + cap) % cap; if (gq[dq[b] % ring] >= g) this.dqTail = b; else break; }
      dq[this.dqTail] = this.frame; this.dqTail = (this.dqTail + 1) % cap;
      while (this.frame - dq[this.dqHead] > len) this.dqHead = (this.dqHead + 1) % cap;
      const gMin = gq[dq[this.dqHead] % ring];
      this.env = gMin < this.env ? gMin : gMin + (this.env - gMin) * this.relCoef;
      if (this.env < this.worst) this.worst = this.env;
      for (let c = 0; c < ch; c++) {
        const di = this.pos * ch + c;
        let y = d[di] * this.env; d[di] = out[c][f];
        if (y > cl) y = cl; else if (y < -cl) y = -cl;
        out[c][f] = y;
      }
      this.pos = (this.pos + 1) % len; this.frame++;
    }
    return true;
  }
}
registerProcessor('lb-limiter', LbLimiter);
