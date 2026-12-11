using UnityEngine;
namespace LevantaBoi.Feel
{
    /// <summary>Metade cedo do FeelDirector (ordem 450, antes do CameraRig): ver FeelDirector.EarlyLate.</summary>
    [DefaultExecutionOrder(450)]
    public sealed class FeelEarly : MonoBehaviour
    {
        internal FeelDirector dir;
        void LateUpdate() { if (dir && dir.isActiveAndEnabled) dir.EarlyLate(); }
    }
}
