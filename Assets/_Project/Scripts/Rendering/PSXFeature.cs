using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace LevantaBoi.Rendering
{
    /// <summary>
    /// Filtro PSX do URP (Render Graph): depois do pos do URP, um passe a 480x270 faz a gradacao pela paleta do clipe e
    /// o 15 bits com dither ordenado (PSX_Post). Tambem publica os globais do vertex snap. A resolucao 480x270 vem do
    /// PSXDisplay (a camera desenha num RT de tamanho exato, sem Render Scale).
    /// </summary>
    public sealed class PSXFeature : ScriptableRendererFeature
    {
        public Shader postShader;
        [Tooltip("So aplica em cameras com alvo de tamanho 480x270 (o RT do PSXDisplay). Desligado = toda camera de jogo.")]
        public bool onlyPsxTargets = false;
        Material mat;
        PSXPass pass;
        public static bool DebugLog;

        static readonly int SnapId = Shader.PropertyToID("_PSX_SnapGrid");
        static readonly int PostId = Shader.PropertyToID("_PSX_PostParams");

        public override void Create()
        {
            if (postShader == null) postShader = Shader.Find("Hidden/LevantaBoi/PSX Post");
            if (postShader != null && mat == null) mat = CoreUtils.CreateEngineMaterial(postShader);
            pass = new PSXPass { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var st = VolumeManager.instance.stack?.GetComponent<PSXSettings>();
            bool on = st == null || st.enabled.value;
            var grid = st != null ? st.snapGrid.value : new Vector2(240, 135);
            Shader.SetGlobalVector(SnapId, new Vector4(grid.x, grid.y, on && (st == null || st.vertexSnap.value) ? 1 : 0, 0));
            var cam = renderingData.cameraData;
            if (DebugLog) Debug.Log($"[PSXFeature] cam={cam.camera.name} type={cam.cameraType} on={on} mat={(mat != null)} stack={(st != null)}");
            if (!on || mat == null || cam.cameraType != CameraType.Game) return;
            if (onlyPsxTargets && (cam.camera.targetTexture == null || cam.camera.targetTexture.height > 400)) return;
            var prm = Shader.GetGlobalVector(PostId);
            mat.SetVector(PostId, new Vector4(st != null ? st.gradeK.value : 0.7f, st != null ? st.ditherK.value : 1f, prm.z, st == null || st.dither.value ? 1 : 0));
            pass.Setup(mat);
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(mat);

        sealed class PSXPass : ScriptableRenderPass
        {
            Material material;
            public PSXPass() { requiresIntermediateTexture = true; }
            public void Setup(Material m) => material = m;

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var res = frameData.Get<UniversalResourceData>();
                if (DebugLog) Debug.Log($"[PSXFeature] record backbuffer={res.isActiveTargetBackBuffer}");
                if (res.isActiveTargetBackBuffer) return;
                var src = res.activeColorTexture;
                var desc = renderGraph.GetTextureDesc(src);
                desc.name = "PSX_Post"; desc.clearBuffer = false; desc.depthBufferBits = 0; desc.filterMode = FilterMode.Point;
                var dst = renderGraph.CreateTexture(desc);
                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(src, dst, material, 0), "PSX Post (paleta + dither 15 bits)");
                res.cameraColor = dst;
            }
        }
    }
}
