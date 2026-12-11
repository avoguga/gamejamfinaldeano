using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LevantaBoi.Rendering
{
    /// <summary>Parametros do filtro PSX num Volume (REV_ARTE §b). O ClipLookDriver escreve nevoa/dither por clipe.</summary>
    [Serializable, VolumeComponentMenu("LevantaBoi/PSX"), SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class PSXSettings : VolumeComponent
    {
        public BoolParameter enabled = new(true);
        public BoolParameter vertexSnap = new(true);
        public Vector2Parameter snapGrid = new(new Vector2(240, 135));
        public ClampedFloatParameter gradeK = new(0.7f, 0, 1);
        public ClampedFloatParameter ditherK = new(1f, 0, 2);
        public BoolParameter dither = new(true);
    }
}
