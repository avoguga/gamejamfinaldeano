using UnityEngine;

namespace LevantaBoi.Rendering
{
    /// <summary>
    /// Marca os renderers deste objeto (e filhos) para a silhueta atras do que o tapa (PSXFeature + passe PSXXray do PSX_Char).
    /// O PSXVfx poe no Tonho sozinho. Reaplica a cada 0,5 s (pecas trocadas/criadas depois, fitas).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PSXXrayTarget : MonoBehaviour
    {
        public const uint Mask = 1u << 8;
        float next;
        void OnEnable() { Apply(true); }
        void OnDisable() { Apply(false); }
        void LateUpdate() { if (Time.unscaledTime >= next) { next = Time.unscaledTime + 0.5f; Apply(true); } }
        void Apply(bool on)
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                r.renderingLayerMask = on ? r.renderingLayerMask | Mask : r.renderingLayerMask & ~Mask;
        }
    }
}
