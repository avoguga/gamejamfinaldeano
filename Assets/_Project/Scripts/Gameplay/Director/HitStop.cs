using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// V4 hitstop (porte do protoF st.frozenUntil/frozenSb): por 40-60 ms os personagens seguram a pose do quadro do
    /// impacto (o relogio da musica e o placar seguem). Golpe no mascarado 50 ms, contra no cesto 60 ms.
    /// Rodada 5 (momentos de tensao): camera lenta VISUAL ("bullet time"). Com SetSlow, o relogio visual dos atores
    /// (ActorRig, povo, particulas) anda a 'rate' do relogio da musica; a batida segue igual. EndSlow devolve o relogio
    /// real de uma vez (o "snap" de volta a velocidade cheia). Nada aqui mexe em janela, julgamento ou posicao na pista.
    /// </summary>
    public static class HitStop
    {
        static double until = double.NegativeInfinity, frozenSb;
        static bool slow; static double slowReal, slowVis; static float rate = 1; static int slowFrame = -1;
        public static bool Active => Time.realtimeSinceStartupAsDouble < until;
        public static void Freeze(double sec, double sb) { until = Time.realtimeSinceStartupAsDouble + sec; frozenSb = sb; }

        /// <summary>Camera lenta visual ligada.</summary>
        public static bool Slow => slow;
        /// <summary>Fator do relogio visual agora (0 no hitstop, rate na camera lenta, 1 normal): multiplica o dt das animacoes.</summary>
        public static float DtK => Active ? 0f : slow ? rate : 1f;

        /// <summary>Liga (ou ajusta) a camera lenta visual a partir da batida sb. rate em (0, 1].</summary>
        public static void SetSlow(float r, double sb)
        {
            r = Mathf.Clamp(r, 0.05f, 1f);
            if (!slow) { slow = true; slowReal = sb; slowVis = sb; slowFrame = Time.frameCount; }
            rate = r;
        }

        /// <summary>Desliga a camera lenta: o relogio visual volta ao real na hora.</summary>
        public static void EndSlow() { slow = false; rate = 1; }

        /// <summary>A batida que o visual dos personagens deve usar agora.</summary>
        public static double Sb(double sb)
        {
            if (Active) return frozenSb;
            if (!slow) return sb;
            int f = Time.frameCount;
            if (f != slowFrame)
            {
                slowFrame = f;
                double d = sb - slowReal;
                if (d < 0 || d > 2) slowVis = sb;   // o relogio pulou (rebobinar, seek): sem arrastar o atraso
                else slowVis += d * rate;
                slowReal = sb;
            }
            return slowVis;
        }

        /// <summary>Pura (teste): o relogio visual depois de andar 'real' batidas a 'r'.</summary>
        public static double SlowAfter(double sb0, double real, float r) => sb0 + real * Mathf.Clamp(r, 0.05f, 1f);

        public static void Clear() { until = double.NegativeInfinity; slow = false; rate = 1; }
    }
}
