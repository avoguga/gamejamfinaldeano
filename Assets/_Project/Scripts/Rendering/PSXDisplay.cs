using UnityEngine;
using UnityEngine.UI;

namespace LevantaBoi.Rendering
{
    /// <summary>
    /// Resolucao interna do PSX (REV_ARTE §b1): a camera de jogo desenha num RT de exatamente 480x270 (ou 384x216) e um
    /// RawImage em tela cheia faz o upscale sharp-bilinear com a suavizacao de composto (PSX_Upscale). O HUD fica num
    /// Canvas proprio por cima, em resolucao cheia, fora do filtro.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class PSXDisplay : MonoBehaviour
    {
        public Camera gameCamera;
        public Vector2Int resolution = new(480, 270);
        public Shader upscaleShader;
        [Range(0, 1)] public float composite = 1f;
        public bool psx = true;

        RenderTexture rt;
        RawImage img;
        Material mat;
        Camera blank;

        void OnEnable() => Apply();
        void OnDisable() { if (gameCamera) gameCamera.targetTexture = null; if (img) img.enabled = false; }
        void OnDestroy() { if (rt) { rt.Release(); Destroy(rt); } if (mat) Destroy(mat); }

        public void Toggle() { psx = !psx; Apply(); }

        void Apply()
        {
            if (!gameCamera) gameCamera = Camera.main;
            if (!gameCamera) return;
            if (!psx) { gameCamera.targetTexture = null; if (img) img.enabled = false; if (blank) blank.enabled = false; return; }
            if (!rt || rt.width != resolution.x || rt.height != resolution.y)
            {
                if (rt) { rt.Release(); Destroy(rt); }
                rt = new RenderTexture(resolution.x, resolution.y, 24, RenderTextureFormat.ARGB32) { name = "RT_PSX", filterMode = FilterMode.Bilinear, antiAliasing = 1, useMipMap = false };
                rt.Create();
            }
            gameCamera.targetTexture = rt;
            gameCamera.allowHDR = false;   // alvo RGBA8: o alfa leva a mascara de cor exata do cenario ate o PSX Post (HDR R11G11B10 nao tem alfa)
            if (!img)
            {
                var go = new GameObject("PSX_Tela", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                go.transform.SetParent(transform, false);
                var cv = go.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = -100;
                var ig = new GameObject("Imagem", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
                ig.transform.SetParent(go.transform, false);
                img = ig.GetComponent<RawImage>(); img.raycastTarget = false;
                var fit = ig.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = resolution.x / (float)resolution.y;
                if (!upscaleShader) upscaleShader = Shader.Find("LevantaBoi/PSX Upscale");
                if (upscaleShader) { mat = new Material(upscaleShader); img.material = mat; }
                // camera vazia para a tela (sem ela o Game view avisa "no cameras rendering"); limpa de preto as barras
                var bc = new GameObject("PSX_CameraTela", typeof(Camera));
                bc.transform.SetParent(transform, false);
                blank = bc.GetComponent<Camera>(); blank.cullingMask = 0; blank.clearFlags = CameraClearFlags.SolidColor; blank.backgroundColor = Color.black; blank.depth = -100;
            }
            img.enabled = true; img.texture = rt; if (blank) blank.enabled = true;
            if (mat) mat.SetFloat("_Composite", composite);
        }
    }
}
