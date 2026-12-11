using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Rendering
{
    /// <summary>
    /// VFX e "juice" no look PSX (ARTE; REV_GAMEPLAY feel, porta o fx.js do protoF): flash e fagulhas por julgamento,
    /// pop + rastro da fita coletada, confete e serpentina no LEVANTA/FESTA, poeira na pisada, estouro do foco e smear da espada.
    /// Particulas em CPU num Mesh dinamico (2 materiais: recorte e soma), atlas 64x32 gerado em codigo, cores da paleta.
    /// Liga sozinho: depois de carregar a cena, procura o ClipLookDriver e se pendura nele (usa o mesmo GameEventsSO).
    /// API publica para disparar na mao (testes, previa): Judge, Collect, Dust, FocusBurst, Smear, SetConfetti, Step, Rebuild.
    /// </summary>
    public sealed class PSXVfx : MonoBehaviour
    {
        public GameEventsSO events;
        public Shader fxShader;
        [Tooltip("Tamanho do mundo de 1 'pixel' do efeito (a 480x270 com o Tonho a ~48 px).")]
        public float px = 0.06f;
        public int maxQuads = 1200;

        // cores por papel (REV_UX c.3) e fitas (FITAS do protoF)
        static readonly Color Creme = H("#F2E2C4"), Ouro = H("#FFC233"), OuroL = H("#FFE58A"), Ciano = H("#4BF0C8"), Branco = Color.white,
            Rosa = H("#E8879C"), Cinza = H("#8A8296"), Terra = H("#B79F86"), TerraS = H("#8F7A6E");
        static readonly Color[] Fitas = { H("#C21E3A"), H("#F2B822"), H("#138A4A"), H("#2457D6"), H("#E8409A"), H("#F1E6CC"), H("#FF7A1A"), H("#6FA8FF") };

        enum Shape { Square = 0, Diamond = 1, Sparkle = 2, Ring = 3, Burst = 4, Crescent = 5, Puff = 6, Strip = 7 }

        struct P
        {
            public Vector3 pos, vel; public float life, max, size, size1, rot, rotV, grav, drag, flutter, stretch, seed;
            public Color col; public Shape shape; public bool add, stepped; public Transform home;
        }

        readonly List<P> ps = new();
        Mesh meshCut, meshAdd; Material matCut, matAdd; Texture2D atlas;
        readonly List<Vector3> v = new(); readonly List<Vector2> uv = new(); readonly List<Color> c = new(); readonly List<int> tri = new();
        bool confetti; float confettiAcc; Transform tonho; float tonhoLook;
        System.Random rnd = new(7);

        // ------------------------------------------------------------------ ciclo
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<PSXVfx>()) return;
            var look = FindFirstObjectByType<ClipLookDriver>(); if (!look) return;
            var fx = look.gameObject.AddComponent<PSXVfx>(); fx.events = look.events;
        }

        void Awake() => Ensure();
        void OnEnable()
        {
            Ensure();
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += SunCamBegin; UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += SunCamEnd;
            if (!events) return;
            events.FocusJudge += OnJudge; events.FightJudge += OnJudge; events.RunCollect += OnCollect; events.RunJump += OnJump;
            events.RunGolpe += OnGolpe; events.FocusExit += OnFocusExit; events.CutFlash += OnCutFlash; events.ClipEnter += OnClip; events.RunHit += OnHit;
        }
        void OnDisable()
        {
            PSXFeature.Sun.w = 0; PSXFeature.Flash.w = 0;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= SunCamBegin; UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= SunCamEnd;
            if (!events) return;
            events.FocusJudge -= OnJudge; events.FightJudge -= OnJudge; events.RunCollect -= OnCollect; events.RunJump -= OnJump;
            events.RunGolpe -= OnGolpe; events.FocusExit -= OnFocusExit; events.CutFlash -= OnCutFlash; events.ClipEnter -= OnClip; events.RunHit -= OnHit;
        }
        void OnDestroy()
        {
            if (meshCut) DestroyImmediate(meshCut); if (meshAdd) DestroyImmediate(meshAdd);
            if (matCut) DestroyImmediate(matCut); if (matAdd) DestroyImmediate(matAdd); if (atlas) DestroyImmediate(atlas);
        }

        void LateUpdate()
        {
            Step(Time.deltaTime * TimeK);
            var cam = Camera.main; if (cam) MirrorSparks(cam);
            if (cam) Rebuild(cam);
            var tn = Tonho(); if (tn && !tn.GetComponent<PSXXrayTarget>()) tn.gameObject.AddComponent<PSXXrayTarget>();   // silhueta do Tonho atras do que o tapa
            if (cutFlashN > 0) { var fc = (goldFlash ? new Color(1f, 0.761f, 0.2f) : new Color(0.949f, 0.886f, 0.769f)).linear; PSXFeature.Flash = new Vector4(fc.r, fc.g, fc.b, (goldFlash ? 0.3f : 0.35f) * cutFlashN / 2f); cutFlashN--; if (cutFlashN == 0) goldFlash = false; }
            else PSXFeature.Flash.w = 0;
            if (Time.unscaledTime < sunUntil && cam)
            {
                // a camera mira o ponto de cima do Tonho so durante o render (SunCamBegin): o disco fica no centro da tela
                PSXFeature.Sun = new Vector4(0.5f, 0.5f, sunR, 1);
                PSXFeature.Sun2 = new Vector4(Mathf.Max(1, Vector3.Distance(cam.transform.position, TonhoPos() + Vector3.up * SunMidY)), 0, 0, 0);
            }
            else PSXFeature.Sun.w = 0;
        }

        public void Ensure()
        {
            if (matCut) return;
            var sh = fxShader ? fxShader : Shader.Find("LevantaBoi/PSX FX");
            if (!sh) { Debug.LogWarning("[PSXVfx] shader LevantaBoi/PSX FX nao encontrado"); enabled = false; return; }
            atlas = BuildAtlas();
            matCut = new Material(sh) { name = "PSX_FX_Recorte", renderQueue = 3000 }; matCut.SetTexture("_BaseMap", atlas);
            matCut.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One); matCut.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            matAdd = new Material(sh) { name = "PSX_FX_Soma", renderQueue = 3010 }; matAdd.SetTexture("_BaseMap", atlas);
            matAdd.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One); matAdd.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            meshCut = new Mesh { name = "PSX_FX_Recorte" }; meshCut.MarkDynamic();
            meshAdd = new Mesh { name = "PSX_FX_Soma" }; meshAdd.MarkDynamic();
            Child("FX_Recorte", meshCut, matCut); Child("FX_Soma", meshAdd, matAdd);
        }

        void Child(string n, Mesh m, Material mat)
        {
            var t = transform.Find(n); var go = t ? t.gameObject : new GameObject(n);
            go.hideFlags = HideFlags.DontSave; go.transform.SetParent(transform, false);
            go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            if (!go.TryGetComponent<MeshFilter>(out var mf)) mf = go.AddComponent<MeshFilter>(); mf.sharedMesh = m;
            if (!go.TryGetComponent<MeshRenderer>(out var mr)) mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        // ------------------------------------------------------------------ eventos do jogo
        // Posicoes (contrato): JudgeEvent.pos = ponto do impacto na altura do peito (foco: Tonho; duelo: entre Tonho e Boi);
        // ActionEvent/HitEvent/FocusEvent.pos = pe do Tonho; NoteEvent.pos = a fita. Zero = payload antigo: cai no Tonho do StageContext.
        void OnJudge(JudgeEvent e)
        {
            var at = e.pos == Vector3.zero ? TonhoPos() + Vector3.up * 1.2f : e.pos;
            Judge(e.j, at);
            string a = (e.act ?? "") + (e.id ?? "");
            if (e.j >= Judgement.Bom && (a.Contains("golpe") || a.Contains("corte") || a.Contains("espada") || a.Contains("estocada"))) Smear(at, Vector3.zero);
            if (e.j >= Judgement.Bom && e.source == "fight") Dust(TonhoPos(), 5);
        }
        void OnCollect(NoteEvent e) => Collect(e.pos == Vector3.zero ? TonhoPos() + Vector3.up * 1.2f : e.pos, e.gold, Tonho());
        void OnJump(ActionEvent e) { if (e.ok) Dust(Feet(e.pos), 6); }   // ok=false = aviso de erro do obstaculo (GAMEPLAY), sem poeira
        void OnGolpe(ActionEvent e) => Smear(Feet(e.pos) + Vector3.up * 1.1f, Vector3.zero);
        void OnHit(HitEvent e) => Judge(Judgement.Miss, Feet(e.pos) + Vector3.up);
        void OnFocusExit(FocusEvent e) { if (e.ok) { FocusBurst(Feet(e.pos) + Vector3.up * 1.4f); if (e.id == "salto") SunFrame(); } }   // salto -> onSuccess cortaSol (focus.json)
        void OnClip(ClipEvent e) { var id = (e.id ?? "") + (e.mec ?? ""); SetConfetti(id.Contains("levanta") || id.Contains("festa")); }
        // REV_UX 19: flash de corte a 35% no miolo da tela, 2 quadros (35%, 17%), nunca com REDUZIR FLASHES. A cor e o creme do HUD (#F2E2C4).
        int cutFlashN;
        void OnCutFlash(float sec) { if (!LevantaBoi.Core.GameOptions.ReduceFlash) { cutFlashN = 2; goldFlash = false; } }
        /// <summary>Rodada 5 (acerto da tensao): flash DOURADO de 2 quadros, 30%, so no miolo (mesma mascara do flash de corte). Nunca com REDUZIR FLASHES.</summary>
        public void GoldFlash() { if (!LevantaBoi.Core.GameOptions.ReduceFlash) { cutFlashN = 2; goldFlash = true; } }
        bool goldFlash;
        /// <summary>Rodada 5: relogio das particulas (camera lenta da tensao 0,4; 1 = normal).</summary>
        public static float TimeK = 1f;
        Vector3 Feet(Vector3 p) => p == Vector3.zero ? TonhoPos() : p;

        Transform Tonho()
        {
            if (tonho || Time.unscaledTime < tonhoLook) return tonho;
            tonhoLook = Time.unscaledTime + 1;
            var go = GameObject.Find("Tonho"); if (!go) foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (t.name.StartsWith("Tonho")) { go = t.gameObject; break; }
            tonho = go ? go.transform : null; return tonho;
        }
        Vector3 TonhoPos()
        {
            var st = Services.Get<StageContext>();
            if (st != null && st.mode != StageContext.Mode.Title) { var p = st.inFight ? st.tonPos : st.playerPos; if (p != Vector3.zero) return p; }
            var t = Tonho(); return t ? t.position : (Camera.main ? Camera.main.transform.position + Camera.main.transform.forward * 6 : Vector3.zero);
        }

        // ------------------------------------------------------------------ brilho de espelho (REV_ARTE #20, porta o fx.js mirrorSparks)
        // Cada espelho (submalhas com material "mirror" no Tonho, a estrela do Boi) pisca um sprite de ~5 px numa batida sim, outra nao,
        // com fase propria: 1/8 de batida estrela grande, mais 1/8 cruz pequena. Quad de 1 quadro por espelho, puxado 0,08 u para a camera.
        public bool mirrorSparkles = true;
        readonly List<(Transform t, Vector3 local)> mirrors = new(); Transform mirTonho, mirBoi; float mirLook;
        void MirrorSparks(Camera cam)
        {
            if (!mirrorSparkles) return;
            var tn = Tonho(); Transform boi = mirBoi;
            if (Time.unscaledTime > mirLook) { mirLook = Time.unscaledTime + 1; var bg = GameObject.Find("Boi"); boi = bg ? bg.transform : null; }
            if (tn != mirTonho || boi != mirBoi) { mirTonho = tn; mirBoi = boi; mirrors.Clear(); if (tn) FindMirrors(tn); if (boi) foreach (var t in boi.GetComponentsInChildren<Transform>(true)) if (t.name == "star") { mirrors.Add((t, Vector3.zero)); break; } }
            if (mirrors.Count == 0) return;
            float sb = Shader.GetGlobalFloat("_BeatPhase"); if (sb <= 0) return;
            float h = 2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / 270f;   // u de mundo por pixel do RT a 1 u de profundidade
            for (int i = 0; i < mirrors.Count && i < 6; i++)
            {
                var (t, local) = mirrors[i]; if (!t || !t.gameObject.activeInHierarchy) continue;
                float s2 = sb + i * 0.37f + 0.11f, ph = s2 - Mathf.Floor(s2); if ((((int)Mathf.Floor(s2)) + i) % 2 != 0 || ph >= 0.25f) continue;
                var wp = t.TransformPoint(local); var toCam = cam.transform.position - wp; float d = Vector3.Dot(-toCam, cam.transform.forward); if (d <= cam.nearClipPlane) continue;
                wp += toCam.normalized * 0.08f;
                float pxs = ph < 0.125f ? 5.5f : 3.5f;   // celula de 16 px do atlas: a cruz ocupa ~15 -> ~5 / ~3 px na tela
                float size = pxs * h * d / px;
                Add(new P { pos = wp, shape = Shape.Sparkle, size = size, size1 = size, max = 0.0001f, col = ph < 0.125f ? Branco : OuroL, add = false });
            }
        }
        void FindMirrors(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials; Mesh mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>() ? r.GetComponent<MeshFilter>().sharedMesh : null;
                for (int si = 0; si < mats.Length; si++)
                {
                    if (!mats[si] || !mats[si].name.ToLowerInvariant().Contains("mirror")) continue;
                    if (r is SkinnedMeshRenderer || !mesh || !mesh.isReadable || si >= mesh.subMeshCount) { mirrors.Add((r.transform, r.transform.InverseTransformPoint(r.bounds.center))); continue; }
                    // agrupa os vertices da submalha em celulas de 0,1 u (o chapeu tem 3 espelhos de folego numa malha so)
                    var vs = mesh.vertices; var cells = new Dictionary<Vector3Int, (Vector3 sum, int n)>();
                    foreach (int vi in mesh.GetTriangles(si)) { var p = vs[vi]; var k = Vector3Int.RoundToInt(r.transform.TransformVector(p) / 0.1f); cells.TryGetValue(k, out var c0); cells[k] = (c0.sum + p, c0.n + 1); }
                    var used = new List<Vector3>();
                    foreach (var c0 in cells.Values) { var ctr = c0.sum / c0.n; bool near = false; foreach (var u in used) if (r.transform.TransformVector(u - ctr).magnitude < 0.15f) { near = true; break; } if (!near) { used.Add(ctr); mirrors.Add((r.transform, ctr)); } }
                }
            }
        }

        // ------------------------------------------------------------------ efeitos (API)
        float sunUntil = -1, sunR = 0.3f;
        /// <summary>Quadro "CORTOU O SOL!" (REV_ARTE #16): tudo em silhueta #241A44, disco #FFF6DE atras do Tonho, borda de ouro no primeiro plano. Tempo real.</summary>
        public void SunFrame(float dur = 0.9f, float radius = 0.3f) { sunUntil = Time.unscaledTime + dur; sunR = radius; }

        // Enquadramento do quadro do sol (lider): a silhueta do Tonho com chapeu e espada (~SunH u) ocupa ~60% da altura do disco,
        // um pouco abaixo do centro. So a projecao do render muda (FOV e mira); o CameraRig recebe a camera de volta no fim do render.
        const float SunH = 2.5f, SunMidY = 1.15f, SunFill = 0.72f;   // 0,6 dava ~50% medido (o SunH real e menor que 2,5)
        bool sunCamSet; Quaternion sunRot; float sunFov;
        void SunCamBegin(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera c)
        {
            if (Time.unscaledTime >= sunUntil || c != Camera.main || c.orthographic || !Tonho()) return;
            var mid = TonhoPos() + Vector3.up * SunMidY; float dist = Vector3.Distance(c.transform.position, mid); if (dist < 0.5f) return;
            sunRot = c.transform.rotation; sunFov = c.fieldOfView; sunCamSet = true;
            float screenFrac = SunFill * 2f * sunR;   // altura do Tonho em fracao da altura da tela
            c.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(SunH / screenFrac * 0.5f / dist) * Mathf.Rad2Deg, 8f, 90f);
            c.transform.rotation = Quaternion.LookRotation(mid + Vector3.up * (0.12f * SunH) - c.transform.position, Vector3.up);
        }
        void SunCamEnd(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera c)
        {
            if (!sunCamSet || c != Camera.main) return;
            c.fieldOfView = sunFov; c.transform.rotation = sunRot; sunCamSet = false;
        }

        /// <summary>Flash + fagulhas por faixa de julgamento. Espelho = estrela branca/ouro grande; Bom = creme; Raspou = poucas; Miss = "tuc" cinza.</summary>
        public void Judge(Judgement j, Vector3 at)
        {
            switch (j)
            {
                case Judgement.Espelho:
                    Add(new P { pos = at, shape = Shape.Burst, size = 30, size1 = 44, max = 0.17f, col = OuroL, add = true, stepped = true, rot = R(0, 45) });
                    Add(new P { pos = at, shape = Shape.Sparkle, size = 22, size1 = 10, max = 0.25f, col = Branco, add = true, stepped = true });
                    Add(new P { pos = at, shape = Shape.Ring, size = 8, size1 = 34, max = 0.3f, col = Ciano, stepped = true });
                    Sparks(at, 14, 4.5f, 7.5f, new[] { Branco, Ouro, Ciano, OuroL }, 3, 0.55f); break;
                case Judgement.Bom:
                    Add(new P { pos = at, shape = Shape.Burst, size = 20, size1 = 28, max = 0.13f, col = Creme, add = true, stepped = true, rot = R(0, 45) });
                    Sparks(at, 8, 3.5f, 5.5f, new[] { Ouro, Creme }, 2, 0.45f); break;
                case Judgement.Raspou:
                    Sparks(at, 4, 2f, 3.5f, new[] { Rosa, Cinza }, 2, 0.35f); break;
                default:
                    for (int i = 0; i < 3; i++) Add(new P { pos = at + Rv(0.2f), vel = Rv(0.6f) + Vector3.up * 0.4f, shape = Shape.Puff, size = 6, size1 = 11, max = 0.35f, col = Cinza, drag = 3 }); break;
            }
        }

        /// <summary>Fita coletada: aro ciano que abre, losangos que estouram e um rastro de brilhos que voa ate o chapeu do Tonho.</summary>
        public void Collect(Vector3 at, bool gold, Transform to)
        {
            var col = gold ? Ouro : Ciano;
            Add(new P { pos = at, shape = Shape.Ring, size = 6, size1 = 26, max = 0.22f, col = col, stepped = true });
            for (int i = 0; i < 6; i++) { float a = i / 6f * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.8f + 0.3f, 0);
                Add(new P { pos = at, vel = Billboard(d) * 3.2f, shape = Shape.Diamond, size = 5, size1 = 2, max = 0.32f, col = i % 2 == 0 ? col : Creme, drag = 4, grav = 2 }); }
            for (int i = 0; i < 5; i++)
                Add(new P { pos = at + Rv(0.15f), vel = Vector3.up * 2 + Rv(1.2f), shape = Shape.Sparkle, size = 6, size1 = 3, max = 0.45f + i * 0.04f, col = i % 2 == 0 ? Branco : col, home = to, drag = 2, seed = i });
        }

        /// <summary>Poeira da pisada: tufos de terra baixos que abrem para os lados e encolhem (sem alfa: some encolhendo).</summary>
        public void Dust(Vector3 at, int n)
        {
            for (int i = 0; i < n; i++) { float a = R(0, Mathf.PI * 2); var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Add(new P { pos = at + d * 0.25f + Vector3.up * 0.08f, vel = d * R(1.2f, 2.2f) + Vector3.up * R(0.3f, 0.8f), shape = Shape.Puff, size = R(5, 8), size1 = 1, max = R(0.35f, 0.5f), col = i % 3 == 0 ? TerraS : Terra, drag = 4.5f, grav = -0.5f }); }
        }

        /// <summary>Estouro do foco certo: raios em leque (soma), aro duplo e chuva de fitas pequenas.</summary>
        public void FocusBurst(Vector3 at)
        {
            Add(new P { pos = at, shape = Shape.Burst, size = 40, size1 = 90, max = 0.33f, col = Ouro, add = true, stepped = true });
            Add(new P { pos = at, shape = Shape.Burst, size = 28, size1 = 64, max = 0.25f, col = Branco, add = true, stepped = true, rot = 22.5f });
            Add(new P { pos = at, shape = Shape.Ring, size = 10, size1 = 70, max = 0.42f, col = Creme, stepped = true });
            Sparks(at, 24, 4f, 8f, Fitas, 4, 0.9f, Shape.Square);
        }

        /// <summary>Smear da espada: meia-lua branca/ouro em 3 quadros (12 fps) que cresce e some; dir = zero sorteia o lado.</summary>
        public void Smear(Vector3 at, Vector3 dir)
        {
            float rot = dir == Vector3.zero ? (rnd.Next(2) == 0 ? 20 : 200) : Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            Add(new P { pos = at, shape = Shape.Crescent, size = 26, size1 = 36, max = 0.25f, col = Branco, add = true, stepped = true, rot = rot });
            Add(new P { pos = at, shape = Shape.Crescent, size = 30, size1 = 40, max = 0.17f, col = Ouro, add = false, stepped = true, rot = rot + 8 });
        }

        /// <summary>Confete e serpentina caindo em volta da camera (LEVANTA/FESTA).</summary>
        public void SetConfetti(bool on) => confetti = on;

        /// <summary>Chuva imediata de confete (previa/teste).</summary>
        public void ConfettiBurst(Vector3 center, int n, float radius)
        {
            for (int i = 0; i < n; i++) SpawnConfetti(center + new Vector3(R(-radius, radius), R(0, 3), R(-radius, radius)), true);
        }

        // ------------------------------------------------------------------ simulacao
        public void Step(float dt)
        {
            if (dt <= 0) return;
            if (confetti)
            {
                var cam = Camera.main;
                if (cam)
                {
                    confettiAcc += dt * 40;
                    while (confettiAcc >= 1) { confettiAcc -= 1; var f = cam.transform.forward; f.y = 0; f.Normalize();
                        SpawnConfetti(cam.transform.position + f * R(3, 12) + cam.transform.right * R(-7, 7) + Vector3.up * R(4, 7), false); }
                }
            }
            for (int i = ps.Count - 1; i >= 0; i--)
            {
                var p = ps[i]; p.life += dt;
                if (p.life >= p.max) { ps.RemoveAt(i); continue; }
                if (p.home)
                {
                    var tgt = p.home.position + Vector3.up * 2.1f; float k = Mathf.Clamp01(p.life / p.max);
                    p.vel = Vector3.Lerp(p.vel, (tgt - p.pos) * 6f, k * 0.5f);
                    if (rnd.NextDouble() < 0.35) Add(new P { pos = p.pos, shape = Shape.Square, size = 2, size1 = 1, max = 0.15f, col = p.col });
                }
                p.vel.y -= p.grav * dt;
                p.vel *= Mathf.Max(0, 1 - p.drag * dt);
                if (p.flutter > 0) { p.vel.x += Mathf.Sin((p.life + p.seed) * 6) * p.flutter * dt; p.vel.z += Mathf.Cos((p.life + p.seed) * 5) * p.flutter * dt; }
                p.pos += p.vel * dt; p.rot += p.rotV * dt;
                ps[i] = p;
            }
        }

        void SpawnConfetti(Vector3 at, bool burst)
        {
            bool strip = rnd.NextDouble() < 0.18;
            var col = Fitas[rnd.Next(Fitas.Length)];
            Add(new P { pos = at, vel = new Vector3(R(-0.4f, 0.4f), burst ? R(1, 4) : -R(0.6f, 1.2f), R(-0.4f, 0.4f)), shape = strip ? Shape.Strip : Shape.Square,
                size = strip ? 4 : R(2.5f, 4), size1 = strip ? 4 : 3, stretch = strip ? 5 : 1.6f, max = R(3, 5), col = col, grav = strip ? 0.6f : 1.4f, drag = 1.2f,
                rot = R(0, 360), rotV = R(-360, 360), flutter = strip ? 2.5f : 4, seed = R(0, 10) });
        }

        void Sparks(Vector3 at, int n, float s0, float s1, Color[] cols, float size, float life, Shape shape = Shape.Sparkle)
        {
            for (int i = 0; i < n; i++)
            {
                float a = (i + R(0, 0.6f)) / n * Mathf.PI * 2;
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.9f + 0.35f, 0);
                Add(new P { pos = at, vel = Billboard(d) * R(s0, s1) + Rv(0.6f), shape = i % 3 == 0 ? Shape.Square : shape, size = size + 1, size1 = 1, max = life * R(0.7f, 1.1f),
                    col = cols[i % cols.Length], grav = 9, drag = 1.5f, stretch = 1.8f, add = i % 2 == 0 });
            }
        }

        void Add(P p) { if (ps.Count < maxQuads) { if (p.max <= 0) p.max = 0.3f; ps.Add(p); } }

        // ------------------------------------------------------------------ malha (billboard na camera)
        public void Rebuild(Camera cam)
        {
            Ensure(); if (!matCut) return;
            Fill(cam, false, meshCut); Fill(cam, true, meshAdd);
        }

        void Fill(Camera cam, bool add, Mesh m)
        {
            v.Clear(); uv.Clear(); c.Clear(); tri.Clear();
            Vector3 right = cam.transform.right, up = cam.transform.up;
            foreach (var p in ps)
            {
                if (p.add != add) continue;
                float k = p.life / p.max; if (p.stepped) k = Mathf.Floor(p.life * 12f) / Mathf.Max(1, Mathf.Ceil(p.max * 12f));   // flashes e smears a 12 fps
                float s = Mathf.Lerp(p.size, p.size1, k) * px; if (s <= 0.0001f) continue;
                Vector3 ax = right, ay = up;
                if (p.stretch > 1.01f && p.vel.sqrMagnitude > 0.01f && p.shape != Shape.Strip)
                {   // fagulha esticada na direcao da velocidade (na tela)
                    var sv = Vector3.ProjectOnPlane(p.vel, cam.transform.forward).normalized; if (sv.sqrMagnitude < 0.5f) sv = up;
                    ay = sv * p.stretch; ax = Vector3.Cross(sv, cam.transform.forward).normalized;
                }
                else
                {
                    float r = p.rot * Mathf.Deg2Rad, cs = Mathf.Cos(r), sn = Mathf.Sin(r);
                    ax = right * cs + up * sn; ay = -right * sn + up * cs;
                    if (p.shape == Shape.Strip) { ay *= p.stretch; ax *= Mathf.Abs(Mathf.Sin(p.life * 7 + p.seed)) * 0.8f + 0.2f; }   // serpentina gira e afina
                    else if (p.shape == Shape.Square && p.flutter > 0) ax *= Mathf.Abs(Mathf.Cos(p.life * 9 + p.seed)) * 0.9f + 0.1f;   // confete vira de lado
                }
                ax *= s * 0.5f; ay *= s * 0.5f;
                int b = v.Count;
                v.Add(p.pos - ax - ay); v.Add(p.pos + ax - ay); v.Add(p.pos + ax + ay); v.Add(p.pos - ax + ay);
                int cell = (int)p.shape; float u0 = (cell % 4) * 0.25f, v0 = (cell / 4) * 0.5f;
                uv.Add(new Vector2(u0, v0)); uv.Add(new Vector2(u0 + 0.25f, v0)); uv.Add(new Vector2(u0 + 0.25f, v0 + 0.5f)); uv.Add(new Vector2(u0, v0 + 0.5f));
                var col = p.col.linear; if (add) col *= 1f - 0.5f * k; c.Add(col); c.Add(col); c.Add(col); c.Add(col);
                tri.Add(b); tri.Add(b + 2); tri.Add(b + 1); tri.Add(b); tri.Add(b + 3); tri.Add(b + 2);
            }
            m.Clear(); m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(tri, 0);
            m.bounds = new Bounds(cam.transform.position, Vector3.one * 2000);
        }

        // ------------------------------------------------------------------ atlas 64x32: 8 celulas de 16x16 (recorte por alfa)
        static Texture2D BuildAtlas()
        {
            var t = new Texture2D(64, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "PSX_FX_Atlas" };
            var px = new Color32[64 * 32];
            void Put(int cell, int x, int y, byte g) { int cx = (cell % 4) * 16 + x, cy = (cell / 4) * 16 + y; px[cy * 64 + cx] = new Color32(g, g, g, 255); }
            for (int cell = 0; cell < 8; cell++)
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                    {
                        float fx = x - 7.5f, fy = y - 7.5f, r = Mathf.Sqrt(fx * fx + fy * fy), a = Mathf.Atan2(fy, fx);
                        bool on = false; byte g = 255;
                        switch ((Shape)cell)
                        {
                            case Shape.Square: on = x >= 3 && x <= 12 && y >= 3 && y <= 12; break;
                            case Shape.Diamond: on = Mathf.Abs(fx) + Mathf.Abs(fy) <= 7.5f; g = (byte)(Mathf.Abs(fx) + Mathf.Abs(fy) < 4 ? 255 : 200); break;
                            case Shape.Sparkle: on = (Mathf.Abs(fx) < 1.1f && Mathf.Abs(fy) < 7.6f) || (Mathf.Abs(fy) < 1.1f && Mathf.Abs(fx) < 7.6f) || r < 2.6f; break;
                            case Shape.Ring: on = r > 5.6f && r < 7.6f; break;
                            case Shape.Burst: { float w = Mathf.Abs(Mathf.Repeat(a * 8 / (Mathf.PI * 2) + 0.5f, 1) - 0.5f); on = r < 2.5f || (r < 7.8f && w < 0.16f * (1 - r / 8f) + 0.03f); break; }
                            case Shape.Crescent: { float r2 = Mathf.Sqrt((fx + 3) * (fx + 3) + fy * fy); on = r < 7.6f && r2 > 6.2f && fx > -5; g = (byte)(r > 6 ? 200 : 255); break; }
                            case Shape.Puff: on = r < 7.2f; g = (byte)(fy < -2 && fx > -2 ? 255 : 215); break;
                            case Shape.Strip: on = Mathf.Abs(fx) < 3.5f; g = (byte)((y / 3) % 2 == 0 ? 255 : 210); break;
                        }
                        if (on) Put(cell, x, y, g);
                    }
            t.SetPixels32(px); t.Apply(false, false); return t;
        }

        // ------------------------------------------------------------------ util
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        Vector3 Rv(float s) => new(R(-s, s), R(-s, s), R(-s, s));
        static Vector3 Billboard(Vector3 d) { var cam = Camera.main; return cam ? cam.transform.right * d.x + cam.transform.up * d.y + cam.transform.forward * d.z : d; }
        static Color H(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    }
}
