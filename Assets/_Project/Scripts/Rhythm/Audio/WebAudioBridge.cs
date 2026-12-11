using System.Runtime.InteropServices;

namespace LevantaBoi.Rhythm
{
    /// <summary>
    /// Ponte com o Web Audio no build WebGL (Plugins/WebGL/LevantaWeb.jslib). Fora do WebGL (Editor, Windows) nao faz nada:
    /// Available = false e as leituras devolvem -1.
    /// </summary>
    public static class WebAudioBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern double LB_CtxTime();
        [DllImport("__Internal")] static extern double LB_OutLatency();
        [DllImport("__Internal")] static extern void LB_Report(string json);
        [DllImport("__Internal")] static extern void LB_SetMaster(float makeupDb, float ceilingDb, float releaseMs);
        [DllImport("__Internal")] static extern void LB_HookFocus();
        public const bool Available = true;
        /// <summary>AudioContext.currentTime (s) ou -1.</summary>
        public static double CtxTime() => LB_CtxTime();
        /// <summary>baseLatency + outputLatency do AudioContext (s) ou -1.</summary>
        public static double OutputLatency() => LB_OutLatency();
        public static void Report(string json) => LB_Report(json);
        public static void SetMaster(float makeupDb, float ceilingDb, float releaseMs) => LB_SetMaster(makeupDb, ceilingDb, releaseMs);
        /// <summary>Liga aba escondida / blur da pagina a WebHooks.OnPageBlur (chamado sincrono pelo SendMessage).</summary>
        public static void HookFocus() => LB_HookFocus();
#else
        public const bool Available = false;
        public static double CtxTime() => -1;
        public static double OutputLatency() => -1;
        public static void Report(string json) { }
        public static void SetMaster(float makeupDb, float ceilingDb, float releaseMs) { }
        public static void HookFocus() { }
#endif
    }
}
