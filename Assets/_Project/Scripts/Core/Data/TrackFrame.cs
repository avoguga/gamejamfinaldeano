using UnityEngine;

namespace LevantaBoi.Core
{
    /// <summary>Amostra da pista numa batida de pista (tb): posicao da espinha, tangente, lado (direita), inclinacao.</summary>
    public struct TrackFrame
    {
        public Vector3 pos, tangent, side;
        public float bank, curvature;
        public Vector3 Lateral(float x) => pos + side * x;
    }

    /// <summary>A pista, vista por quem nao e do Gameplay (Camera, cenario). Implementada pelo TrackSampler.</summary>
    public interface ITrack
    {
        bool Ready { get; }
        float TbStart { get; }
        float TbEnd { get; }
        TrackFrame Sample(float tb);
        Vector3 ArenaCenter { get; }
    }
}
