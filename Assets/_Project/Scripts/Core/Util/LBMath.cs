using UnityEngine;

namespace LevantaBoi.Core
{
    /// <summary>Funcoes de interpolacao e molas usadas em todo o jogo (portadas do GM do protoF).</summary>
    public static class LBMath
    {
        public static double Clamp(double v, double a, double b) => v < a ? a : v > b ? b : v;
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static double Lerp(double a, double b, double k) => a + (b - a) * k;
        public static float Lerp(float a, float b, float k) => a + (b - a) * k;
        public static double Smooth(double k) { k = Clamp(k, 0, 1); return k * k * (3 - 2 * k); }
        public static float Smooth(float k) { k = Clamp(k, 0f, 1f); return k * k * (3 - 2 * k); }
        public static double Smoother(double k) { k = Clamp(k, 0, 1); return k * k * k * (k * (k * 6 - 15) + 10); }
        public static float Smoother(float k) { k = Clamp(k, 0f, 1f); return k * k * k * (k * (k * 6 - 15) + 10); }

        /// <summary>Amortecimento exponencial por meia-vida (hl em segundos).</summary>
        public static float Damp(float current, float target, float halfLife, float dt)
            => target + (current - target) * Mathf.Pow(2f, -dt / Mathf.Max(1e-4f, halfLife));

        public static Vector3 Damp(Vector3 current, Vector3 target, float halfLife, float dt)
            => target + (current - target) * Mathf.Pow(2f, -dt / Mathf.Max(1e-4f, halfLife));

        /// <summary>Mola critica implicita (estavel em qualquer dt). w = frequencia angular.</summary>
        public static float Critical(ref float x, ref float v, float target, float w, float dt)
        {
            float f = 1 + 2 * dt * w, oo = w * w, hoo = dt * oo, hhoo = dt * hoo, det = 1 / (f + hhoo);
            float nx = (f * x + dt * v + hhoo * target) * det;
            v = (v + hoo * (target - x)) * det;
            x = nx;
            return x;
        }

        /// <summary>Converte "#RRGGBB" em Color (linear quando o projeto e Linear, via ColorUtility + gamma).</summary>
        public static Color Hex(string hex, float alpha = 1f)
        {
            if (string.IsNullOrEmpty(hex) || !ColorUtility.TryParseHtmlString(hex, out var c)) c = Color.magenta;
            c.a = alpha;
            return c;
        }

        public static float WrapAngle(float a)
        {
            while (a > Mathf.PI) a -= 2 * Mathf.PI;
            while (a < -Mathf.PI) a += 2 * Mathf.PI;
            return a;
        }
    }
}
