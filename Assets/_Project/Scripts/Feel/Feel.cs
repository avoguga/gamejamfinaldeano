using System;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Feel
{
    /// <summary>
    /// JUICE (game feel): API estatica para outros modulos pedirem "corpo" sem conhecer o FeelDirector.
    /// Regras: nada aqui mexe em janela, julgamento ou relogio; REDUZIR TREMIDA zera tremida/zoom/squash (MotionK),
    /// REDUZIR FLASHES zera flash (FlashK). Hype 0..1 sai no global de shader "_PSX_Hype" (povo, postes, bandeirinhas).
    /// </summary>
    public static class Feel
    {
        public static readonly int HypeId = Shader.PropertyToID("_PSX_Hype");
        /// <summary>1 = efeitos de movimento (empurrao de camera, zoom, squash); 0 com REDUZIR TREMIDA.</summary>
        public static float MotionK => GameOptions.ReduceShake ? 0f : 1f;
        /// <summary>1 = flashes (brilho do Boi, flash de corte do juice); 0 com REDUZIR FLASHES.</summary>
        public static float FlashK => GameOptions.ReduceFlash ? 0f : 1f;

        /// <summary>Hype atual 0..1 (corrente + FEVER + picos).</summary>
        public static float Hype { get; internal set; }

        internal static FeelDirector Dir;

        /// <summary>Empurrao de camera em direcao de mundo (u). Ex.: UI no carimbo do resultado.</summary>
        public static void Nudge(Vector3 worldDir, float amount) { if (Dir) Dir.cam.Impulse(worldDir, amount); }
        /// <summary>Empurrao em direcao de tela (x direita, y cima), em pixels do RT 480x270.</summary>
        public static void NudgeScreen(Vector2 dir, float px) { if (Dir) Dir.cam.ImpulseScreen(dir, px); }
        /// <summary>Zoom de punho: FOV -deg, segura hold s e solta em release s.</summary>
        public static void Punch(float deg, float hold, float release) { if (Dir) Dir.cam.Punch(deg, hold, release); }
        /// <summary>Pico de hype (decai em ~1 batida).</summary>
        public static void HypeSpike(float amount) { if (Dir) Dir.Spike(amount); }

        /// <summary>Disparado a cada marco de juice (para audio/UI que quiserem acompanhar): tamanho 1 pequeno, 2 medio, 3 grande.</summary>
        public static event Action<int> Milestone;
        internal static void RaiseMilestone(int size) => Milestone?.Invoke(size);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Milestone = null; Dir = null; Hype = 0; }
    }

    /// <summary>Mola amortecida escalar (impulso na velocidade). f em Hz, z = razao de amortecimento (&lt;1 quica).</summary>
    public struct Spring
    {
        public float x, v;
        public void Step(float dt, float f, float z)
        {
            if (dt <= 0) return;
            float w = 2 * Mathf.PI * f;
            // semi-implicito em sub-passos (estavel ate dt 0,05 com f 12)
            int n = Mathf.CeilToInt(dt / 0.008f); float h = dt / n;
            for (int i = 0; i < n; i++) { v += (-w * w * x - 2 * z * w * v) * h; x += v * h; }
            if (Mathf.Abs(x) < 1e-4f && Mathf.Abs(v) < 1e-3f) { x = 0; v = 0; }
        }
        /// <summary>Impulso que leva o pico a ~amp (mola com z ~0,4-0,6).</summary>
        public void Kick(float amp, float f) => v += amp * 2 * Mathf.PI * f;
    }

    /// <summary>Mola vetorial (empurrao de camera, recuo).</summary>
    public struct Spring3
    {
        public Vector3 x, v;
        public void Step(float dt, float f, float z)
        {
            if (dt <= 0) return;
            float w = 2 * Mathf.PI * f;
            int n = Mathf.CeilToInt(dt / 0.008f); float h = dt / n;
            for (int i = 0; i < n; i++) { v += (-w * w * x - 2 * z * w * v) * h; x += v * h; }
            if (x.sqrMagnitude < 1e-8f && v.sqrMagnitude < 1e-6f) { x = Vector3.zero; v = Vector3.zero; }
        }
        public void Kick(Vector3 amp, float f) => v += amp * (2 * Mathf.PI * f);
    }
}
