using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// ANIMADOR: a mascara do mascarado voa quando o Tonho acerta (no mesmo quadro do SetMove("mascApanha")).
    /// Arco balistico curto (sobe ~1,2 m, vai ~1,5 m para "away", 1,5 volta), em passos de 12 fps como o resto do PSX,
    /// e fica deitada no chao. ResetMask devolve ao rosto (rebobinar do checkpoint).
    /// </summary>
    public sealed partial class ActorRig
    {
        MaskFlight maskFlight;

        /// <summary>Solta o no "mask" e o faz voar para longe (direcao no plano; y e ignorado). Sem "mask": nada.</summary>
        public void FlyMask(Vector3 away)
        {
            EnsureBuilt();
            var m = N("mask"); if (!m) return;
            if (!maskFlight) maskFlight = m.gameObject.AddComponent<MaskFlight>();
            maskFlight.Launch(transform, away);
        }

        /// <summary>Devolve a mascara ao rosto, na pose de repouso.</summary>
        public void ResetMask() { if (maskFlight) maskFlight.ResetToFace(); }
    }
}
