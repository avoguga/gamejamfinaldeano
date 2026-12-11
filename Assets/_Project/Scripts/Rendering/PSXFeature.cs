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
        [Header("Silhueta do Tonho (atras do Boi/cenario)")]
        public bool xray = true;
        public Color xrayColor = new(1f, 0.898f, 0.541f);   // #FFE58A ouro-luz (protoF R.xray)
        [Range(0, 1)] public float xrayOpacity = 0.55f;
        Material mat;
        PSXPass pass;
        XrayPass xpass;
        SunPass spass;
        /// <summary>Quadro "CORTOU O SOL!" (REV_ARTE #16): x,y centro do disco (uv), z raio (fracao da altura), w liga. Quem dispara: PSXVfx.SunFrame.</summary>
        public static Vector4 Sun;
        /// <summary>Flash de corte (REV_UX 19): rgb linear, a opacidade. Quem escreve: PSXVfx (CutFlash).</summary>
        public static Vector4 Flash;
        static readonly int FlashId = Shader.PropertyToID("_PSX_Flash");
        /// <summary>x = profundidade do alvo (Tonho) em u; o fundo 4 u atras dele entra no disco.</summary>
        public static Vector4 Sun2 = new(1e5f, 0, 0, 0);
        public static Color SunSil = new(0.141f, 0.102f, 0.267f), SunDisc = new(1f, 0.965f, 0.871f), SunRim = new(1f, 0.76f, 0.2f);   // #241A44, #FFF6DE, #FFC233
        static readonly int SunId = Shader.PropertyToID("_PSX_Sun"), Sun2Id = Shader.PropertyToID("_PSX_Sun2"), SunSilId = Shader.PropertyToID("_PSX_SunSil"), SunDiscId = Shader.PropertyToID("_PSX_SunDisc"), SunRimId = Shader.PropertyToID("_PSX_SunRim");
        static readonly int XrayId = Shader.PropertyToID("_PSX_XrayColor");
        public static bool DebugLog;

        static readonly int SnapId = Shader.PropertyToID("_PSX_SnapGrid");
        static readonly int PostId = Shader.PropertyToID("_PSX_PostParams"), Post2Id = Shader.PropertyToID("_PSX_PostParams2");

        public override void Create()
        {
            if (postShader == null) postShader = Shader.Find("Hidden/LevantaBoi/PSX Post");
            if (postShader != null && mat == null) mat = CoreUtils.CreateEngineMaterial(postShader);
            pass = new PSXPass { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing };
            xpass = new XrayPass { renderPassEvent = RenderPassEvent.AfterRenderingTransparents };
            spass = new SunPass { renderPassEvent = RenderPassEvent.AfterRenderingTransparents + 1 };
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
            if (xray)
            {
                var xc = xrayColor.linear; Shader.SetGlobalVector(XrayId, new Vector4(xc.r, xc.g, xc.b, xrayOpacity));
                renderer.EnqueuePass(xpass);
            }
            var prm = Shader.GetGlobalVector(PostId);
            mat.SetVector(PostId, new Vector4(st != null ? st.gradeK.value : 0.7f, st != null ? st.ditherK.value : 1f, prm.z, st == null || st.dither.value ? 1 : 0));
            bool sun = Sun.w > 0.5f;
            mat.SetVector(FlashId, Flash);
            mat.SetVector(Post2Id, new Vector4(st != null ? st.envSat.value : 0.72f, sun ? 1 : 0, 0, 0));
            if (sun)
            {
                mat.SetVector(SunId, Sun); mat.SetVector(Sun2Id, Sun2); mat.SetColor(SunSilId, SunSil.linear); mat.SetColor(SunDiscId, SunDisc.linear); mat.SetColor(SunRimId, SunRim.linear);
                spass.Setup(mat); spass.ConfigureInput(ScriptableRenderPassInput.Depth);
                renderer.EnqueuePass(spass);
            }
            pass.Setup(mat);
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(mat);

        /// <summary>Desenha o passe PSXXray (PSX_Char) dos renderers com PSXXrayTarget.Mask no renderingLayerMask.</summary>
        sealed class XrayPass : ScriptableRenderPass
        {
            static readonly ShaderTagId Tag = new("PSXXray");
            sealed class Data { public RendererListHandle list; }
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var res = frameData.Get<UniversalResourceData>();
                if (res.isActiveTargetBackBuffer) return;
                var rd = frameData.Get<UniversalRenderingData>(); var cd = frameData.Get<UniversalCameraData>(); var ld = frameData.Get<UniversalLightData>();
                var draw = RenderingUtils.CreateDrawingSettings(Tag, rd, cd, ld, SortingCriteria.CommonOpaque);
                var filt = new FilteringSettings(RenderQueueRange.all, -1, PSXXrayTarget.Mask);
                using var b = renderGraph.AddRasterRenderPass<Data>("PSX Silhueta do Tonho", out var d);
                d.list = renderGraph.CreateRendererList(new RendererListParams(rd.cullResults, draw, filt));
                b.UseRendererList(d.list);
                b.SetRenderAttachment(res.activeColorTexture, 0);
                b.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.Read);
                b.SetRenderFunc((Data dd, RasterGraphContext ctx) => ctx.cmd.DrawRendererList(dd.list));
            }
        }

        /// <summary>Tela cheia antes do pos: le a profundidade da camera e pinta o quadro do sol (PSX_Post, passe 1).</summary>
        sealed class SunPass : ScriptableRenderPass
        {
            static readonly int DepthId = Shader.PropertyToID("_PSX_SunDepth"), TexelId = Shader.PropertyToID("_PSX_SunDepthTexel"), ScaleBiasId = Shader.PropertyToID("_BlitScaleBias");
            Material material; readonly MaterialPropertyBlock mpb = new();
            sealed class Data { public TextureHandle depth; public Material mat; public MaterialPropertyBlock mpb; public Vector4 texel; }
            public void Setup(Material m) => material = m;
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var res = frameData.Get<UniversalResourceData>();
                if (res.isActiveTargetBackBuffer || !res.cameraDepthTexture.IsValid()) return;
                var td = frameData.Get<UniversalCameraData>().cameraTargetDescriptor;
                using var b = renderGraph.AddRasterRenderPass<Data>("PSX Quadro do Sol", out var d);
                d.depth = res.cameraDepthTexture; d.mat = material; d.mpb = mpb; d.texel = new Vector4(1f / td.width, 1f / td.height, td.width, td.height);
                b.UseTexture(d.depth);
                b.SetRenderAttachment(res.activeColorTexture, 0);
                b.SetRenderFunc((Data x, RasterGraphContext ctx) =>
                {
                    x.mpb.Clear(); x.mpb.SetTexture(DepthId, x.depth); x.mpb.SetVector(TexelId, x.texel); x.mpb.SetVector(ScaleBiasId, new Vector4(1, 1, 0, 0));
                    ctx.cmd.DrawProcedural(Matrix4x4.identity, x.mat, 1, MeshTopology.Triangles, 3, 1, x.mpb);
                });
            }
        }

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
