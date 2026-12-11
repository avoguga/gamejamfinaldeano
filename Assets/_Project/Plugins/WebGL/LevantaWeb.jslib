// Ponte do build WebGL com a pagina (index.html do Builds/WebGL). So entra no build WebGL.
// - LB_CtxTime / LB_OutLatency: relogio e latencia de saida reais do AudioContext do Unity (WEBAudio.audioContext).
// - LB_Report: o jogo manda o estado (json) e a pagina guarda em window.__lb, com o relogio de audio e a posicao
//   real do stem (window.__lbStems, gravado pelo index.html quando um AudioBufferSourceNode longo comeca) no mesmo instante.
// - LB_SetMaster: parametros do limitador master (o MasterLimiter nao roda no WebGL: OnAudioFilterRead nao existe la).
// - LB_HookFocus: aba escondida (visibilitychange) ou janela/iframe sem foco (blur) chama WebHooks.OnPageBlur na hora,
//   antes de o navegador parar o requestAnimationFrame (com a aba escondida o Update nao roda, mas o AudioContext segue tocando).
mergeInto(LibraryManager.library, {
  LB_CtxTime: function () {
    var c = (typeof WEBAudio !== 'undefined' && WEBAudio.audioContext) ? WEBAudio.audioContext : null;
    return c ? c.currentTime : -1;
  },
  LB_OutLatency: function () {
    var c = (typeof WEBAudio !== 'undefined' && WEBAudio.audioContext) ? WEBAudio.audioContext : null;
    if (!c) return -1;
    return (c.baseLatency || 0) + (c.outputLatency || 0);
  },
  LB_Report: function (ptr) {
    try {
      var o = JSON.parse(UTF8ToString(ptr));
      var c = (typeof WEBAudio !== 'undefined' && WEBAudio.audioContext) ? WEBAudio.audioContext : null;
      if (c) {
        o.ctx = c.currentTime; o.ctxState = c.state; o.rate = c.sampleRate;
        o.lat = (c.baseLatency || 0) + (c.outputLatency || 0);
        var L = window.__lbStems || [], s = null;   // o ultimo stem longo que ja comecou (no seek o deck novo comeca no futuro)
        for (var i = L.length - 1; i >= 0; i--) if (L[i].ctx === c && L[i].when <= c.currentTime) { s = L[i]; break; }
        if (s) o.stemSec = s.offset + (c.currentTime - s.when) * (s.rate || 1);   // segundo do clipe que o no esta tocando agora
      }
      o.perf = performance.now() / 1000;
      window.__lb = o;
      if (window.__lbLog) window.__lbLog.push(o);
      if (window.onLbReport) window.onLbReport(o);
    } catch (e) { console.warn('LB_Report: ' + e); }
  },
  LB_SetMaster: function (makeupDb, ceilingDb, releaseMs) {
    window.__lbMasterParams = { makeupDb: makeupDb, ceilingDb: ceilingDb, releaseMs: releaseMs };
    if (window.lbApplyMaster) window.lbApplyMaster();
  },
  LB_HookFocus: function () {
    if (window.__lbFocusHooked) return;
    window.__lbFocusHooked = true;
    var send = function (why) {
      try {
        var f = (typeof SendMessage === 'function') ? SendMessage : (Module && Module.SendMessage);
        if (f) f('WebHooks', 'OnPageBlur', why);
      } catch (e) { console.warn('LB_HookFocus: ' + e); }
    };
    document.addEventListener('visibilitychange', function () { if (document.hidden) send('hidden'); });
    window.addEventListener('blur', function () { send('blur'); });
    window.addEventListener('pagehide', function () { send('pagehide'); });
  },
});
