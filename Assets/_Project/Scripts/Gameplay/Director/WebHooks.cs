#if UNITY_WEBGL && !UNITY_EDITOR
using System.Globalization;
using LevantaBoi.Core;
using LevantaBoi.Rhythm;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// So no build WebGL. (1) Passa os parametros do MasterLimiter para o limitador da pagina (o OnAudioFilterRead nao roda no
    /// WebGL). (2) A cada 0,25 s manda o estado para a pagina (window.__lb): modo, sb ouvido, sb agendado, dsp do Unity,
    /// segundo da musica que o jogo acha que soa, e o jslib junta o relogio do AudioContext e a posicao real do stem.
    /// (3) Aba escondida ou pagina sem foco abre a PAUSA (o mesmo PauseGame do Esc e do OnApplicationFocus do exe): o jslib
    /// chama OnPageBlur pelo SendMessage na hora do evento, porque com a aba escondida o Update para e a musica seguiria.
    /// (4) Com "?lbsmoke=1" na URL: piloto automatico a partir de "&amp;start=" (padrao 20), para o teste no Chrome headless.
    /// </summary>
    public sealed class WebHooks : MonoBehaviour
    {
        GameDirector d; SongConductor cond; float next; bool masterSent;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("WebHooks"); DontDestroyOnLoad(go); go.AddComponent<WebHooks>();
            WebAudioBridge.HookFocus();
            string url = Application.absoluteURL ?? "";
            if (Param(url, "lbsmoke") == "1")
            {
                double sb = 20; double.TryParse(Param(url, "start") ?? "20", NumberStyles.Float, CultureInfo.InvariantCulture, out sb);
                GameDirector.BeforeStart = g => { g.startSb = sb; g.autoPlay = true; g.startOnPress = true; };
                Debug.Log($"[LBWEB] smoke: piloto automatico a partir do sb {sb}");
            }
        }

        static string Param(string url, string key)
        {
            int q = url.IndexOf('?'); if (q < 0) return null;
            foreach (var kv in url.Substring(q + 1).Split('&', '#'))
            {
                int e = kv.IndexOf('='); string k = e < 0 ? kv : kv.Substring(0, e);
                if (k == key) return e < 0 ? "1" : System.Uri.UnescapeDataString(kv.Substring(e + 1));
            }
            return null;
        }

        /// <summary>Do jslib (visibilitychange hidden, blur, pagehide). PauseGame ja ignora titulo, resultados e pausa repetida.</summary>
        public void OnPageBlur(string why)
        {
            if (!d) d = FindFirstObjectByType<GameDirector>();
            if (!d || d.Paused) return;
            Debug.Log($"[LBWEB] pagina perdeu o foco ({why}): pausa");
            d.PauseGame();
        }

        void Update()
        {
            if (!d) { d = FindFirstObjectByType<GameDirector>(); if (!d) return; }
            if (!masterSent)
            {
                var lim = FindFirstObjectByType<MasterLimiter>();
                if (lim) WebAudioBridge.SetMaster(lim.bypass ? 0 : lim.makeupDb, lim.ceilingDb, lim.releaseMs);
                else WebAudioBridge.SetMaster(9, -1, 120);
                masterSent = true;
            }
            if (Time.realtimeSinceStartup < next || d.Ctx == null) return;
            next = Time.realtimeSinceStartup + 0.25f;
            cond = d.Ctx.cond;
            var ic = CultureInfo.InvariantCulture;
            double sbHeard = cond.Sb, sbSched = cond.Playing && cond.Timeline != null ? cond.Timeline.SbAt(cond.DspNow) : 0;
            double secHeard = cond.Tempo != null ? cond.Tempo.SongToSec(sbHeard) + cond.Song.startOffsetSec : 0;
            double secSched = cond.Tempo != null ? cond.Tempo.SongToSec(sbSched) + cond.Song.startOffsetSec : 0;
            string json = string.Format(ic,
                "{{\"mode\":\"{0}\",\"page\":\"{1}\",\"paused\":{2},\"playing\":{3},\"sb\":{4:0.0000},\"sbSched\":{5:0.0000},\"secHeard\":{6:0.00000},\"secSched\":{7:0.00000},\"dsp\":{8:0.00000},\"dspNow\":{9:0.00000},\"outLat\":{10:0.00000},\"audioOffset\":{11:0.00000},\"score\":{12},\"chain\":{13},\"fps\":{14:0.0},\"rt\":{15:0.000},\"layer\":{16}}}",
                d.Mode, d.Menu.page, d.Paused ? "true" : "false", cond.Playing ? "true" : "false", sbHeard, sbSched, secHeard, secSched,
                AudioSettings.dspTime, cond.DspNow, cond.OutputLatency, cond.Latency.audioOffset, d.Ctx.st.score, d.Ctx.st.chain,
                1f / Mathf.Max(1e-4f, Time.smoothDeltaTime), Time.realtimeSinceStartupAsDouble, cond.LayerLevel);
            WebAudioBridge.Report(json);
        }
    }
}
#endif
