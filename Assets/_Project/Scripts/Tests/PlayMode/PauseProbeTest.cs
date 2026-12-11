using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LevantaBoi.Tests
{
    /// <summary>A pausa do jogo se apoia no AudioListener.pause: o relogio dsp tem de parar junto (como o ctx.suspend do protoF).</summary>
    public class PauseProbeTest
    {
        [UnityTest, Timeout(30000)]
        public IEnumerator AudioListenerPause_ParaODsp()
        {
            var go = new GameObject("probe"); go.AddComponent<AudioListener>();
            float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < 0.5f) yield return null;
            double d0 = AudioSettings.dspTime;
            AudioListener.pause = true;
            t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < 1.0f) yield return null;
            double d1 = AudioSettings.dspTime;
            AudioListener.pause = false;
            t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < 0.5f) yield return null;
            double d2 = AudioSettings.dspTime;
            Debug.Log($"[PausaDsp] pausado andou {(d1 - d0):0.000} s em 1 s real; depois andou {(d2 - d1):0.000} s em 0,5 s");
            Object.Destroy(go);
            Assert.Less(d1 - d0, 0.2, "dsp andou durante AudioListener.pause");
        }
    }
}
