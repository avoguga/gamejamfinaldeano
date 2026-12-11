using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// V4 hitstop (porte do protoF st.frozenUntil/frozenSb): por 40-60 ms os personagens seguram a pose do quadro do
    /// impacto (o relogio da musica e o placar seguem). Golpe no mascarado 50 ms, contra no cesto 60 ms.
    /// </summary>
    public static class HitStop
    {
        static double until = double.NegativeInfinity, frozenSb;
        public static bool Active => Time.realtimeSinceStartupAsDouble < until;
        public static void Freeze(double sec, double sb) { until = Time.realtimeSinceStartupAsDouble + sec; frozenSb = sb; }
        /// <summary>A batida que o visual dos personagens deve usar agora.</summary>
        public static double Sb(double sb) => Active ? frozenSb : sb;
        public static void Clear() => until = double.NegativeInfinity;
    }
}
