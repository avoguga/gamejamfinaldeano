using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>A pista na cena: guarda o TrackSampler e o publica como ITrack para camera e cenario.</summary>
    public sealed class TrackComponent : MonoBehaviour, ITrack
    {
        public TrackSampler Sampler { get; private set; }
        public bool Ready => Sampler != null;
        public float TbStart => Sampler?.TbStart ?? 0;
        public float TbEnd => Sampler?.TbEnd ?? 0;
        public Vector3 ArenaCenter => Sampler?.ArenaCenter ?? Vector3.zero;
        public TrackFrame Sample(float tb) => Sampler.Sample(tb);

        public void Init(TrackSampler s)
        {
            Sampler = s;
            Services.Register<ITrack>(this);
            if (s.MinRadius < 12) Debug.LogWarning($"[Track] raio minimo {s.MinRadius:0.0} u em sb {s.MinRadiusAtSb:0.0}");
        }

        void OnDestroy() => Services.Unregister<ITrack>(this);

        void OnDrawGizmosSelected()
        {
            if (Sampler == null) return;
            Gizmos.color = Color.yellow;
            for (float tb = 0; tb < Sampler.TbEnd - 1; tb += 1)
            {
                var a = Sampler.Sample(tb); var b = Sampler.Sample(tb + 1);
                Gizmos.DrawLine(a.pos, b.pos);
                Gizmos.DrawLine(a.Lateral(-TrackSampler.HW), a.Lateral(TrackSampler.HW));
            }
        }
    }
}
