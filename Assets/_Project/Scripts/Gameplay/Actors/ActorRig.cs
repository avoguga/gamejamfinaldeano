using System.Collections.Generic;
using LevantaBoi.Core;
using LevantaBoi.Rhythm;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// Personagem do jogo. Com modelo .glb (glTFast) atribuido: instancia, troca os materiais por PSX Char e anima os
    /// pivos nomeados com o DancePlayer (poses do dance.json do protoF, presas a batida, 12 fps). Sem modelo, monta o
    /// provisorio procedural (hip, chest, head, hat, armL/foreL, armR/foreR, sword, thighL/shinL, thighR/shinR;
    /// Boi: body, neck, head, tail, skirt) e anima por codigo.
    /// </summary>
    public sealed partial class ActorRig : MonoBehaviour, IActorAnimator
    {
        public enum Kind { Tonho, Boi, Mascarado, Povo }
        public Kind kind = Kind.Tonho;
        [Tooltip("Modelo .glb importado (glTFast) com os nos nomeados; vazio = provisorio procedural.")]
        public GameObject model;
        [Tooltip("Poses e passos do protoF (SO_Danca, gerado do dance.json).")]
        public DanceDataSO dance;
        [Tooltip("Passos assados no Blender (SO_Anim, gerado do anim.json); vazio = so o dance.json.")]
        public AnimClipsSO clips;
        public Color tint = Color.white;
        [Tooltip("Fitas da vida amarradas no Boi (ribbon_00..23 visiveis).")]
        public int boiRibbonsTied = 24;
        [Header("Kit para atores criados em jogo (mascarados e povo sem modelo)")]
        public GameObject kitMascarado;
        public GameObject kitPovo;

        readonly Dictionary<string, Transform> nodes = new();
        Transform visual;
        string move = "run"; double moveHit, moveStart; float moveLen = 1; int moveAlt;
        Vector3 pos, fwd = Vector3.forward; float lean, jumpY, bank;
        SongConductor cond;
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("DanceIdle")] string danceIdle = "run";     // "run" na corrida, "pisada" na roda
        public string DanceIdle { get => danceIdle; set => danceIdle = value; }
        public float Speed01 = 1;             // 0 = parado (sem passada)

        DancePlayer player;
        RibbonStrips ribbons;
        Transform sombra;
        int lastTied = -1;
        Vector3 lastPos; bool hasLastPos; float measuredSpeed;

        // kit compartilhado: o primeiro rig da cena com kit/danca abastece os criados por AddComponent em jogo
        static GameObject s_Masc, s_Povo;
        static DanceDataSO s_Dance;
        static AnimClipsSO s_Clips;
        static readonly Dictionary<(Material, float), (Material mat, bool face)> matCache = new();
        static Material ribbonMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_Masc = null; s_Povo = null; s_Dance = null; s_Clips = null; matCache.Clear(); ribbonMat = null; }

        bool built;
        void Awake()
        {
            if (dance) s_Dance = dance;
            if (clips) s_Clips = clips;
            if (kitMascarado) s_Masc = kitMascarado;
            if (kitPovo) s_Povo = kitPovo;
        }

        /// <summary>Monta o visual (no Start em jogo, depois de quem criou o rig ajustar kind/modelo; a previa do editor chama direto).</summary>
        public void EnsureBuilt()
        {
            if (built) return; built = true;
            // visual salvo na cena por uma previa antiga: descarta para nao duplicar
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i);
                if (c.name != "Visual" && c.name != "Sombra" && c.name != "Fitas") continue;
                if (Application.isPlaying) { c.gameObject.SetActive(false); Destroy(c.gameObject); } else DestroyImmediate(c.gameObject);
            }
            nodes.Clear();
            if (Application.isPlaying && !model) model = kind == Kind.Mascarado ? s_Masc : kind == Kind.Povo ? s_Povo : null;
            if (!dance) dance = s_Dance;
            if (!clips) clips = s_Clips;
            visual = new GameObject("Visual").transform; visual.SetParent(transform, false);
            if (model) BuildModel();
            else if (kind == Kind.Boi) BuildBoi(); else BuildPerson();
        }

        void Start() { cond = Services.Get<SongConductor>(); EnsureBuilt(); }

        Transform N(string n) => nodes.TryGetValue(n, out var t) ? t : null;

        // ------------------------------------------------------------ modelo .glb
        /// <summary>Escala do Boi no jogo (o .glb fica em 1,0): visual, sombra e fitas seguem. Camera/duelo/garupa leem daqui.</summary>
        public const float BoiScale = Sizes.Boi;
        /// <summary>Assento da garupa (empty "seat" no corpo do Boi), ou null se o modelo nao tiver.</summary>
        public Transform Seat => nodes.TryGetValue("seat", out var t) ? t : null;

        void BuildModel()
        {
            var front = new GameObject("Frente").transform; front.SetParent(visual, false);
            if (kind == Kind.Boi) front.localScale = Vector3.one * BoiScale;
            var m = Instantiate(model, front); m.name = "Modelo";
            m.transform.localPosition = Vector3.zero; m.transform.localRotation = Quaternion.identity;
            foreach (var t in m.GetComponentsInChildren<Transform>(true)) if (!nodes.ContainsKey(t.name)) nodes[t.name] = t;

            // o Boi do protoF olha para +X do modelo: gira para olhar para o +Z do rig
            if (kind == Kind.Boi && N("neck") && N("body"))
            {
                var d = m.transform.InverseTransformPoint(N("neck").position) - m.transform.InverseTransformPoint(N("body").position); d.y = 0;
                if (d.sqrMagnitude > 1e-4f) front.localRotation = Quaternion.Euler(0, -Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0);
            }

            // materiais: PSX Char com a textura/cor do glTF
            float outline = kind == Kind.Povo ? 0 : 0.012f;
            var faces = new List<(Renderer r, int i, Vector4 st)>();
            MaterialPropertyBlock tintBlock = null;
            // povo: ramo de meio-tom quente do PSX Char (arte); a variedade de cor vem das cores de vertice por papel
            if (kind == Kind.Povo) { tintBlock = new MaterialPropertyBlock(); tintBlock.SetFloat("_CrowdK", 1); }
            foreach (var r in m.GetComponentsInChildren<Renderer>(true))
            {
                var src = r.sharedMaterials; var dst = new Material[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    dst[i] = PsxFrom(src[i], outline, out bool face);
                    if (face && dst[i]) faces.Add((r, i, StOf(dst[i])));
                }
                r.sharedMaterials = dst;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                if (tintBlock != null) r.SetPropertyBlock(tintBlock);
            }

            // povo: 0 ou 1 chapeu (hat_*), escolhido pelo nome (estavel)
            if (kind == Kind.Povo)
            {
                var hats = new List<Transform>();
                foreach (var kv in nodes) if (kv.Key.StartsWith("hat_")) hats.Add(kv.Value);
                hats.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                int h = 0; foreach (char ch in name) h = h * 31 + ch;
                int pick = hats.Count > 0 ? (int)((uint)h % (uint)(hats.Count + 1)) - 1 : -1;
                for (int i = 0; i < hats.Count; i++) hats[i].gameObject.SetActive(i == pick);
            }

            if (kind == Kind.Povo && VaryCrowd(m) == 0)
            {
                // sem canal de papel (uv1): tinge a figura inteira pela camisa sorteada (o ramo do povo guarda ~60% da cor propria)
                tintBlock.SetColor("_BaseColor", Color.Lerp(Color.white, H(CrowdShirt[Hash(12) % CrowdShirt.Length]), 0.55f));
                foreach (var r in m.GetComponentsInChildren<Renderer>(true)) r.SetPropertyBlock(tintBlock);
            }

            // malha com pele (MODELADOR): ossos = os mesmos pivos; agachamento e o deslocamento do quadril movem vertices,
            // entao sem culling por bounds velhos. As pernas do IK de joelho saem do proprio modelo
            bool skinned = false;
            foreach (var smr in m.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { smr.updateWhenOffscreen = true; skinned = true; }
            player = new DancePlayer(dance, nodes, skinned, clips);
            player.posture = model ? model.name.ToLowerInvariant() : null;   // ANIMADOR: postura propria (Dede curvado)
            foreach (var f in faces) player.AddFace(f.r, f.i, f.st);
            if (kind == Kind.Povo) player.phase = new[] { 0f, 0f, 1f / 12, -1f / 12, 1f / 6 }[Hash(3) % 5];   // palma no tempo, com folga humana
            if (kind == Kind.Povo) player.variant = (Hash(7) % 1000) / 1000f;   // ANIMADOR: loop/amplitude do povo assado
            if (kind == Kind.Boi) player.exprBase = 0;

            BuildRibbons();

            float sr = kind == Kind.Boi ? 1.3f * BoiScale : kind == Kind.Povo ? 0.4f : 0.45f;
            var shadow = new MeshKit(); shadow.Cylinder(new Vector3(0, 0.02f, 0), 0.001f, sr, sr, kind == Kind.Boi ? 12 : 10, H("#0E0B1F"), true);
            sombra = MeshKit.Spawn("Sombra", shadow.Build("sombra"), PsxMaterials.Lit(Color.white, 1), transform).transform;
        }

        void BuildRibbons()
        {
            var anchors = new List<Transform>();
            foreach (var kv in nodes)
            {
                if (kv.Key.EndsWith("_strip")) { kv.Value.gameObject.SetActive(false); continue; }   // tira estatica do .glb: o verlet substitui
                if (kv.Key.StartsWith("ribbon_") || kv.Key.StartsWith("tailRibbon")) anchors.Add(kv.Value);
            }
            if (anchors.Count == 0) return;
            anchors.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            if (!ribbonMat)
            {
                var sh = Shader.Find("LevantaBoi/PSX Char") ?? Shader.Find("Universal Render Pipeline/Unlit");
                ribbonMat = new Material(sh) { name = "PSX_Fitas" };
                ribbonMat.SetColor("_BaseColor", Color.white);
                if (ribbonMat.HasProperty("_Outline")) ribbonMat.SetFloat("_Outline", 0);
                if (ribbonMat.HasProperty("_Cull")) ribbonMat.SetFloat("_Cull", 0);
                if (ribbonMat.HasProperty("_RimK")) ribbonMat.SetFloat("_RimK", 0.5f);
            }
            ribbons = new RibbonStrips(transform, ribbonMat);
            if (N("boi_saia") && N("boi_saia").GetComponent<MeshFilter>() is MeshFilter smf && smf.sharedMesh)
            {   // BOI-ARTE: saia em cone (topo ~0,77/0,71 da barra no boi.glb); 0,03 u de folga
                var sb = smf.sharedMesh.bounds; float x1 = sb.extents.x + 0.03f, z1 = sb.extents.z + 0.03f;
                ribbons.SetSkirt(N("boi_saia"), sb.max.y, x1 * 0.77f, z1 * 0.71f, sb.min.y, x1, z1);
            }
            string modelId = model ? model.name : "";
            int n = 0;
            foreach (var a in anchors)
            {
                int idx = -1;
                if (a.name.StartsWith("ribbon_")) int.TryParse(a.name.Substring(7).Split('_')[0], out idx);
                var spec = dance ? dance.FindRibbon(modelId, a.name) : null;
                float rs = kind == Kind.Boi ? BoiScale : 1f;   // o verlet anda em unidades de mundo: as fitas do Boi crescem junto
                if (spec != null) ribbons.Add(a, idx, spec.len * rs, spec.width * rs, spec.stiff, spec.dir, spec.colors);
                else
                {
                    var c = Festa[n % Festa.Length];
                    ribbons.Add(a, idx, kind == Kind.Boi ? 0.6f * rs : 0.5f, kind == Kind.Boi ? 0.14f * rs : 0.1f, a.name.Contains("tail") ? 0.25f : 0, Vector3.down, new[] { H(c), H(c), H(c), Color.Lerp(H(c), Color.white, 0.25f) });
                }
                n++;
            }
        }

        static readonly string[] Festa = { "#C21E3A", "#F2B822", "#138A4A", "#2457D6", "#E8409A", "#F1E6CC", "#FF7A1A", "#6FA8FF" };

        /// <summary>Material PSX Char equivalente ao do glTFast (cache por material de origem).</summary>
        static Material PsxFrom(Material src, float outline, out bool face)
        {
            face = false;
            if (!src) return PsxMaterials.Char(Color.white, outline);
            if (matCache.TryGetValue((src, outline), out var hit) && hit.mat) { face = hit.face; return hit.mat; }

            string texProp = src.HasProperty("baseColorTexture") ? "baseColorTexture" : src.HasProperty("_BaseMap") ? "_BaseMap" : src.HasProperty("_MainTex") ? "_MainTex" : null;
            Texture tex = texProp != null ? src.GetTexture(texProp) : null;
            Vector2 sc = texProp != null ? src.GetTextureScale(texProp) : Vector2.one, of = texProp != null ? src.GetTextureOffset(texProp) : Vector2.zero;
            Color col = src.HasProperty("baseColorFactor") ? src.GetColor("baseColorFactor") : src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
            string n = src.name;
            bool mask = src.IsKeywordEnabled("_ALPHATEST_ON") || (src.renderQueue >= 2450 && src.renderQueue < 3000) || n.Contains("franja") || n.Contains("hatFront");
            bool dbl = src.doubleSidedGI || (src.HasProperty("_CullMode") && src.GetFloat("_CullMode") < 0.5f) || mask || n.Contains("chita");
            bool unlit = n.Contains("_unlit") || (src.shader && src.shader.name.Contains("Unlit"));
            face = tex && n.Contains("head") && Mathf.Abs(sc.x - 0.25f) < 0.05f;

            var sh = Shader.Find("LevantaBoi/PSX Char") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(sh) { name = "PSX_" + n, enableInstancing = true };
            if (tex) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", sc); m.SetTextureOffset("_BaseMap", of); }
            m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Outline")) m.SetFloat("_Outline", mask || unlit ? 0 : outline);
            if (mask && m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0.5f);
            if (dbl && m.HasProperty("_Cull")) m.SetFloat("_Cull", 0);
            if (unlit && m.HasProperty("_Unlit")) m.SetFloat("_Unlit", 1);
            if (n.Contains("_ouro_") && m.HasProperty("_GoldFloor")) m.SetFloat("_GoldFloor", 0.5f);
            if (mask) m.renderQueue = 2450;
            matCache[(src, outline)] = (m, face);
            return m;
        }

        static Vector4 StOf(Material m)
        {
            var s = m.GetTextureScale("_BaseMap"); var o = m.GetTextureOffset("_BaseMap");
            return new Vector4(s.x, s.y, o.x, o.y);
        }

        // ------------------------------------------------------------ IActorAnimator
        public void SetMove(string m, double hitSb, float lenBeats = 1, int alt = 0)
        {
            // ANIMADOR: passo ja pre-armado (telegrafia) com o mesmo alvo: o toque so confirma, a antecipacao continua
            bool armed = m == move && alt == moveAlt && System.Math.Abs(hitSb - moveHit) < 1e-3 && cond && cond.Sb >= moveStart && cond.Sb < hitSb + 0.25;
            move = m; moveHit = hitSb; moveLen = Mathf.Max(0.25f, lenBeats); moveAlt = alt;
            if (!armed) moveStart = cond ? (HitStop.Slow ? HitStop.Sb(cond.Sb) : cond.Sb) : hitSb;   // Rodada 5: na camera lenta o passo anda no relogio visual
        }

        public void SetPose(Vector3 p, Vector3 f, float leanRad, float jy, float bk)
        {
            if (!Application.isPlaying) { transform.SetPositionAndRotation(p + Vector3.up * jy, Quaternion.LookRotation(f.sqrMagnitude > 1e-4f ? new Vector3(f.x, 0, f.z) : Vector3.forward, Vector3.up)); }
            pos = p; if (f.sqrMagnitude > 1e-4f) fwd = new Vector3(f.x, 0, f.z).normalized; lean = leanRad; jumpY = jy; bank = bk;
            if (!Application.isPlaying && player != null) player.Apply(0, 0, DanceIdle, Speed01, null, 0, 0, 1, 0);   // previa do editor: pose de repouso da danca
        }

        // ------------------------------------------------------------ animacao
        float yawJitter, baseScale = 1;
        static Camera s_Cam;

        /// <summary>
        /// Regra de perto da lente (protoF): obstaculos e figurantes encolhem ate sumir a menos de ~4.5 u da camera,
        /// para nao virar parede na cara do jogador. Tonho e Boi nunca.
        /// </summary>
        void NearLens()
        {
            if (kind == Kind.Tonho || kind == Kind.Boi || !visual) return;
            if (!s_Cam || !s_Cam.isActiveAndEnabled) s_Cam = Camera.main;
            float k = 1;
            if (s_Cam) { float d = Vector3.Distance(s_Cam.transform.position, transform.position + Vector3.up); k = Mathf.Clamp01((d - NearHide) / (NearFull - NearHide)); k = k * k * (3 - 2 * k); }
            visual.localScale = Vector3.one * (baseScale * k);
            bool on = k > 0.02f; if (visual.gameObject.activeSelf != on) visual.gameObject.SetActive(on);
        }
        public const float NearHide = 2.5f, NearFull = 4.5f;
        static bool s_WarnRead, s_WarnRole;

        int Hash(int salt)
        {
            unchecked { int h = 17 + salt * 7919; foreach (char ch in name) h = h * 31 + ch; h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return h & 0x7fffffff; }
        }

        static readonly string[] CrowdShirt = { "#C21E3A", "#F2B822", "#2457D6", "#138A4A", "#E8409A", "#FF7A1A", "#F1E6CC", "#7B2CBF", "#2E7480", "#FFE58A", "#6FA8FF" };
        static readonly string[] CrowdPants = { "#3A1E16", "#1F3B32", "#4A4778", "#8F7A6E", "#F1E6CC", "#2E2A55", "#5A3424" };
        static readonly string[] CrowdSkin = { "#7A4A30", "#B47A52", "#5C3A28", "#D09870", "#8E5A3A", "#A0684A" };
        static readonly string[] CrowdHair = { "#0E0B1F", "#3A1E16", "#1D1838", "#5A3424", "#2A1A14" };

        /// <summary>
        /// Povo variado (pedido do lead): cor de camisa/calca/pele/cabelo por instancia trocando as cores de vertice pelo
        /// papel do pano (uv1.y*255: 0 pele, 1 roupa, 2 cabelo, 3 calca, 4 detalhe), altura +-10% e giro solto.
        /// </summary>
        // o glTFast vira o V (v' = 1 - v): papel 0..4 chega como 1..0,98. Aceita os dois sentidos.
        static int Role(float y) { int r = Mathf.RoundToInt(y * 255f); return r > 127 ? 255 - r : r; }

        int VaryCrowd(GameObject m)
        {
            Color Pick(string[] set, int salt) => H(set[Hash(salt) % set.Length]).linear;
            var role = new[] { Pick(CrowdSkin, 11), Pick(CrowdShirt, 12), Pick(CrowdHair, 13), Pick(CrowdPants, 14), Pick(CrowdShirt, 15) };
            var uv = new List<Vector2>(); var cols = new List<Color>();
            int varied = 0;
            foreach (var mf in m.GetComponentsInChildren<MeshFilter>(true))
            {
                var src = mf.sharedMesh; if (!src) continue;
                if (!src.isReadable) { if (!s_WarnRead) { s_WarnRead = true; Debug.LogWarning("[Povo] malha sem Read/Write, sem variedade de cor: " + src.name); } continue; }
                src.GetUVs(1, uv); src.GetColors(cols);
                if (uv.Count != src.vertexCount) continue;
                if (cols.Count != src.vertexCount) { cols.Clear(); for (int i = 0; i < src.vertexCount; i++) cols.Add(Color.white); }
                var sum = new float[role.Length]; var cnt = new int[role.Length];
                for (int i = 0; i < cols.Count; i++) { int r = Role(uv[i].y); if (r >= 0 && r < role.Length) { sum[r] += cols[i].maxColorComponent; cnt[r]++; } }
                for (int i = 0; i < cols.Count; i++)
                {
                    int r = Role(uv[i].y);
                    if (r < 0 || r >= role.Length) continue;
                    var o = cols[i]; float mean = sum[r] / Mathf.Max(1, cnt[r]);
                    float lum = mean > 1e-4f ? Mathf.Clamp(o.maxColorComponent / mean, 0.6f, 1.3f) : 1;   // guarda o sombreado assado relativo ao pano
                    var c = role[r] * lum; c.a = o.a; cols[i] = c;
                }
                var mesh = Instantiate(src); mesh.name = src.name + "_var"; mesh.SetColors(cols);
                mf.sharedMesh = mesh; varied++;
            }
            float hgt = 0.9f + (Hash(21) % 1000) / 1000f * 0.2f;
            baseScale = hgt; visual.localScale = Vector3.one * hgt;
            yawJitter = ((Hash(22) % 1000) / 1000f - 0.5f) * 40f;
            if (varied == 0 && !s_WarnRole) { s_WarnRole = true; Debug.LogWarning("[Povo] nenhuma malha com papel (uv1) + cor de vertice; usando tinta por instancia"); }
            return varied;
        }

        void LateUpdate()
        {
            double sb = cond ? HitStop.Sb(cond.Sb) : Time.time * 1.6;   // V4: hitstop segura a pose
            transform.SetPositionAndRotation(pos + Vector3.up * jumpY, Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0, yawJitter, 0));
            if (sombra) sombra.localPosition = new Vector3(0, -jumpY, 0);   // a sombra fica no chao durante o pulo (BOI-ARTE #1; raiz so gira em y)
            NearLens();
            if (player != null) { AnimateModel(sb); return; }
            float k = (float)((sb - moveStart) / moveLen);
            bool active = move != DanceIdle && k >= 0 && k < 1;
            if (!active) move = DanceIdle;
            if (kind == Kind.Boi) AnimateBoi(sb, active ? move : DanceIdle, Mathf.Clamp01(k)); else AnimatePerson(sb, active ? move : DanceIdle, Mathf.Clamp01(k));
        }

        void AnimateModel(double sb)
        {
            float dt = Time.deltaTime * HitStop.DtK;   // hitstop 0, camera lenta da tensao 0,4
            if (!hasLastPos) { lastPos = pos; hasLastPos = true; }
            float sp = dt > 1e-5f ? Vector3.Distance(new Vector3(pos.x, 0, pos.z), new Vector3(lastPos.x, 0, lastPos.z)) / dt : 0;
            lastPos = pos; measuredSpeed = Mathf.Lerp(measuredSpeed, Mathf.Min(sp, 30), 1 - Mathf.Exp(-dt * 6));
            visual.localRotation = Quaternion.Euler(0, 0, -lean * Mathf.Rad2Deg); visual.localPosition = Vector3.zero;
            // o Boi nao recebe Speed01 do diretor: mede a propria velocidade (corre na pista, danca parado na roda)
            float sp01 = kind == Kind.Boi ? Mathf.Clamp01(measuredSpeed / 3f) : Speed01;
            bool alive = player.Apply(sb, dt, DanceIdle, sp01, move, moveStart, moveHit, moveLen, moveAlt);
            if (!alive) move = DanceIdle;
            if (ribbons != null)
            {
                if (kind == Kind.Boi && boiRibbonsTied != lastTied) { lastTied = boiRibbonsTied; ribbons.SetOnBelow(boiRibbonsTied, 24); }
                ribbons.Update(sb, dt);
            }
        }

        static Quaternion E(float x, float y, float z) => Quaternion.Euler(x, y, z);

        void AnimatePerson(double sb, string m, float k)
        {
            float ph = (float)(sb % 2.0) * Mathf.PI;          // uma passada por batida
            float s = Mathf.Sin(ph) * Speed01, bob = Mathf.Abs(Mathf.Cos(ph)) * 0.08f * Speed01;
            Transform hip = N("hip"), chest = N("chest"), head = N("head"), aL = N("armL"), aR = N("armR"), fL = N("foreL"), fR = N("foreR"), tL = N("thighL"), tR = N("thighR"), sL = N("shinL"), sR = N("shinR");
            if (!hip) return;
            visual.localRotation = E(0, 0, -lean * Mathf.Rad2Deg);
            visual.localPosition = new Vector3(0, bob, 0);
            hip.localRotation = Quaternion.identity; chest.localRotation = E(8 * Speed01, s * 8, 0); head.localRotation = E(-4, -s * 6, 0);
            tL.localRotation = E(-s * 38, 0, 0); tR.localRotation = E(s * 38, 0, 0);
            sL.localRotation = E(Mathf.Max(0, s) * 50, 0, 0); sR.localRotation = E(Mathf.Max(0, -s) * 50, 0, 0);
            aL.localRotation = E(s * 30, 0, 12); aR.localRotation = E(-s * 30 - 20, 0, -12);
            fL.localRotation = E(-30, 0, 0); fR.localRotation = E(-50, 0, 0);
            float e = Mathf.Sin(k * Mathf.PI);
            switch (m)
            {
                case "pisada":
                    {
                        float st = Mathf.Sin(ph);
                        visual.localPosition = new Vector3(st * 0.12f, Mathf.Abs(Mathf.Cos(ph)) * 0.06f, 0);
                        tL.localRotation = E(-Mathf.Max(0, st) * 40, 0, 6); tR.localRotation = E(-Mathf.Max(0, -st) * 40, 0, -6);
                        sL.localRotation = E(Mathf.Max(0, st) * 60, 0, 0); sR.localRotation = E(Mathf.Max(0, -st) * 60, 0, 0);
                        aR.localRotation = E(-60, 0, -25); fR.localRotation = E(-40, 0, 0); aL.localRotation = E(-20, 0, 40);
                        break;
                    }
                case "salto":
                    tL.localRotation = E(-70 * e, 0, 0); tR.localRotation = E(-50 * e, 0, 0); sL.localRotation = E(100 * e, 0, 0); sR.localRotation = E(90 * e, 0, 0);
                    aL.localRotation = E(-120 * e, 0, 30); aR.localRotation = E(-140 * e, 0, -30);
                    break;
                case "golpe": case "corte": case "estocada":
                    {
                        float sw = m == "estocada" ? Mathf.SmoothStep(0, 1, k * 2) : k < 0.35f ? -k / 0.35f : (k - 0.35f) / 0.65f;
                        aR.localRotation = m == "estocada" ? E(-90, 0, -10) : E(-150 + sw * 190, 0, -20 - sw * 20);
                        fR.localRotation = E(m == "estocada" ? 0 : -20, 0, 0);
                        chest.localRotation = E(10, -20 + sw * 40, 0);
                        break;
                    }
                case "giro": case "tesoura": case "estrela": case "toureio":
                    visual.localRotation = E(0, (moveAlt == 1 ? -360 : 360) * Mathf.SmoothStep(0, 1, k), 0);
                    aL.localRotation = E(-90, 0, 70); aR.localRotation = E(-90, 0, -70);
                    if (m == "tesoura") { tL.localRotation = E(-60 * e, 0, 0); tR.localRotation = E(40 * e, 0, 0); visual.localPosition += Vector3.up * e * 0.5f; }
                    break;
                case "laco": case "lacoLongo": case "cruzado": case "mesura":
                    aR.localRotation = E(-170, (float)(sb * 360 % 360), 0); aL.localRotation = E(-60, 0, 40); chest.localRotation = E(m == "mesura" ? 35 * e : 0, 0, 0);
                    break;
                case "tropeco":
                    visual.localRotation = E(-25 * e, 0, 15 * e); aL.localRotation = E(-100 * e, 0, 60); aR.localRotation = E(-100 * e, 0, -60);
                    break;
                case "sentado":
                    visual.localPosition = new Vector3(0, -0.55f * e, 0); tL.localRotation = E(-90 * e, 0, 0); tR.localRotation = E(-90 * e, 0, 0); sL.localRotation = E(90 * e, 0, 0); sR.localRotation = E(90 * e, 0, 0);
                    break;
            }
        }

        void AnimateBoi(double sb, string m, float k)
        {
            float ph = (float)(sb % 2.0) * Mathf.PI, s = Mathf.Sin(ph);
            Transform body = N("body"), head = N("head"), neck = N("neck"), tail = N("tail"), skirt = N("skirt");
            if (!body) return;
            visual.localPosition = new Vector3(0, Mathf.Abs(Mathf.Cos(ph)) * 0.12f, 0);
            visual.localRotation = E(0, s * 6, s * 4);
            neck.localRotation = E(Mathf.Cos(ph) * 6, 0, 0); head.localRotation = E(-5, s * 10, 0); tail.localRotation = E(20 + s * 25, s * 30, 0);
            skirt.localRotation = E(0, (float)(sb * 25 % 360), 0);
            float e = Mathf.Sin(k * Mathf.PI);
            switch (m)
            {
                case "chifrada": visual.localPosition += Vector3.forward * e * 1.4f; neck.localRotation = E(35 * e, (moveAlt == 1 ? -1 : 1) * 25 * e, 0); break;
                case "oferta": neck.localRotation = E(-20 * e, 0, 0); visual.localRotation = E(-8 * e, 0, 0); break;
                case "rodada": visual.localRotation = E(0, 360 * Mathf.SmoothStep(0, 1, k), 0); break;
                case "investida": visual.localPosition += Vector3.forward * e * 3f; neck.localRotation = E(30 * e, 0, 0); break;
                case "toada": neck.localRotation = E(-35 * e, 0, 0); break;
                case "tonto": visual.localRotation = E(0, Mathf.Sin(k * 20) * 20, Mathf.Sin(k * 13) * 10); break;
            }
        }

        // ------------------------------------------------------------ provisorios
        Transform Node(string name, Transform parent, Vector3 lp)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = lp; nodes[name] = t; return t;
        }

        void Part(Transform node, System.Action<MeshKit> build, Material mat = null)
        {
            var kit = new MeshKit(); build(kit);
            MeshKit.Spawn(node.name + "_Malha", kit.Build(node.name), mat ? mat : PsxMaterials.Char(Color.white, kind == Kind.Povo ? 0 : 0.012f), node);
        }

        static Color H(string hex) => LBMath.Hex(hex);

        void BuildPerson()
        {
            bool tonho = kind == Kind.Tonho, masc = kind == Kind.Mascarado;
            Color skin = H("#B47A52"), tunic = tonho ? H("#F1E6CC") : masc ? H("#2457D6") : H("#7473A0") * tint, sash = tonho ? H("#C21E3A") : H("#F2B822"),
                skirtC = tonho ? H("#C21E3A") : masc ? H("#E8409A") : H("#4A4778") * tint, pants = tonho ? H("#F1E6CC") : H("#3A1E16"), gold = H("#F2B822"), boots = H("#3A1E16");
            var hip = Node("hip", visual, new Vector3(0, 1.0f, 0));
            var chest = Node("chest", hip, new Vector3(0, 0.05f, 0));
            Part(chest, k =>
            {
                k.Box(new Vector3(0, 0.3f, 0), new Vector3(0.5f, 0.6f, 0.3f), tunic);
                k.Box(new Vector3(0, 0.08f, 0), new Vector3(0.53f, 0.12f, 0.33f), sash);
                k.Cylinder(new Vector3(0, -0.32f, 0), 0.36f, 0.48f, 0.3f, 8, skirtC, false);             // saiote
                if (tonho) { k.Box(new Vector3(0, 0.38f, 0.16f), new Vector3(0.18f, 0.18f, 0.02f), gold); k.Box(new Vector3(0, 0.38f, -0.16f), new Vector3(0.3f, 0.3f, 0.02f), H("#2457D6")); }
            });
            var head = Node("head", chest, new Vector3(0, 0.62f, 0));
            Part(head, k =>
            {
                k.Box(new Vector3(0, 0.05f, 0), new Vector3(0.12f, 0.1f, 0.12f), skin);
                k.Sphere(new Vector3(0, 0.24f, 0), 0.17f, 8, skin);
                k.Box(new Vector3(-0.06f, 0.27f, 0.155f), new Vector3(0.04f, 0.05f, 0.02f), H("#0E0B1F"));
                k.Box(new Vector3(0.06f, 0.27f, 0.155f), new Vector3(0.04f, 0.05f, 0.02f), H("#0E0B1F"));
                if (masc) { k.Box(new Vector3(0, 0.24f, 0.15f), new Vector3(0.36f, 0.4f, 0.04f), H("#FFFFFF")); k.Box(new Vector3(0, 0.3f, 0.175f), new Vector3(0.24f, 0.05f, 0.02f), H("#C21E3A")); }
            });
            var hat = Node("hat", head, new Vector3(0, 0.38f, 0));
            Part(hat, k =>
            {
                if (tonho)
                {
                    k.Cylinder(Vector3.zero, 0.04f, 0.6f, 0.6f, 10, gold);                                   // aba de 10 lados
                    k.Box(new Vector3(0, 0.44f, 0.02f), new Vector3(0.78f, 0.88f, 0.06f), gold, 1, 1);       // fachada catedral
                    k.Box(new Vector3(0, 0.98f, 0.02f), new Vector3(0.12f, 0.2f, 0.06f), gold);              // empena central
                    k.Box(new Vector3(-0.3f, 0.9f, 0.02f), new Vector3(0.1f, 0.14f, 0.06f), gold); k.Box(new Vector3(0.3f, 0.9f, 0.02f), new Vector3(0.1f, 0.14f, 0.06f), gold);
                    Color[] vit = { H("#E8409A"), H("#138A4A"), H("#2457D6"), H("#6FA8FF") };
                    for (int i = 0; i < 9; i++) k.Box(new Vector3(-0.24f + (i % 3) * 0.24f, 0.2f + (i / 3) * 0.24f, 0.06f), new Vector3(0.12f, 0.12f, 0.02f), vit[i % 4]);
                    Color[] fit = { H("#C21E3A"), H("#F2B822"), H("#2457D6"), H("#138A4A"), H("#E8409A"), H("#FF7A1A") };
                    for (int i = 0; i < 6; i++) k.Box(new Vector3(-0.3f + i * 0.12f, -0.35f, -0.12f), new Vector3(0.07f, 0.8f, 0.015f), fit[i]);
                }
                else if (masc) { k.Cylinder(Vector3.zero, 0.5f, 0.32f, 0.05f, 6, H("#F2B822")); for (int i = 0; i < 8; i++) k.Box(new Vector3(Mathf.Cos(i) * 0.3f, -0.2f, Mathf.Sin(i) * 0.3f), new Vector3(0.05f, 0.6f, 0.05f), i % 2 == 0 ? H("#C21E3A") : H("#138A4A")); }
                else k.Cylinder(Vector3.zero, 0.18f, 0.26f, 0.22f, 8, H("#D9C4A3") * tint);
            });
            foreach (var side in new[] { -1, 1 })
            {
                string L = side < 0 ? "L" : "R";
                var arm = Node("arm" + L, chest, new Vector3(side * 0.31f, 0.52f, 0));
                Part(arm, k => k.Box(new Vector3(0, -0.15f, 0), new Vector3(0.13f, 0.32f, 0.13f), tunic));
                var fore = Node("fore" + L, arm, new Vector3(0, -0.3f, 0));
                Part(fore, k => { k.Box(new Vector3(0, -0.14f, 0), new Vector3(0.11f, 0.28f, 0.11f), tunic); k.Box(new Vector3(0, -0.32f, 0), new Vector3(0.1f, 0.1f, 0.1f), skin); });
                if (side > 0 && (tonho || masc))
                {
                    var sw = Node("sword", fore, new Vector3(0, -0.34f, 0.04f));
                    Part(sw, k => { k.Box(new Vector3(0, 0, 0.05f), new Vector3(0.16f, 0.04f, 0.04f), gold); k.Box(new Vector3(0, 0, 0.5f), new Vector3(0.04f, 0.02f, 0.85f), masc ? H("#8A5A00") : H("#E8F7FF")); });
                }
                var thigh = Node("thigh" + L, hip, new Vector3(side * 0.13f, -0.02f, 0));
                Part(thigh, k => k.Box(new Vector3(0, -0.24f, 0), new Vector3(0.16f, 0.48f, 0.17f), pants));
                var shin = Node("shin" + L, thigh, new Vector3(0, -0.48f, 0));
                Part(shin, k => { k.Box(new Vector3(0, -0.22f, 0), new Vector3(0.14f, 0.44f, 0.15f), pants); k.Box(new Vector3(0, -0.47f, 0.05f), new Vector3(0.15f, 0.08f, 0.27f), boots); });
            }
            // sombra redonda
            var shadow = new MeshKit(); shadow.Cylinder(new Vector3(0, 0.02f, 0), 0.001f, 0.45f, 0.45f, 10, H("#0E0B1F"), true);
            sombra = MeshKit.Spawn("Sombra", shadow.Build("sombra"), PsxMaterials.Lit(new Color(1, 1, 1, 1), 1), transform).transform;
        }

        void BuildBoi()
        {
            Color veludo = H("#2A1A14"), real = H("#5A3A2A"), marfim = H("#F1E6CC"), ouro = H("#F2B822"), lenco = H("#2457D6");
            Color[] chita = { H("#C21E3A"), H("#F2B822"), H("#2457D6"), H("#138A4A"), H("#E8409A"), H("#FF7A1A"), H("#FFFFFF"), H("#7B2CBF") };
            var body = Node("body", visual, new Vector3(0, 1.35f, 0));
            Part(body, k =>
            {
                k.Box(Vector3.zero, new Vector3(1.3f, 0.75f, 2.3f), veludo);
                k.Box(new Vector3(0, 0.39f, 0), new Vector3(1.1f, 0.06f, 2.0f), real);
                for (int i = 0; i < 10; i++) k.Box(new Vector3(((i % 2) * 2 - 1) * 0.66f, 0.05f, -0.9f + i * 0.2f), new Vector3(0.02f, 0.14f, 0.14f), H("#6FA8FF"));   // espelhos
            });
            var skirt = Node("skirt", body, new Vector3(0, -0.35f, 0));
            Part(skirt, k => { for (int i = 0; i < 16; i++) { float a0 = i * Mathf.PI * 2 / 16; var d = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0) * 1.55f); k.Box(d * 0.8f + Vector3.down * 0.45f, new Vector3(0.34f, 0.95f, 0.06f), chita[i % chita.Length]); } });
            var neck = Node("neck", body, new Vector3(0, 0.2f, 1.1f));
            Part(neck, k => k.Box(new Vector3(0, 0.15f, 0.2f), new Vector3(0.55f, 0.55f, 0.5f), veludo));
            var head = Node("head", neck, new Vector3(0, 0.25f, 0.5f));
            Part(head, k =>
            {
                k.Box(new Vector3(0, 0.05f, 0.25f), new Vector3(0.62f, 0.5f, 0.55f), veludo);
                k.Box(new Vector3(0, -0.08f, 0.62f), new Vector3(0.4f, 0.32f, 0.3f), real);
                k.Box(new Vector3(0, 0.22f, 0.5f), new Vector3(0.66f, 0.12f, 0.05f), lenco);
                k.Box(new Vector3(0, 0.12f, 0.53f), new Vector3(0.14f, 0.14f, 0.03f), H("#E8F7FF"));
                k.Box(new Vector3(-0.2f, 0.08f, 0.52f), new Vector3(0.12f, 0.12f, 0.04f), H("#FFFFFF")); k.Box(new Vector3(0.2f, 0.08f, 0.52f), new Vector3(0.12f, 0.12f, 0.04f), H("#FFFFFF"));
                k.Box(new Vector3(-0.2f, 0.08f, 0.545f), new Vector3(0.06f, 0.07f, 0.02f), H("#0E0B1F")); k.Box(new Vector3(0.2f, 0.08f, 0.545f), new Vector3(0.06f, 0.07f, 0.02f), H("#0E0B1F"));
                foreach (var sd in new[] { -1, 1 })
                {
                    k.Push(Matrix4x4.TRS(new Vector3(sd * 0.3f, 0.25f, 0.25f), Quaternion.Euler(0, 0, -sd * 55), Vector3.one));
                    k.Cylinder(Vector3.zero, 0.42f, 0.07f, 0.035f, 5, marfim);
                    k.Push(Matrix4x4.TRS(new Vector3(sd * 0.62f, 0.55f, 0.25f), Quaternion.Euler(0, 0, sd * 20), Vector3.one));
                    k.Cylinder(Vector3.zero, 0.22f, 0.035f, 0.0f, 5, ouro);
                    k.Reset();
                }
            });
            var tail = Node("tail", body, new Vector3(0, 0.2f, -1.15f));
            Part(tail, k => { k.Box(new Vector3(0, -0.35f, -0.05f), new Vector3(0.06f, 0.7f, 0.06f), veludo); for (int i = 0; i < 4; i++) k.Box(new Vector3(0, -0.75f, -0.05f), new Vector3(0.05f + i * 0.02f, 0.25f, 0.02f), chita[i]); });
            var shadow = new MeshKit(); shadow.Cylinder(new Vector3(0, 0.02f, 0), 0.001f, 1.3f, 1.3f, 12, H("#0E0B1F"), true);
            sombra = MeshKit.Spawn("Sombra", shadow.Build("sombra"), PsxMaterials.Lit(Color.white, 1), transform).transform;
        }
    }
}
