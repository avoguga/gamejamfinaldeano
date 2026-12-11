using UnityEngine;

namespace LevantaBoi.Rendering
{
    /// <summary>Esfera do ceu presa a camera (sem rotacao). O degrade vem dos globais _PSX_Sky0..2.</summary>
    [ExecuteAlways]
    public sealed class SkyFollow : MonoBehaviour
    {
        public Camera target;
        void LateUpdate()
        {
            if (!target) target = Camera.main;
            if (target) transform.position = target.transform.position;
        }
    }
}
