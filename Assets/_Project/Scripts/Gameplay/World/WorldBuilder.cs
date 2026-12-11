using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// Cenario da rua e da roda. Com kit (EnvKitSO): porte do js/art/env.js do protoF sobre uma ESPINHA SUAVIZADA da
    /// pista (media movel de 8 tb, rua de meia-largura 6,4), casario dos 5 .glb posto pelo comprimento da linha das
    /// fachadas, igreja do largo, coqueiros, postes, tunel de arcos de bandeirinha a cada 2 batidas, cordoes de lanternas
    /// e a roda (world.js + env.js buildArena). Cor por PAPEL (uv1.y) repintada com a paleta do clipe (palettes.json).
    /// Sem kit: cenario provisorio procedural (versao anterior).
    /// </summary>
    public sealed class WorldBuilder : MonoBehaviour
    {
        public float chunkTb = 8;
        [Tooltip("Kit de cenario (.glb). Vazio = procedural provisorio.")]
        public EnvKitSO kit;
        [Tooltip("Inicio do salto do mirante (sb): depois dele a espinha fica no chao.")]
        public double jumpSb = 184;
        [Header("Povo da roda (3 fileiras como no world.js)")]
        public int crowdRows = 3;
        public int crowdPerRow = 24;
        public float crowdR0 = 13.6f, crowdRowStep = 0.85f, crowdScale = 1f;
        const float MinCrowdR = 13.6f;
        [Tooltip("Arco (u) por pessoa na roda; o numero por fileira sai da circunferencia (crowdPerRow vira minimo).")]
        public float crowdSpacing = 1.85f;
        [Tooltip("Multiplica o espacamento (protoF e mais denso: 0,7). Campo novo para nao depender do valor salvo na cena.")]
        public float crowdDensityK = 0.7f;
        public int crowdExtraRows = 1;
        [Tooltip("Igreja do largo livre: sem casa na frente dela (+-tb).")]
        public float churchGapTb = 2.4f;

        TrackSampler tr;
        RunChart chart;
        Rhythm.TrackBeatMap map;
        System.Random rng = new(91823);
        static Color H(string h) => LBMath.Hex(h).linear;   // projeto Linear: cor de vertice nao e convertida pela Unity (achado da ARTE)
        static Color HS(string h) => LBMath.Hex(h);         // sRGB cru (misturas como no protoF, convertidas no fim)
        static readonly Color[] Chita = { H("#D7263D"), H("#FFC233"), H("#1B4FBF"), H("#2FBF71"), H("#FF3FA4"), H("#FF7A1A"), H("#7B2CBF") };
        static readonly Color[] Casas = { H("#E8A86A"), H("#D9C4A3"), H("#8E4436"), H("#C26A44"), H("#2E7480"), H("#7473A0"), H("#A08A9A"), H("#F1E6CC"), H("#3F6E45"), H("#B79F86") };

        /// <summary>Cenario na camada 8: o QTE esconde essa camada (fundo chapado, B1).</summary>
        public int sceneryLayer = 8;
        void SetLayer(Transform t) { foreach (var c in t.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = sceneryLayer; }

        public void Build(TrackSampler track, Rhythm.TrackBeatMap beatMap, RunChart ch, double sb0, double sb1, IList<SetPieceDef> setPieces)
        {
            tr = track; map = beatMap; chart = ch;
            if (kit && kit.HasStreet) BuildKit(sb0, sb1, setPieces);
            else BuildFallback(sb0, sb1, setPieces);
            SetLayer(transform);
        }

        public void BuildArena(Vector3 c, out List<ActorRig> crowd)
        {
            crowd = new List<ActorRig>();
            if (kit && kit.HasStreet) ArenaKit(c, crowd); else ArenaFallback(c, crowd);
        }

        // =====================================================================================================
        // KIT: porte do env.js
        // =====================================================================================================
        const float DT = 0.25f, RW = 6.4f, SW = 1.9f;   // env.js:13-15

        // papeis de cor (ENV.R, env.js:18-25 = palettes.json envRoles)
        static class R
        {
            public const int road = 0, roadJ = 1, gutter = 2, curb = 3, walk = 4, walkJ = 5, wall = 6, wallS = 12, trim = 18, trimS = 19,
                roof = 20, roofS = 21, roofE = 22, wood = 23, woodS = 24, shutA = 25, shutB = 26, glass = 27, @base = 28, leaf = 29, leafS = 30,
                trunk = 31, metal = 32, water = 33, waterL = 34, ground = 35, far1 = 36, far2 = 37, cloud = 38, cloudS = 39, sun = 40, @string = 41,
                flag = 42, lantern = 47, laje = 48, lajeS = 49, tank = 50, tankS = 51, churchW = 52, churchT = 53, churchS = 54, far3 = 55,
                groundS = 56, glassD = 57, stone = 58, stoneS = 59, shutAS = 60, shutBS = 61, baseS = 62, sunL = 63, pool = 64, poolE = 65, roadS = 66, far0 = 67;
        }

        // ------------------------------------------------------------ espinha suavizada (env.js:323-350)
        struct SF { public Vector3 pos, tan, side; public float g, tb; public bool j, cliff; }

        sealed class Spine
        {
            public readonly float tb0, tb1, jb0;
            readonly int n;
            readonly float[] X, Y, Z, TX, TZ;

            public Spine(TrackSampler tr, float jb0)
            {
                this.jb0 = jb0; tb0 = -16; tb1 = tr.TbEnd;
                n = Mathf.FloorToInt((tb1 - tb0) / DT) + 1;
                X = new float[n]; Y = new float[n]; Z = new float[n]; TX = new float[n]; TZ = new float[n];
                var s0 = tr.Sample(0); var t0 = s0.tangent;
                for (int i = 0; i < n; i++)
                {
                    float tb = tb0 + i * DT;
                    if (tb < 0) { X[i] = s0.pos.x + t0.x * tb * 4; Z[i] = s0.pos.z + t0.z * tb * 4; Y[i] = s0.pos.y; continue; }
                    var s = tr.Sample(tb); X[i] = s.pos.x; Z[i] = s.pos.z; Y[i] = tb >= jb0 ? 0 : s.pos.y;
                }
                int W = Mathf.RoundToInt(8 / DT);
                var sx = Box1(Box1(X, W), W); var sz = Box1(Box1(Z, W), W);
                // perto do fim volta para a pista (a roda fica na ponta)
                for (int i = 0; i < n; i++) { float k = Mathf.Clamp01((i - (n - 1 - 6 / DT)) / (4 / DT)); sx[i] += (X[i] - sx[i]) * k; sz[i] += (Z[i] - sz[i]) * k; }
                for (int i = 0; i < n; i++)
                {
                    int a = Mathf.Max(0, i - 1), b = Mathf.Min(n - 1, i + 1);
                    float dx = sx[b] - sx[a], dz = sz[b] - sz[a], l = Mathf.Sqrt(dx * dx + dz * dz); if (l < 1e-6f) l = 1;
                    TX[i] = dx / l; TZ[i] = dz / l;
                }
                Array.Copy(sx, X, n); Array.Copy(sz, Z, n);
            }

            static float[] Box1(float[] A, int W)
            {
                int n = A.Length, h = W >> 1; var o = new float[n]; double acc = 0;
                float At(int i) => A[Mathf.Clamp(i, 0, n - 1)];
                for (int i = -h; i <= h; i++) acc += At(i);
                for (int i = 0; i < n; i++) { o[i] = (float)(acc / (2 * h + 1)); acc += At(i + h + 1) - At(i - h); }
                return o;
            }

            public SF At(float tb)
            {
                float f = Mathf.Clamp((tb - tb0) / DT, 0, n - 1.0001f); int i = (int)f, j = i + 1; float k = f - i;
                var o = new SF { tb = tb };
                o.g = tb >= jb0 ? 0 : (tb0 + j * DT >= jb0 ? Y[i] : Mathf.Lerp(Y[i], Y[j], k));
                o.pos = new Vector3(Mathf.Lerp(X[i], X[j], k), o.g, Mathf.Lerp(Z[i], Z[j], k));
                o.tan = new Vector3(Mathf.Lerp(TX[i], TX[j], k), 0, Mathf.Lerp(TZ[i], TZ[j], k)).normalized;
                o.side = new Vector3(o.tan.z, 0, -o.tan.x);   // direita no espaco canhoto (igual ao TrackSampler)
                return o;
            }
        }

        // ------------------------------------------------------------ rng do protoF (mulberry32, env.js:226)
        sealed class Mulberry
        {
            uint a;
            public Mulberry(uint seed) { a = seed; }
            public float Next()
            {
                unchecked
                {
                    a += 0x6D2B79F5u;
                    uint t = (a ^ (a >> 15)) * (1u | a);
                    t = (t + ((t ^ (t >> 7)) * (61u | t))) ^ t;
                    return (float)((t ^ (t >> 14)) / 4294967296.0);
                }
            }
        }

        // ------------------------------------------------------------ paletas por clipe (env.js:34-117)
        static Dictionary<string, Color[]> palCache;
        static TextAsset palSrc;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { palCache = null; palSrc = null; matCache.Clear(); }

        const string BasePalJson = @"{""road"":""#8A8892"",""roadJ"":""#706E7E"",""curb"":""#D8CCB4"",""walk"":""#D6CCB4"",""trim"":""#FBF4E4"",""roof"":""#B85A3C"",""wood"":""#7A4A32"",
""shutA"":""#2E7480"",""shutB"":""#3F7A4A"",""glass"":""#2E2A44"",""base"":""#8E7A6E"",""leaf"":""#3F7A45"",""trunk"":""#8A6A50"",""metal"":""#2E3440"",""ground"":""#B8A486"",
""string"":""#4A3A3A"",""lantern"":""#FFC86B"",""laje"":""#C8C0B4"",""tank"":""#3A6EA8"",""churchW"":""#F6F0E2"",""churchT"":""#E0B040"",""stone"":""#A89A8A"",
""flags"":[""#C21E3A"",""#F2B822"",""#2457D6"",""#138A4A"",""#E8409A""],""tint"":""#3E5A88"",""k"":0.34,
""walls"":[""#F1E6CC"",""#BFDCD2"",""#9CC6CC"",""#EED692"",""#F4D6BC"",""#A9CBB2""]}";

        Color[] Pal(string id)
        {
            var src = kit ? kit.palettes : null;
            if (palCache == null || palSrc != src)
            {
                palCache = new Dictionary<string, Color[]>(); palSrc = src;
                if (src)
                {
                    var root = MiniJson.Parse(src.text).AsObj();
                    var ec = root.Get("envClip").AsObj();
                    if (ec != null) foreach (var kv in ec)
                        {
                            var p = kv.Value.AsObj(); if (p == null) continue;
                            palCache[kv.Key] = BakePal(p); palMeta[kv.Key] = Meta(p);
                            var sd = p.Get("sunDir").AsList(); if (sd.Count >= 3) palDir[kv.Key] = new Vector3(Convert.ToSingle(sd[0]), Convert.ToSingle(sd[1]), Convert.ToSingle(sd[2]));
                        }
                }
                palCache["_base"] = BakePal(MiniJson.Parse(BasePalJson).AsObj());
            }
            if (id != null && palCache.TryGetValue(id, out var r)) return r;
            return palCache.TryGetValue("cortejo", out r) ? r : palCache["_base"];
        }

        static Color[] BakePal(Dictionary<string, object> p)
        {
            var o = new Color[128];   // a = 0: papel sem cor (mantem a assada)
            string G(string k) => p.Str(k);
            var tint = HS(G("tint") ?? "#4A4778"); float kk = (float)p.Num("k", 0.36);
            Color Sh(string h, float k) { var x = HS(h); return new Color((x.r + (tint.r - x.r) * k) * 0.94f, (x.g + (tint.g - x.g) * k) * 0.94f, (x.b + (tint.b - x.b) * k) * 0.94f, 1); }
            void Set(int i, string h) { if (h != null) o[i] = HS(h); }
            void SetS(int i, string h, float k) { if (h != null) o[i] = Sh(h, k); }
            void SetM(int i, string a, string b, float k) { if (a != null && b != null) { var c = Color.Lerp(HS(a), HS(b), k); c.a = 1; o[i] = c; } }
            string road = G("road"), roadJ = G("roadJ"), walk = G("walk"), trim = G("trim"), roof = G("roof"), wood = G("wood"), shutA = G("shutA"), shutB = G("shutB");
            string glass = G("glass"), bas = G("base"), leaf = G("leaf"), ground = G("ground"), laje = G("laje"), tank = G("tank"), churchW = G("churchW"), stone = G("stone"), pool = G("pool");
            Set(R.road, road); Set(R.roadJ, roadJ); SetM(R.roadS, road, roadJ, 0.55f); SetS(R.gutter, road, kk * 0.5f); Set(R.curb, G("curb")); Set(R.walk, walk); SetS(R.walkJ, walk, kk * 0.35f);
            Set(R.trim, trim); SetS(R.trimS, trim, kk); Set(R.roof, roof); SetS(R.roofS, roof, kk * 0.55f); SetS(R.roofE, roof, 0.75f);
            Set(R.wood, wood); SetS(R.woodS, wood, kk); Set(R.shutA, shutA); Set(R.shutB, shutB); SetS(R.shutAS, shutA, kk); SetS(R.shutBS, shutB, kk);
            Set(R.glass, glass); Set(R.glassD, G("glassD") ?? glass); Set(R.@base, bas); SetS(R.baseS, bas, kk);
            Set(R.leaf, leaf); SetS(R.leafS, leaf, kk); Set(R.trunk, G("trunk")); Set(R.metal, G("metal")); Set(R.water, G("water")); Set(R.waterL, G("waterL"));
            Set(R.ground, ground); SetS(R.groundS, ground, kk); Set(R.far1, G("far1")); Set(R.far2, G("far2")); Set(R.far3, G("far3"));
            Set(R.cloud, G("cloud")); Set(R.sun, G("sun")); Set(R.@string, G("string")); Set(R.lantern, G("lantern"));
            {   // env.js:107-108: far0 = far1 na sombra do tint; nuvem de baixo e halo do sol misturados ao ceu
                var sky = p.Get("sky").AsList();
                if (G("far1") != null) SetS(R.far0, G("far1"), 0.3f);
                if (G("cloud") != null && sky.Count > 1) SetM(R.cloudS, G("cloud"), sky[1] as string, 0.45f);
                if (G("sun") != null && sky.Count > 2) SetM(R.sunL, G("sun"), sky[2] as string, 0.5f);
            }
            Set(R.laje, laje); SetS(R.lajeS, laje, kk); Set(R.tank, tank); SetS(R.tankS, tank, kk);
            Set(R.pool, pool ?? road); if (pool != null) SetM(R.poolE, pool, road, 0.5f); else Set(R.poolE, road);
            Set(R.churchW, churchW); Set(R.churchT, G("churchT")); SetS(R.churchS, churchW, kk); Set(R.stone, stone); SetS(R.stoneS, stone, kk);
            var walls = p.Get("walls").AsList();
            for (int i = 0; i < walls.Count && i < 6; i++) { var h = walls[i] as string; Set(R.wall + i, h); SetS(R.wallS + i, h, kk); }
            var flags = p.Get("flags").AsList();
            for (int i = 0; i < flags.Count && i < 5; i++) Set(R.flag + i, flags[i] as string);
            for (int i = 0; i < o.Length; i++) if (o[i].a > 0) { var c = o[i].linear; c.a = 1; o[i] = c; }   // sRGB -> linear (cor de vertice)
            return o;
        }

        static string ClipAt(double sb) => sb < 16 ? "apito" : sb < 48 ? "cortejo" : sb < 80 ? "tunel" : sb < 96 ? "telhados" : sb < 128 ? "boi" : sb < 160 ? "corre" : sb < 192 ? "mirante" : "embaixada";

        Color[] pal; string palId;

        // luz do clipe (env.js setClip: uLit/uLK): noite = lampioes quentes sobre a base escurecida; dia = sombra das casas
        struct PalLight { public bool moon; public Color lit; public float litK, shK; public Vector3 sun; public float sunEl; }
        static readonly Dictionary<string, PalLight> palMeta = new();
        static readonly Dictionary<string, Vector3> palDir = new();   // sunDir (azimute, elevacao, tamanho)
        static PalLight Meta(Dictionary<string, object> p)
        {
            bool moon = p.Get("moon") is bool b && b;
            var L = new PalLight { moon = moon, lit = H(p.Str("lit") ?? p.Str("pool") ?? "#D4A472"), litK = (float)p.Num("litK", moon ? 1 : 0), shK = (float)p.Num("shK", moon ? 0.55 : 1) };
            var sd = p.Get("sunDir").AsList(); float az = sd.Count > 0 ? Convert.ToSingle(sd[0]) : 40, el = sd.Count > 1 ? Convert.ToSingle(sd[1]) : 38;
            L.sun = new Vector3(Mathf.Cos(az * Mathf.Deg2Rad), 0, -Mathf.Sin(az * Mathf.Deg2Rad));   // Z espelhado
            L.sunEl = el; return L;
        }
        PalLight Light() => palId != null && palMeta.TryGetValue(palId, out var l) ? l : new PalLight { shK = 1, sun = Vector3.right, sunEl = 38 };
        void PalAt(float tb) { palId = ClipAt(map.SB(tb)); pal = Pal(palId); }
        void PalId(string id) { palId = id; pal = Pal(id); }
        Color Col(int role) => pal != null && role >= 0 && role < pal.Length && pal[role].a > 0 ? pal[role] : Color.gray;

        // ------------------------------------------------------------ materiais
        static readonly Dictionary<string, Material> matCache = new();
        Material CachedMat(string key, Func<Material> make)
        {
            if (matCache.TryGetValue(key, out var m) && m) return m;
            m = make(); matCache[key] = m; return m;
        }
        Material EnvMat(float affine) => CachedMat($"env_{affine:0.00}_{kit.envUnlit:0.00}", () =>
        {
            var m = new Material(PsxMaterials.VertexLit(affine, 1)) { name = "PSX_Env_" + affine.ToString("0.0") };
            m.SetFloat("_Cull", 0); m.SetFloat("_Unlit", kit.envUnlit);
            return m;
        });
        // chao: cor exata da paleta (protoF envCor, sem a luz lilas da cena) e sem tremor de vertice (o snap racha as juncoes T do calcamento)
        Material FloorMat() => CachedMat($"env_chao_{kit.groundAffine:0.00}", () =>
        {
            var m = new Material(PsxMaterials.VertexLit(kit.groundAffine, 0)) { name = "PSX_Env_Chao" };
            m.SetFloat("_Cull", 0); m.SetFloat("_Unlit", 1);
            return m;
        });
        // fachadas: a luz da cena entra no maximo 40% (senao a telha vira marrom e a cal fica lilas)
        Material FacadeMat() => CachedMat($"env_fach_{kit.facadeAffine:0.00}_{kit.envUnlit:0.00}", () =>
        {
            var m = new Material(PsxMaterials.VertexLit(kit.facadeAffine, 1)) { name = "PSX_Env_Fachada" };
            m.SetFloat("_Cull", 0); m.SetFloat("_Unlit", Mathf.Max(kit.envUnlit, 0.6f));
            ApplyPatterns(m);
            return m;
        });

        /// <summary>Varios padroes no shader de cenario (contrato com ARTE: PSXPatterns, keyword _PSX_PAT; id = uv2.y com 1-v).</summary>
        void ApplyPatterns(Material m)
        {
            if (!m || !kit || kit.patterns == null) return;
            PSXPatterns.Apply(m, kit.patterns, kit.patMean, kit.patTile);
        }

        Material PropMat(Material src)
        {
            Texture tex = null; Color tint = Color.white;
            if (src)
            {
                foreach (var pn in new[] { "baseColorTexture", "_BaseMap", "_MainTex", "_BaseColorMap" })
                    if (src.HasProperty(pn)) { tex = src.GetTexture(pn); if (tex) break; }
                foreach (var pn in new[] { "baseColorFactor", "_BaseColor", "_Color" })
                    if (src.HasProperty(pn)) { tint = src.GetColor(pn); break; }
            }
            string key = $"prop_{(tex ? tex.GetInstanceID() : 0)}_{ColorUtility.ToHtmlStringRGB(tint)}_{kit.facadeAffine:0.00}";
            return CachedMat(key, () =>
            {
                var m = new Material(PsxMaterials.VertexLit(kit.facadeAffine, 1)) { name = "PSX_Prop_" + (tex ? tex.name : "liso") };
                if (tex) m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", tint);
                return m;
            });
        }

        // ------------------------------------------------------------ pedacos (chunks) e malhas do kit
        /// <summary>Chao com padrao pintado: UV em ladrilhos e um submesh por padrao (0 = liso).</summary>
        sealed class FloorKit
        {
            public readonly List<Vector3> v = new(); public readonly List<Color> c = new(); public readonly List<Vector2> uv = new();
            public readonly Dictionary<int, List<int>> t = new();
            public void Quad(int pat, Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Color ca, Color cb, Color c2, Color cd)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, cc - a), Vector3.up) < 0) { (a, d) = (d, a); (b, cc) = (cc, b); (ua, ud) = (ud, ua); (ub, uc) = (uc, ub); (ca, cd) = (cd, ca); (cb, c2) = (c2, cb); }
                int i = v.Count; v.Add(a); v.Add(b); v.Add(cc); v.Add(d); uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud); c.Add(ca); c.Add(cb); c.Add(c2); c.Add(cd);
                if (!t.TryGetValue(pat, out var l)) t[pat] = l = new List<int>();
                l.Add(i); l.Add(i + 1); l.Add(i + 2); l.Add(i); l.Add(i + 2); l.Add(i + 3);
            }
            public Mesh Build(string name, out List<int> pats)
            {
                var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                m.SetVertices(v); m.SetColors(c); m.SetUVs(0, uv);
                // id do padrao em uv2.y (contrato ARTE: id = round((1-v)*255)); x = 0,5 sombra neutra
                var u2 = new Vector2[v.Count]; for (int i = 0; i < u2.Length; i++) u2[i] = new Vector2(0.5f, 1);
                foreach (var kv in t) foreach (int i in kv.Value) u2[i] = new Vector2(0.5f, 1 - kv.Key / 255f);
                m.uv3 = u2;
                pats = new List<int>(t.Keys); pats.Sort(); m.subMeshCount = pats.Count;
                for (int k = 0; k < pats.Count; k++) m.SetTriangles(t[pats[k]], k);
                var n = new Vector3[v.Count]; for (int i = 0; i < n.Length; i++) n[i] = Vector3.up; m.normals = n;
                m.RecalculateBounds(); return m;
            }
        }

        // ---- luz pintada no vertice (env.js gRoad/lightSpots): pocas de lampiao a noite, sombra diagonal das casas de dia
        readonly List<(Vector3 p, float r)> lights = new();
        Color Shade(Color col, Vector3 p, float tb, float d)
        {
            var L = Light();
            if (L.moon || L.litK > 0)
            {   // a base noturna ja vem escura na paleta: so soma a luz quente do lampiao (multiplica a cor + um pouco de brilho proprio)
                float best = 0;
                foreach (var (lp, lr) in lights) { float dx = p.x - lp.x, dz = p.z - lp.z; float q = 1 - Mathf.Sqrt(dx * dx + dz * dz) / lr; if (q > best) best = q; }
                if (best <= 0) return col;
                float k = Mathf.Pow(best, 1.4f) * Mathf.Max(0.6f, L.litK);
                return new Color(Mathf.Min(1, col.r + (col.r * L.lit.r * 1.25f + L.lit.r * 0.1f) * k), Mathf.Min(1, col.g + (col.g * L.lit.g * 1.25f + L.lit.g * 0.1f) * k), Mathf.Min(1, col.b + (col.b * L.lit.b * 1.25f + L.lit.b * 0.1f) * k), 1);
            }
            // dia: casas do lado do sol jogam sombra na calcada e na beira da rua; borda em diente de serra = diagonal por casa
            var s = sp.At(tb); float side = Vector3.Dot(s.side, L.sun);
            if (Mathf.Abs(side) < 0.12f) return col;
            int sd = side > 0 ? 1 : -1; float fd = FrontD(tb, sd);
            float reach = Mathf.Clamp(4.6f / Mathf.Tan(Mathf.Max(6, L.sunEl) * Mathf.Deg2Rad) * Mathf.Abs(side), 1.4f, 5.5f);
            float saw = Mathf.Repeat(tb * 4 / 5.2f + (sd > 0 ? 0.37f : 0), 1);   // cada casa ~5 u: a sombra encolhe ao longo dela
            float edge = fd - reach * (0.55f + 0.45f * saw);
            float x = d * sd;
            float sh = Mathf.Clamp01((x - edge) / 0.35f);
            return Color.Lerp(col, col * 0.72f, sh * 0.85f);
        }

        // quad de chao sobre a espinha (a,b) com x lateral [x0,x1], padrao pat, n colunas para a luz
        void FloorQ(Chunk ch, SF a, SF b, float x0, float x1, float y, int pat, int role, int cols = 1) => FloorQ(ch, a, b, x0, x1, x0, x1, y, pat, role, cols);
        void FloorQ(Chunk ch, SF a, SF b, float xa0, float xa1, float xb0, float xb1, float y, int pat, int role, int cols)
        {
            var col = Col(role); var tile = kit.Tile(pat);
            Vector3 W(SF s, float x) => new(s.pos.x + s.side.x * x, s.g + y, s.pos.z + s.side.z * x);
            Vector2 U(SF s, float x) => new(x / tile.x, s.tb * TrackSampler.UnitsPerTb / tile.y);
            for (int k = 0; k < cols; k++)
            {
                float f0 = k / (float)cols, f1 = (k + 1) / (float)cols;
                float a0 = Mathf.Lerp(xa0, xa1, f0), a1 = Mathf.Lerp(xa0, xa1, f1), b0 = Mathf.Lerp(xb0, xb1, f0), b1 = Mathf.Lerp(xb0, xb1, f1);
                var p0 = W(a, a0); var p1 = W(a, a1); var p2 = W(b, b1); var p3 = W(b, b0);
                ch.floor.Quad(pat, p0, p1, p2, p3, U(a, a0), U(a, a1), U(b, b1), U(b, b0),
                    Shade(col, p0, a.tb, a0), Shade(col, p1, a.tb, a1), Shade(col, p2, b.tb, b1), Shade(col, p3, b.tb, b0));
            }
        }

        // chao com padrao: caminho do shader (_PSX_PAT, contraste K da ARTE = env.js), um material so
        Material PatFloorMat(int pat) => CachedMat($"env_chao_pat_{kit.groundAffine:0.00}", () =>
        {
            var m = new Material(FloorMat()) { name = "PSX_Env_Chao_Padrao" };
            ApplyPatterns(m);
            return m;
        });

        sealed class Chunk { public float tb0, tb1; public Transform root; public readonly List<Placed> pending = new(); public readonly MeshKit ground = new(); public readonly FloorKit floor = new(); public readonly List<CombineInstance> env = new(), foliage = new(); }
        List<Chunk> chunks;
        float chunkA;
        Chunk ChunkOf(float tb) => chunks[Mathf.Clamp(Mathf.FloorToInt((tb - chunkA) / chunkTb), 0, chunks.Count - 1)];

        readonly Dictionary<GameObject, List<(Mesh mesh, Matrix4x4 rel)>> parts = new();
        readonly Dictionary<(Mesh, string, int, int, bool), Mesh> variants = new();
        readonly Dictionary<Mesh, Mesh> whiteMeshes = new();

        List<(Mesh mesh, Matrix4x4 rel)> Parts(GameObject prefab)
        {
            if (parts.TryGetValue(prefab, out var l)) return l;
            l = new List<(Mesh, Matrix4x4)>();
            var w2l = prefab.transform.worldToLocalMatrix;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh) l.Add((mf.sharedMesh, w2l * mf.transform.localToWorldMatrix));
            parts[prefab] = l; return l;
        }

        /// <summary>Copia da malha com as cores de vertice repintadas pela paleta (papel = uv1.y*255).</summary>
        Mesh Variant(Mesh src, int wall, int flag, bool dark, bool lit = false)
        {
            if (!src || !src.isReadable) return src;
            var L = Light(); lit &= L.moon;
            var key = (src, palId, wall, flag + (lit ? 100 : 0), dark);
            if (variants.TryGetValue(key, out var m) && m) return m;
            int n = src.vertexCount;
            var cols = new List<Color>(n); src.GetColors(cols);
            if (cols.Count != n) { cols.Clear(); for (int i = 0; i < n; i++) cols.Add(Color.white); }
            var uv1 = new List<Vector2>(n); src.GetUVs(1, uv1);
            var roles = new int[n]; for (int i = 0; i < n; i++) roles[i] = -1;
            if (uv1.Count == n && pal != null)
                for (int i = 0; i < n; i++)
                {
                    int r = Remap(RoleOf(uv1[i].y), wall, flag, dark); roles[i] = r;
                    if (r >= 0 && r < pal.Length && pal[r].a > 0) cols[i] = pal[r];
                }
            var uv2 = new List<Vector2>(n); src.GetUVs(2, uv2);
            if (uv2.Count == n)   // TEXCOORD_2.x = sombra/AO assada (0,5 neutro; env.js canal g): so escurece (a luz quente de lampiao fica para a noite)
                for (int i = 0; i < n; i++) { float k = Mathf.Lerp(0.58f, 1f, Mathf.Clamp01(uv2[i].x * 2)); var c = cols[i]; cols[i] = new Color(c.r * k, c.g * k, c.b * k, c.a); }
            if (lit)   // casa acordada na noite: vidro e porta acesos (luz de dentro), REV_ARTE d APITO/BOI
                for (int i = 0; i < n; i++)
                {
                    int r = roles[i];
                    if (r == R.glass || r == R.glassD) cols[i] = Color.Lerp(L.lit, Col(R.lantern), 0.45f);
                    else if (r == R.wood || r == R.woodS) { var c = cols[i]; cols[i] = new Color(Mathf.Min(1, c.r * 0.55f + L.lit.r * 0.55f), Mathf.Min(1, c.g * 0.55f + L.lit.g * 0.45f), Mathf.Min(1, c.b * 0.55f + L.lit.b * 0.3f), 1); }
                }
            m = Instantiate(src); m.name = $"{src.name}_{palId}_{wall}{flag}{(dark ? "d" : "")}{(lit ? "L" : "")}";
            m.SetColors(cols);
            // pulso de hype: bandeirolas das pecas de festa balancam (peso pela altura abaixo do fio), lanterna/lampiao brilha
            string sn = src.name.ToLowerInvariant(); bool festa = sn.Contains("bandeir") || sn.Contains("cordao") || sn.Contains("estandarte") || sn.Contains("serpentina");
            if (uv1.Count == n)
            {
                var pu = new Vector2[n]; bool any = false; var vs = src.vertices; float top = src.bounds.max.y, hh = Mathf.Max(0.05f, src.bounds.size.y * 0.35f);
                for (int i = 0; i < n; i++)
                {
                    int r = roles[i];
                    if (festa && r >= R.flag && r < R.flag + 5) { pu[i] = new Vector2(1, Mathf.Clamp01((top - vs[i].y) / hh)); any = true; }
                    else if (r == R.lantern) { pu[i] = new Vector2(2, (i % 7) / 7f); any = true; }
                }
                if (any) m.SetUVs(3, pu);
            }
            variants[key] = m; return m;
        }

        /// <summary>Papel de cor de um vertice (uv1.y). O glTFast entrega V como 1-v: o EnvKitBuilder mede qual leitura cai nos papeis validos (flipRoles).</summary>
        int RoleOf(float v) => Mathf.RoundToInt((kit.flipRoles ? 1 - v : v) * 255);

        static int Remap(int r, int wall, int flag, bool dark)
        {
            if (r >= R.wall && r < R.wall + 6) r = R.wall + (r - R.wall + wall) % 6;
            else if (r >= R.wallS && r < R.wallS + 6) r = R.wallS + (r - R.wallS + wall) % 6;
            else if (r >= R.flag && r < R.flag + 5) r = R.flag + (r - R.flag + flag) % 5;
            if (!dark) return r;
            // fileira de tras (env.js:559): tudo no tom de sombra
            if (r >= R.wall && r < R.wall + 6) return r + 6;
            switch (r)
            {
                case R.trim: return R.trimS;
                case R.roof: return R.roofS;
                case R.wood: return R.woodS;
                case R.shutA: return R.shutAS;
                case R.shutB: return R.shutBS;
                case R.@base: return R.baseS;
                case R.laje: return R.lajeS;
                case R.tank: return R.tankS;
                case R.churchW: return R.churchS;
            }
            return r;
        }

        /// <summary>Peca do kit posta num pedaco: fica pendente ate o Finish, para a folga da camera poder empurrar ou tirar.</summary>
        sealed class Placed { public EnvKitSO.Entry e; public Matrix4x4 m; public int wall, flag; public bool dark, foliage, drop, lit; public string pal; public Vector3 push; public float tb; }

        /// <summary>Poe uma peca do kit no pedaco (pendente: entra na malha combinada no Finish). push = direcao para longe da rua (casas), zero = so tira.</summary>
        Placed Put(Chunk ch, EnvKitSO.Entry e, Matrix4x4 m, int wall = 0, int flag = 0, bool dark = false, bool foliage = false, Vector3 push = default, float tb = float.NaN)
        {
            if (e == null || !e.prefab) return null;
            var p = new Placed { e = e, m = m, wall = wall, flag = flag, dark = dark, foliage = foliage, pal = palId, push = push, tb = tb };
            ch.pending.Add(p); return p;
        }

        void Commit(Chunk ch, Placed p)
        {
            var e = p.e; var m = p.m;
            if (p.pal != palId) PalId(p.pal);
            var ps = Parts(e.prefab);
            bool ok = ps.Count > 0; foreach (var q in ps) if (!q.mesh.isReadable) ok = false;
            if (ok)
            {
                foreach (var (mesh, rel) in ps)
                {
                    var v = Variant(mesh, p.wall, p.flag, p.dark, p.lit);
                    for (int s = 0; s < v.subMeshCount; s++) (p.foliage ? ch.foliage : ch.env).Add(new CombineInstance { mesh = v, subMeshIndex = s, transform = m * rel });
                }
                return;
            }
            var go = Spawn(e, ch.root, m);
            var mat = EnvMat(kit.facadeAffine);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { var arr = r.sharedMaterials; for (int i = 0; i < arr.Length; i++) arr[i] = mat; r.sharedMaterials = arr; r.shadowCastingMode = ShadowCastingMode.Off; }
        }

        GameObject Spawn(EnvKitSO.Entry e, Transform parent, Matrix4x4 m)
        {
            var go = Instantiate(e.prefab, parent, false); go.name = e.id;
            go.transform.localPosition = m.GetColumn(3);
            go.transform.localRotation = m.rotation;
            go.transform.localScale = m.lossyScale;
            return go;
        }

        /// <summary>Prop texturizado (banco, carroca, cesto): instancia, troca o material pelo PSX e da cor de vertice branca.</summary>
        GameObject SpawnProp(EnvKitSO.Entry e, Transform parent, Matrix4x4 m)
        {
            var go = Spawn(e, parent, m);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var arr = r.sharedMaterials; for (int i = 0; i < arr.Length; i++) arr[i] = PropMat(arr[i]); r.sharedMaterials = arr;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var src = mf.sharedMesh; if (!src || !src.isReadable) continue;
                var cl = new List<Color>(); src.GetColors(cl); if (cl.Count == src.vertexCount) continue;
                if (!whiteMeshes.TryGetValue(src, out var wm) || !wm)
                {
                    wm = Instantiate(src); wm.name = src.name + "_vc";
                    var w = new Color[src.vertexCount]; for (int i = 0; i < w.Length; i++) w[i] = Color.white; wm.colors = w;
                    whiteMeshes[src] = wm;
                }
                mf.sharedMesh = wm;
            }
            return go;
        }

        // ------------------------------------------------------------ geometria procedural (papeis)
        struct Fr { public Vector3 o, r, f; }
        // moldura local: x ao longo da rua, y para cima, z para FORA da fachada (env.js:156)
        static Fr Frame(Vector3 o, Vector3 f) { var fz = new Vector3(f.x, 0, f.z).normalized; return new Fr { o = o, r = Vector3.Cross(fz, Vector3.up).normalized, f = fz }; }
        static Vector3 L(Fr F, float x, float y, float z) => F.o + F.r * x + Vector3.up * y + F.f * z;

        void Q(MeshKit k, Vector3 a, Vector3 b, Vector3 c, Vector3 d, int role, Vector3 toward) => k.QuadToward(a, b, c, d, Col(role), toward);
        void T(MeshKit k, Vector3 a, Vector3 b, Vector3 c, int role, Vector3 toward)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), toward) < 0) (b, c) = (c, b);
            k.Tri(a, b, c, Col(role));
        }

        // caixa com papeis por face (env.js:159); -1 = sem face
        void BoxF(MeshKit k, Fr F, float x0, float x1, float y0, float y1, float z0, float z1, int f = -1, int b = -1, int l = -1, int r = -1, int t = -1, int bo = -1)
        {
            Vector3 c0 = L(F, x0, y0, z0), c1 = L(F, x1, y0, z0), c2 = L(F, x1, y1, z0), c3 = L(F, x0, y1, z0), c4 = L(F, x0, y0, z1), c5 = L(F, x1, y0, z1), c6 = L(F, x1, y1, z1), c7 = L(F, x0, y1, z1);
            if (f >= 0) Q(k, c4, c5, c6, c7, f, F.f);
            if (b >= 0) Q(k, c1, c0, c3, c2, b, -F.f);
            if (l >= 0) Q(k, c0, c4, c7, c3, l, -F.r);
            if (r >= 0) Q(k, c5, c1, c2, c6, r, F.r);
            if (t >= 0) Q(k, c7, c6, c2, c3, t, Vector3.up);
            if (bo >= 0) Q(k, c0, c1, c5, c4, bo, Vector3.down);
        }

        // poca de luz do lampiao (env.js:641): some de dia (papel = cor da rua)
        void Pool(MeshKit k, Vector3 c)
        {
            const int N = 10;
            for (int i = 0; i < N; i++)
            {
                float a0 = i * Mathf.PI * 2 / N, a1 = (i + 1) * Mathf.PI * 2 / N;
                Vector3 P(float r, float a) => new(c.x + Mathf.Cos(a) * r, c.y + 0.03f, c.z + Mathf.Sin(a) * r);
                T(k, P(0, 0), P(1.6f, a0), P(1.6f, a1), R.pool, Vector3.up);
                Q(k, P(1.6f, a0), P(2.4f, a0), P(2.4f, a1), P(1.6f, a1), R.poolE, Vector3.up);
            }
        }

        // fio de bandeirinhas entre dois pontos (env.js:310)
        void FlagLine(MeshKit k, Vector3 a, Vector3 b, float sag, int n, int[] cols, float size, int phase)
        {
            var dir = b - a; dir.Normalize();
            var perp = new Vector3(-dir.z, 0, dir.x).normalized * 0.015f;
            Vector3 At(float t) { var p = Vector3.Lerp(a, b, t); p.y -= Mathf.Sin(Mathf.PI * t) * sag; return p; }
            for (int i = 0; i < 16; i++)
            {
                var p0 = At(i / 16f); var p1 = At((i + 1) / 16f);
                Q(k, p0 + perp, p1 + perp, p1 - perp + Vector3.down * 0.05f, p0 - perp + Vector3.down * 0.05f, R.@string, perp);
            }
            for (int i = 0; i < n; i++)
            {
                var p = At((i + 0.5f) / n); float hw = size * 0.5f;
                Vector3 ta = p - dir * hw, tb = p + dir * hw, tc = p + Vector3.down * size * 1.15f;
                bool sw = Vector3.Dot(Vector3.Cross(tb - ta, tc - ta), perp) < 0; int i0 = k.VertexCount;
                T(k, ta, tb, tc, cols[(i + phase) % cols.Length], perp);
                PulseTag(k, i0 + (sw ? 1 : 2), new Vector2(1, 1));   // so a ponta balanca (a borda de cima fica presa no fio)
            }
        }

        // ---- pulso de hype (contrato juice/arte): TEXCOORD3.x = tipo (1 bandeirinha balanca, 2 brilho de lampiao), y = peso/fase; 0 = nada
        readonly Dictionary<MeshKit, List<(int i, Vector2 p)>> pulseTags = new();
        void PulseTag(MeshKit k, int vi, Vector2 p)
        {
            if (!pulseTags.TryGetValue(k, out var l)) pulseTags[k] = l = new List<(int, Vector2)>();
            l.Add((vi, p));
        }
        Mesh BuildPulse(MeshKit k, string name)
        {
            var m = k.Build(name);
            if (pulseTags.TryGetValue(k, out var l))
            {
                var uv = new Vector2[m.vertexCount];
                foreach (var (i, p) in l) if (i < uv.Length) uv[i] = p;
                m.SetUVs(3, uv); pulseTags.Remove(k);
            }
            return m;
        }
        // ---- varal de bandeirinhas de Sao Joao (usuario: "esses varais nao parecem varais"): catenaria de verdade, cordao fino escuro,
        // bandeirinhas de papel densas (retangulo com bico recortado embaixo + alguns triangulos), tamanho/giro/cor variados.
        // uv3 = pulso de hype (ponta balanca, borda presa no cordao). twoSided: para materiais com cull (obstaculos).
        static float CatA(float L, float sag)
        {   // a de y = a*cosh(x/a) com flecha 'sag' num vao L (bissecao; f decresce com a)
            if (sag <= 1e-3f) return 1e4f;
            double lo = 0.02, hi = 1e5;
            for (int i = 0; i < 60; i++) { double m = Math.Sqrt(lo * hi); double f = m * (Math.Cosh(L / (2 * m)) - 1); if (f > sag) lo = m; else hi = m; }
            return (float)Math.Sqrt(lo * hi);
        }
        static Vector3 CatAt(Vector3 a, Vector3 b, float sag, float ca, float L, float t)
        {
            var p = Vector3.Lerp(a, b, t); float x = (t - 0.5f) * L;
            p.y -= sag - ca * (float)(Math.Cosh(x / ca) - 1); return p;
        }
        int Bunting(MeshKit k, Vector3 a, Vector3 b, float sag, uint seed, float fw = 0.42f, bool twoSided = false)
        {
            var r = new Mulberry(seed * 2654435761u + 17);
            var d = b - a; var dh = new Vector3(d.x, 0, d.z); float L = dh.magnitude; if (L < 0.3f) return 0;
            float ca = CatA(L, sag); var along = dh / L; var up = Vector3.up;
            Vector3 At(float t) => CatAt(a, b, sag, ca, L, t);
            // cordao: fita fina escura em cruz (le de baixo e de lado)
            var cordC = Color.Lerp(Col(R.@string), Color.black, 0.55f);
            // custo WebGL (lead): ~1 segmento por 0,9 u; face dupla so quando o material tem cull (o chao do cenario e Cull 0)
            int ns = Mathf.Clamp(Mathf.CeilToInt(L / 0.9f), 4, 24); var side = Vector3.Cross(up, along) * 0.018f; var vt = up * 0.018f;
            for (int i = 0; i < ns; i++)
            {
                var p0 = At(i / (float)ns); var p1 = At((i + 1) / (float)ns);
                k.Quad(p0 - side, p1 - side, p1 + side, p0 + side, cordC, twoSided);
                k.Quad(p0 - vt, p1 - vt, p1 + vt, p0 + vt, cordC, twoSided);
            }
            // bandeirinhas: cores de chita + papeis de bandeira, brilho com jitter de papel; nunca a mesma cor da vizinha
            float sp = fw * 1.1f; int nf = Mathf.Max(1, Mathf.FloorToInt((L - fw) / sp));
            float off = (L - (nf - 1) * sp) * 0.5f / L;
            int ci = (int)(seed % 7);
            for (int i = 0; i < nf; i++)
            {
                float t = off + i * sp / L; var P = At(t) - up * 0.012f;
                float w = fw * (0.88f + r.Next() * 0.24f), h = w * (1.12f + r.Next() * 0.22f), yaw = (r.Next() - 0.5f) * 0.8f;
                var right = Quaternion.AngleAxis(yaw * Mathf.Rad2Deg, up) * along; var nrm = Vector3.Cross(right, up);
                var dn = -up * h + nrm * ((r.Next() - 0.5f) * 0.16f * h);   // levemente inclinada pelo vento
                ci = (ci + 1 + (int)(r.Next() * 3)) % 12;
                Color col = ci < 7 ? Chita[ci] : Col(R.flag + (ci - 7));
                col *= 0.92f + r.Next() * 0.14f; col.a = 1;
                var TL = P - right * (w * 0.5f); var TR = P + right * (w * 0.5f);
                void Tri3(Vector3 v0, float w0, Vector3 v1, float w1, Vector3 v2, float w2)
                {
                    int i0 = k.VertexCount; k.Tri(v0, v1, v2, col);
                    PulseTag(k, i0, new Vector2(1, w0)); PulseTag(k, i0 + 1, new Vector2(1, w1)); PulseTag(k, i0 + 2, new Vector2(1, w2));
                    if (twoSided) { i0 = k.VertexCount; k.Tri(v0, v2, v1, col * 0.9f); PulseTag(k, i0, new Vector2(1, w0)); PulseTag(k, i0 + 1, new Vector2(1, w2)); PulseTag(k, i0 + 2, new Vector2(1, w1)); }
                }
                if (r.Next() < 0.72f)
                {   // bandeirinha junina: retangulo com bico (V) recortado embaixo
                    var BL = TL + dn; var BR = TR + dn; var N = P + dn * 0.62f;
                    Tri3(TL, 0, TR, 0, N, 0.62f); Tri3(TR, 0, BR, 1, N, 0.62f); Tri3(TL, 0, N, 0.62f, BL, 1);
                }
                else Tri3(TL, 0, TR, 0, P + dn * 1.05f, 1);   // triangulo
            }
            return nf;
        }

        static void PulseAll(Mesh m, Vector2 p) { var uv = new Vector2[m.vertexCount]; for (int i = 0; i < uv.Length; i++) uv[i] = p; m.SetUVs(3, uv); }

        // ------------------------------------------------------------ zonas (env.js:356-377)
        Spine sp;
        Vector2 zTun, zTel, zRamp, zRampDn, zLargo, zView;
        float zDuel, jb0;
        bool hasArena; Vector3 arenaC; const float ArenaR = 18;

        static bool InZ(Vector2 z, float tb, float pad = 0) => tb >= z.x - pad && tb <= z.y + pad;
        static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        bool IsTel(float tb) => InZ(zTel, tb);
        bool NearArena(Vector3 p, float r = ArenaR) => hasArena && new Vector2(p.x - arenaC.x, p.z - arenaC.z).magnitude < r;
        float FrontD(float tb, int sd)
        {
            float lg = SS(zLargo.x - 2, zLargo.x + 1, tb) * (1 - SS(zLargo.y - 1, zLargo.y + 2, tb));
            return RW + SW + lg * 3.5f;
        }
        float TB(double sb) => (float)map.TB(sb);

        void Zones(IList<SetPieceDef> setPieces)
        {
            SetPieceDef Sp(string id) { if (setPieces != null) foreach (var s in setPieces) if (s.id == id) return s; return null; }
            var tun = Sp("bandeirinhas"); var tel = Sp("varandas"); var lad = Sp("ladeiraSol");
            zTun = tun != null ? new Vector2(TB(tun.b0), TB(tun.b1)) : new Vector2(TB(48), TB(80));
            zTel = tel != null ? new Vector2(TB(tel.b0) + 1, TB(tel.b1) - 1) : new Vector2(TB(81), TB(95));
            zRamp = new Vector2(TB(79), TB(84.5)); zRampDn = new Vector2(TB(91), TB(96));
            zLargo = new Vector2(TB(95), TB(129)); zDuel = TB(101);
            zView = new Vector2(TB(166), lad != null ? TB(lad.b1) : TB(184));
            arenaC = tr.ArenaCenter; hasArena = true;
        }

        // ------------------------------------------------------------ montagem da rua
        void BuildKit(double sb0, double sb1, IList<SetPieceDef> setPieces)
        {
            jb0 = TB(jumpSb); camPathCache = null; camPathA = sb0 - 2; camPathB = sb1 + 2;
            sp = new Spine(tr, jb0);
            Zones(setPieces);
            float tb0 = Mathf.Max(-8, TB(sb0) - 6), tb1 = Mathf.Min(tr.TbEnd - 1, TB(sb1) + 10);
            chunkA = Mathf.Floor(tb0);
            chunks = new List<Chunk>();
            for (float a = chunkA; a < tb1; a += chunkTb)
            {
                var root = new GameObject($"Rua_tb{a:000}").transform; root.SetParent(transform, false);
                chunks.Add(new Chunk { tb0 = a, tb1 = Mathf.Min(tb1, a + chunkTb), root = root });
            }
            if (chunks.Count == 0) return;
            CollectLights(tb0, tb1);
            foreach (var c in chunks) Ribbons(c, c.tb0, c.tb1);
            Houses(tb0, tb1);
            Spectators(tb0, tb1);
            Church(tb0, tb1);
            Largo(tb0, tb1);
            LampPosts(tb0, tb1);
            Arches(tb0, tb1);
            ObstaclesKit();
            if (camClearance) CamClearance(sb0 - 2, sb1 + 2);
            BuildHorizon();
            var gm = FloorMat(); var em = FacadeMat();
            foreach (var c in chunks) Finish(c, gm, em);
        }

        void Finish(Chunk c, Material groundMat, Material envMat)
        {
            foreach (var q in c.pending) if (!q.drop) Commit(c, q);
            c.pending.Clear();
            if (c.ground.VertexCount > 0) MeshKit.Spawn("Chao", BuildPulse(c.ground, "chao"), groundMat, c.root);
            if (c.floor.v.Count > 0)
            {
                var fm = c.floor.Build("piso_" + c.root.name, out var pats);
                var go = MeshKit.Spawn("Piso", fm, PatFloorMat(pats[0]), c.root);
                var mats = new Material[pats.Count]; for (int k = 0; k < pats.Count; k++) mats[k] = PatFloorMat(pats[k]);
                go.GetComponent<MeshRenderer>().sharedMaterials = mats;
            }
            if (c.env.Count > 0)
            {
                var mesh = new Mesh { name = "cenario_" + c.root.name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(c.env.ToArray(), true, true);
                mesh.RecalculateBounds();
                LightFacades(mesh, c);
                MeshKit.Spawn("Cenario", mesh, envMat, c.root);
            }
            if (c.foliage.Count > 0)
            {
                var mesh = new Mesh { name = "coqueiros_" + c.root.name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(c.foliage.ToArray(), true, true);
                mesh.RecalculateBounds();
                MeshKit.Spawn("Coqueiros", mesh, FoliageMat(), c.root);
            }
        }

        /// <summary>Gouraud de lampiao nas fachadas a noite (env.js lightSpots): cada vertice soma a luz quente do poste mais perto
        /// (cabeca a 4,2 u, raio 6,5), sem passar do teto. De dia nao faz nada (a sombra das casas esta no piso).</summary>
        void LightFacades(Mesh mesh, Chunk c)
        {
            if (lights.Count == 0) return;
            if (c.tb1 > c.tb0) PalAt((c.tb0 + c.tb1) * 0.5f);
            var L = Light(); if (!L.moon && L.litK <= 0) return;
            var b = mesh.bounds; b.Expand(14);
            var near = new List<(Vector3 p, float r)>();
            foreach (var (lp, lr) in lights) if (b.Contains(new Vector3(lp.x, b.center.y, lp.z))) near.Add((lp + Vector3.up * (lr > 7 ? 6f : 4.2f), lr * 1.1f + 0.8f));
            if (near.Count == 0) return;
            var v = mesh.vertices; var col = new List<Color>(v.Length); mesh.GetColors(col);
            if (col.Count != v.Length) return;
            float gain = Mathf.Max(0.6f, L.litK);
            for (int i = 0; i < v.Length; i++)
            {
                float best = 0; var p = v[i];
                foreach (var (lp, lr) in near) { float q = 1 - (p - lp).magnitude / lr; if (q > best) best = q; }
                if (best <= 0) continue;
                float k = Mathf.Pow(best, 1.3f) * gain; var cc = col[i];
                col[i] = new Color(Mathf.Min(1, cc.r + (cc.r * L.lit.r * 1.1f + L.lit.r * 0.08f) * k), Mathf.Min(1, cc.g + (cc.g * L.lit.g * 1.1f + L.lit.g * 0.08f) * k), Mathf.Min(1, cc.b + (cc.b * L.lit.b * 1.1f + L.lit.b * 0.08f) * k), cc.a);
            }
            mesh.SetColors(col);
        }

        // coqueiros: cor assada pura (como o protoF), dos dois lados, sem gouraud
        Material FoliageMat() => CachedMat($"env_folha_{kit.facadeAffine:0.00}", () =>
        {
            var m = new Material(PsxMaterials.VertexLit(kit.facadeAffine, 1)) { name = "PSX_Env_Folha" };
            m.SetFloat("_Cull", 0); m.SetFloat("_Unlit", 1);
            return m;
        });

        // =====================================================================================================
        // FOLGA CONTRA O CAMINHO REAL DA CAMERA (sb 60: forma azul gigante na lente)
        // Espelho do CameraRig.Solve (chase/front/side/top/hero/orbit + blend linear ou em arco) amostrado na trilha de
        // camera dos clipes. Cada peca do kit (caixa orientada) que contem a lente, fica a menos de camR na frente dela
        // ou corta a linha camera -> Tonho e empurrada para longe da rua (casas) ou tirada (coqueiro, poste, arco...).
        // Duelo/roda/QTE ficam de fora (centro da briga so existe em jogo; o povo da roda tem nearHide).
        // MANTENHA EM SINCRONIA com Camera/CameraRig.cs (Chase, Front, Solve).
        // =====================================================================================================
        [Header("Folga da camera (caminho real)")]
        [Tooltip("Trilha de camera dos clipes. Vazio = pega do GameDirector da cena.")]
        public ClipSetSO clips;
        public bool camClearance = true;
        [Tooltip("Raio da lente (u): nada do cenario a menos disso da camera nem 2,5 u a frente dela.")]
        public float camR = 1.6f;
        [Tooltip("Raio da linha de visada camera -> Tonho.")]
        public float losR = 0.35f;

        struct CamPt { public float sb; public Vector3 pos, look, subj; }

        static Vector3 YawDir(float yaw) => new(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));
        static float Or(float v, float d) => float.IsNaN(v) ? d : v;
        static (float back, float up, float fov) PoseOf(string n) => n switch { "close" => (9.5f, 2.7f, 62f), "wide" => (14f, 5.2f, 57f), _ => (11.5f, 3.6f, 60f) };

        Vector3 Subj(float tb) => tr.Sample(tb).pos + Vector3.up * 1.1f;

        /// <summary>Posicoes possiveis da camera para uma chave (o chase devolve o envelope da mola entre a pose anterior e a atual).</summary>
        void CamSolve(CameraKey key, double sb, float tb, List<(Vector3 pos, Vector3 look)> o)
        {
            var S = Subj(tb); var f = tr.Sample(tb);
            float swayK(float deg, float beats) => deg != 0 ? deg * Mathf.Deg2Rad * Mathf.Cos(2 * Mathf.PI * (float)(sb - key.b) / Mathf.Max(1, beats)) : 0;
            switch (key.mode)
            {
                case "front":
                    {
                        float dist = Or(key.dist, 8.5f), h = Or(key.h, 1), sway = swayK(key.swayDeg, key.swayBeats), bob = key.bob != 0 ? key.bob * Mathf.Abs(Mathf.Sin(Mathf.PI * (float)sb)) : 0;
                        var a = tr.Sample(tb + dist / 4);
                        o.Add((a.pos + a.side * (Mathf.Sin(sway) * dist) + Vector3.up * (h + bob), S - a.tangent * 2));
                        break;
                    }
                case "side": { float d = key.dir == 0 ? 1 : key.dir; o.Add((S + f.side * d * Or(key.dist, 8) + f.tangent * key.lead + Vector3.up * Or(key.h, 1.5f), S + f.tangent * key.lead)); break; }
                case "top": o.Add((S - f.tangent * 1.5f + Vector3.up * Or(key.h, 20), S + f.tangent * 2)); break;
                case "hero":
                    {
                        var P = f.pos; float k = Mathf.Clamp01((float)((sb - key.b) / Math.Max(1, (double.IsNaN(key.bEnd) ? key.b + 8 : key.bEnd) - key.b)));
                        float yaw = Mathf.Atan2(-f.tangent.z, f.tangent.x) + Or(key.yaw, 0), d = Or(key.dist, 6) + Mathf.Lerp(key.dolly0, key.dolly1, k);
                        o.Add((P + YawDir(yaw) * d + Vector3.up * (Or(key.h, 0.5f) + 0.12f), P + Vector3.up * Or(key.look, 1.2f)));
                        break;
                    }
                case "orbit":
                    {
                        var P = f.pos; float k = Mathf.Clamp01((float)(sb - key.b) / 2);
                        float yaw = Mathf.Atan2(-f.tangent.z, f.tangent.x) + (key.yawRate != 0 ? key.yawRate * (float)(sb - key.b) : (float.IsNaN(key.yaw2) ? Or(key.yaw, 0) : Mathf.Lerp(Or(key.yaw, 0), key.yaw2, k)));
                        o.Add((P + YawDir(yaw) * Or(key.dist, 8) + Vector3.up * Or(key.h, 1.5f), P + Vector3.up * Or(key.look, 1)));
                        break;
                    }
                case "duel": case "ring": case "qte": case "ride": break;
                default:
                    {
                        var poses = key.poses != null && key.poses.Length > 0 ? key.poses : new[] { "default" };
                        int idx = (int)Math.Floor(Math.Max(0, sb - key.b) / 4 + 1e-6);
                        var P1 = PoseOf(poses[idx % poses.Length]); var P0 = PoseOf(poses[Mathf.Max(0, idx - 1) % poses.Length]);
                        float sway = swayK(key.swayDeg, key.swayBeats);
                        foreach (float u in new[] { 0f, 0.5f, 1f })
                        {
                            float back = Mathf.Lerp(P0.back, P1.back, u), up = Mathf.Lerp(P0.up, P1.up, u);
                            if (!float.IsNaN(key.craneB0) && sb >= key.craneB0) { float n = Mathf.Min((float)(sb - key.craneB0) / 2, (key.craneB1 - key.craneB0) / 2); up += key.craneStep * back * (Mathf.Floor(n) + LBMath.Smooth((n % 1) * 4)); }
                            var a = tr.Sample(tb - back / 4); var b = tr.Sample(tb + 3);
                            o.Add((a.pos + a.side * (Mathf.Sin(sway) * back) + Vector3.up * up, b.pos + Vector3.up * 0.8f));
                        }
                        break;
                    }
            }
        }

        List<CamPt> CamPath(double sb0, double sb1)
        {
            var path = new List<CamPt>();
            if (!clips) { var gd = FindAnyObjectByType<GameDirector>(); if (gd) clips = gd.clips; }
            var A = new List<(Vector3 pos, Vector3 look)>(); var B = new List<(Vector3 pos, Vector3 look)>();
            for (double sb = Math.Max(-4, sb0); sb <= sb1; sb += 0.125)
            {
                float tb = (float)map.TB(sb); if (tb < 0 || tb > tr.TbEnd) continue;
                var r = clips ? clips.CamAt(sb) : (null, null, 1f);
                var key = r.key ?? new CameraKey { mode = "chase", b = 0 };
                float rk = r.k;   // CameraRig REV_CAMERA 3: mesmo modo sem blend -> blend implicito de 2 batidas; modo diferente -> corte
                if (r.key != null && r.prev != null && !key.cut && key.blend <= 0) rk = r.prev.mode == key.mode ? Mathf.Clamp01((float)((sb - key.b) / 2.0)) : 1f;
                A.Clear(); CamSolve(key, sb, tb, A);
                if (A.Count == 0) continue;
                var S = Subj(tb);
                if (r.prev != null && rk < 1)
                {
                    B.Clear(); CamSolve(r.prev, sb, tb, B);
                    if (B.Count > 0)
                    {
                        float kk = LBMath.Smoother(rk);
                        var a0 = B[B.Count - 1]; var a1 = A[A.Count - 1]; Vector3 pos;
                        if (key.via == "arc")
                        {   // CameraRig: arco alto em volta do Tonho
                            var f = tr.Sample(tb);
                            float YawOf(Vector3 p) { var d = p - S; return Mathf.Atan2(Vector3.Dot(d, f.side), -Vector3.Dot(d, f.tangent)); }
                            float ElOf(Vector3 p) { var d = p - S; return Mathf.Atan2(d.y, new Vector2(Vector3.Dot(d, f.side), Vector3.Dot(d, f.tangent)).magnitude); }
                            float y0 = YawOf(a0.pos), y1 = YawOf(a1.pos); int side = key.side == 0 ? 1 : key.side;
                            if (side > 0 && y0 < y1) y0 += 2 * Mathf.PI; if (side < 0 && y0 > y1) y0 -= 2 * Mathf.PI;
                            float bump = Mathf.Sin(Mathf.PI * kk);   // REV_CAMERA 13: sobe mais e fecha o raio no meio do arco
                            float yaw = Mathf.Lerp(y0, y1, kk), el = Mathf.Lerp(ElOf(a0.pos), ElOf(a1.pos), kk) + bump * 0.75f;
                            float rr = Mathf.Lerp((a0.pos - S).magnitude, (a1.pos - S).magnitude, kk) * (1 - 0.35f * bump);
                            pos = S + f.tangent * (-Mathf.Cos(yaw) * Mathf.Cos(el) * rr) + f.side * (Mathf.Sin(yaw) * Mathf.Cos(el) * rr) + Vector3.up * (Mathf.Sin(el) * rr);
                        }
                        else pos = Vector3.Lerp(a0.pos, a1.pos, kk);
                        path.Add(new CamPt { sb = (float)sb, pos = pos, look = Vector3.Lerp(a0.look, a1.look, kk), subj = S });
                        continue;
                    }
                }
                foreach (var (pos, look) in A) path.Add(new CamPt { sb = (float)sb, pos = pos, look = look, subj = S });
            }
            return path;
        }

        /// <summary>Tira/empurra as pecas pendentes que entram na lente ou na visada. Devolve quantas mexeu.</summary>
        void CamClearance(double sb0, double sb1)
        {
            var path = camPathCache ??= CamPath(sb0, sb1);
            if (path.Count == 0) { Debug.LogWarning("[Folga] sem caminho de camera (sem ClipSetSO?): folga so pela pista"); return; }
            // pontos de teste: lente (esfera camR) + 2,5 u a frente (cone curto) + visada ate 1,2 u antes do Tonho (losR)
            var pts = new List<(Vector3 p, float r, int cam)>();
            for (int i = 0; i < path.Count; i++)
            {
                var c = path[i]; var fwd = (c.look - c.pos).normalized;
                pts.Add((c.pos, camR, i));
                for (float d = 0.6f; d <= 2.5f; d += 0.6f) pts.Add((c.pos + fwd * d, camR * (0.7f + 0.25f * d), i));
                var toS = c.subj - c.pos; float L = toS.magnitude - 1.2f; toS.Normalize();
                for (float d = 3f; d < L; d += 0.6f) pts.Add((c.pos + toS * d, losR, i));
            }
            const float G = 4f;
            var grid = new Dictionary<long, List<int>>();
            long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
            for (int i = 0; i < pts.Count; i++)
            {
                var p = pts[i].p; long k = Key(Mathf.FloorToInt(p.x / G), Mathf.FloorToInt(p.z / G));
                if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>(); l.Add(i);
            }
            int dropped = 0, pushed = 0; var log = new System.Text.StringBuilder();
            int Hit(Placed q, out float sbHit)
            {
                sbHit = 0; var e = q.e; var inv = q.m.inverse;
                Vector3 sc = new(q.m.GetColumn(0).magnitude, q.m.GetColumn(1).magnitude, q.m.GetColumn(2).magnitude);
                // caixa no mundo (para a grade)
                var wb = new Bounds(q.m.MultiplyPoint3x4((e.boundsMin + e.boundsMax) * 0.5f), Vector3.zero);
                for (int i = 0; i < 8; i++) wb.Encapsulate(q.m.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? e.boundsMin.x : e.boundsMax.x, (i & 2) == 0 ? e.boundsMin.y : e.boundsMax.y, (i & 4) == 0 ? e.boundsMin.z : e.boundsMax.z)));
                wb.Expand(camR * 2.2f);
                int x0 = Mathf.FloorToInt(wb.min.x / G), x1 = Mathf.FloorToInt(wb.max.x / G), z0 = Mathf.FloorToInt(wb.min.z / G), z1 = Mathf.FloorToInt(wb.max.z / G);
                for (int gx = x0; gx <= x1; gx++)
                    for (int gz = z0; gz <= z1; gz++)
                    {
                        if (!grid.TryGetValue(Key(gx, gz), out var l)) continue;
                        foreach (int i in l)
                        {
                            var (p, r, ci) = pts[i];
                            if (!wb.Contains(p)) continue;
                            var lp = inv.MultiplyPoint3x4(p);
                            float rx = r / Mathf.Max(0.05f, sc.x), ry = r / Mathf.Max(0.05f, sc.y), rz = r / Mathf.Max(0.05f, sc.z);
                            if (lp.x > e.boundsMin.x - rx && lp.x < e.boundsMax.x + rx && lp.y > e.boundsMin.y - ry && lp.y < e.boundsMax.y + ry && lp.z > e.boundsMin.z - rz && lp.z < e.boundsMax.z + rz)
                            { sbHit = path[ci].sb; return i; }
                        }
                    }
                return -1;
            }
            foreach (var ch in chunks)
                foreach (var q in ch.pending)
                {
                    // arcos/cordoes/fitas sao vazados: a camera passa por baixo (a regra da lente cuida deles); a caixa nao serve
                    if (q.e.id.StartsWith("arco_") || q.e.id.StartsWith("cordao") || q.e.id.StartsWith("bandeirinhas") || q.e.id == "lanterna_papel") continue;
                    if (Hit(q, out float sbHit) < 0) continue;
                    string what = $"{q.e.id}@sb{sbHit:0.0}";
                    bool ok = false;
                    if (q.push.sqrMagnitude > 1e-4f)
                    {
                        var m0 = q.m; var dir = q.push.normalized;
                        for (float d = 0.75f; d <= 3.01f && !ok; d += 0.75f)
                        {
                            q.m = Matrix4x4.Translate(dir * d) * m0;
                            if (Hit(q, out _) < 0) { ok = true; pushed++; log.Append(what).Append(" +").Append(d.ToString("0.0")).Append("u; "); }
                        }
                        if (!ok) q.m = m0;
                    }
                    if (!ok) { q.drop = true; dropped++; log.Append(what).Append(" X; "); }
                }
            Debug.Log($"[Folga] caminho da camera: {path.Count} poses, sb {sb0:0}-{sb1:0}; {dropped} pecas tiradas, {pushed} empurradas. {log}");
        }

        // ---- folga do corredor da camera: a camera segue a pista REAL (nao a espinha suavizada)
        // devolve o menor avanco da pista real a frente de uma fachada (p, olhando para 'facing'), na faixa [tbc-4, tbc+1.5]
        float FrontClear(Vector3 p, Vector3 facing, float halfW, float tbc)
        {
            facing.y = 0; facing.Normalize(); var along = Vector3.Cross(Vector3.up, facing);
            float best = 1e9f;
            for (float tb = tbc - 4f; tb <= tbc + 1.5f; tb += 0.25f)
            {
                if (tb < 0 || tb > tr.TbEnd) continue;
                var q = tr.Sample(tb).pos - p; q.y = 0;
                if (Mathf.Abs(Vector3.Dot(q, along)) > halfW + 3f) continue;
                best = Mathf.Min(best, Vector3.Dot(q, facing));
            }
            return best;
        }
        const float CamClear = TrackSampler.HW + 2.5f;   // pista real -> fachada

        // distancia horizontal ate a pista real mais proxima + direcao para longe dela
        (float d, Vector3 away) TrackGap(Vector3 p)
        {
            float best = 1e9f, bt = 0;
            for (float tb = 0; tb <= tr.TbEnd; tb += 1f) { var q = tr.Sample(tb).pos - p; q.y = 0; float m = q.sqrMagnitude; if (m < best) { best = m; bt = tb; } }
            Vector3 dir = Vector3.forward; best = 1e9f;
            for (float tb = Mathf.Max(0, bt - 1.5f); tb <= Mathf.Min(tr.TbEnd, bt + 1.5f); tb += 0.1f)
            { var q = p - tr.Sample(tb).pos; q.y = 0; float m = q.sqrMagnitude; if (m < best) { best = m; dir = q; } }
            return (Mathf.Sqrt(best), dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward);
        }

        // rua, calcadas, quintais, telhados (env.js:386-459)
        // paralelepipedo em 4 tons (env.js patTex 1): fiadas de ~0,5 u ao longo da rua, pedras de ~1,1 u desencontradas
        void Paving(MeshKit B, SF a, SF b, float hw)
        {
            var c0 = Col(R.road); var cJ = Col(R.roadJ);
            Color[] tones = { c0, Color.Lerp(c0, cJ, 0.32f), Color.Lerp(c0, cJ, 0.62f), Color.Lerp(c0, Color.white, 0.07f) };
            const int rows = 2; const float sw = 1.1f;
            for (int r = 0; r < rows; r++)
            {
                float f0 = r / (float)rows, f1 = (r + 1) / (float)rows;
                int ri = Mathf.FloorToInt(a.tb * 4) * rows + r;   // fiada global (estavel entre trechos)
                float off = (ri & 1) != 0 ? sw * 0.5f : 0;
                Vector3 W(float f, float x) { var p = Vector3.Lerp(a.pos, b.pos, f); var sd = Vector3.Lerp(a.side, b.side, f).normalized; return new Vector3(p.x + sd.x * x, Mathf.Lerp(a.g, b.g, f), p.z + sd.z * x); }
                float x0 = -hw;
                int ci = 0;
                while (x0 < hw - 1e-3f)
                {
                    float x1 = ci == 0 ? -hw + sw - off : x0 + sw; if (x1 <= x0 + 0.05f) x1 = x0 + sw; x1 = Mathf.Min(hw, x1);
                    uint h = (uint)(ri * 73856093) ^ (uint)((ci + Mathf.RoundToInt(off * 10)) * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                    var c = tones[h % 4];
                    B.QuadToward(W(f0, x0), W(f0, x1), W(f1, x1), W(f1, x0), c, Vector3.up);
                    x0 = x1; ci++;
                }
            }
        }

        void Ribbons(Chunk ch, float c0, float c1)
        {
            var B = ch.ground;
            var S = new List<SF>();
            int cnt = Mathf.FloorToInt((c1 - c0) / DT + 1e-4f);
            for (int i = 0; i <= cnt; i++)
            {
                float tb = c0 + i * DT;
                if (Mathf.Abs(tb - Mathf.Round(tb)) < 1e-4f) { S.Add(new SF { tb = tb, j = true }); S.Add(new SF { tb = tb + 0.07f }); }
                else S.Add(new SF { tb = tb });
            }
            if (jb0 > c0 && jb0 < c1) { S.Add(new SF { tb = jb0 - 1e-4f }); S.Add(new SF { tb = jb0, cliff = true }); }
            S.Sort((x, y) => x.tb.CompareTo(y.tb));
            var pts = new List<SF>(S.Count);
            foreach (var s in S) { var o = sp.At(Mathf.Min(s.tb, c1)); o.tb = s.tb; o.j = s.j; o.cliff = s.cliff; if (s.cliff) { o.g = 0; o.pos.y = 0; } pts.Add(o); }
            Vector3 P(SF s, float d, float y) => new(s.pos.x + s.side.x * d, s.g + y, s.pos.z + s.side.z * d);
            Vector3 PA(SF s, float d, float y) => new(s.pos.x + s.side.x * d, y, s.pos.z + s.side.z * d);   // altura absoluta
            var up = Vector3.up;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                var a = pts[i]; var b = pts[i + 1];
                if (b.tb - a.tb < 1e-5f) continue;
                PalAt(a.tb);
                if (b.cliff)
                {   // muro de arrimo do mirante
                    float wd = RW + SW + 6;
                    Q(B, P(a, -wd, 0), P(a, wd, 0), P(b, wd, 0), P(b, -wd, 0), R.stone, up);
                    for (int k = 0; k < 6; k++)
                    {
                        float y0 = b.g + k * (a.g - b.g) / 6, y1 = b.g + (k + 1) * (a.g - b.g) / 6;
                        Q(B, PA(a, -wd, y0), PA(a, wd, y0), PA(a, wd, y1), PA(a, -wd, y1), k % 2 == 1 ? R.stone : R.stoneS, a.tan);
                    }
                    continue;
                }
                if (NearArena(a.pos, 16.5f) && NearArena(b.pos, 16.5f)) continue;
                bool tel = IsTel(a.tb), joint = a.j;
                int rr = tel ? (joint ? R.lajeS : (Mathf.FloorToInt(a.tb / 2) % 2 != 0 ? R.laje : R.curb)) : (joint ? R.roadJ : R.road);
                float hwR = tel ? 4.4f : RW - 0.5f;
                // rua: paralelepipedo pintado (padrao 1) / laje (padrao 4), 8 colunas para a luz de vertice
                if (tel) FloorQ(ch, a, b, -hwR, hwR, 0, 4, R.laje, 6);
                else FloorQ(ch, a, b, -hwR, hwR, 0, 1, R.road, 8);
                foreach (int sd in new[] { -1, 1 })
                {
                    float g0 = sd * RW, g1 = sd * (RW - 0.5f);
                    var outV = a.side * sd;
                    bool view = sd > 0 && InZ(zView, a.tb);
                    if (tel)
                    {   // laje + agua de telhado em fiadas ate a parede que desce ao mar de telhados
                        float e0 = sd * 4.4f, e1 = sd * 4.7f;
                        foreach (var x in new[] { 1.1f, 2.2f, 3.3f }) Q(B, P(a, sd * x - 0.04f, 0.006f), P(a, sd * x + 0.04f, 0.006f), P(b, sd * x + 0.04f, 0.006f), P(b, sd * x - 0.04f, 0.006f), R.lajeS, up);
                        if (sd > 0) Q(B, P(a, -0.04f, 0.006f), P(a, 0.04f, 0.006f), P(b, 0.04f, 0.006f), P(b, -0.04f, 0.006f), R.lajeS, up);
                        int kk = Mathf.RoundToInt(a.tb * 4);
                        if (kk % 12 == (sd > 0 ? 0 : 6) && !InZ(zRamp, a.tb, 1) && !InZ(zRampDn, a.tb, 1))
                        {   // caixa d'agua ou antena fora do corredor
                            var F = Frame(P(a, sd * 5.9f, -0.75f), -outV);
                            if ((kk / 6) % 4 < 2) { BoxF(B, F, -0.55f, 0.55f, 0, 0.85f, -0.5f, 0.5f, f: R.tank, b: R.tankS, l: R.tankS, r: R.tankS, t: R.tankS); BoxF(B, F, -0.6f, 0.6f, 0.85f, 0.95f, -0.55f, 0.55f, f: R.tankS, t: R.tank, l: R.tankS, r: R.tankS); }
                            else { BoxF(B, F, -0.03f, 0.03f, 0, 2.2f, -0.03f, 0.03f, f: R.metal, l: R.metal, r: R.metal, b: R.metal); foreach (var yy in new[] { 1.5f, 1.9f }) BoxF(B, F, -0.5f, 0.5f, yy, yy + 0.04f, -0.02f, 0.02f, f: R.metal, t: R.metal, bo: R.metal); }
                        }
                        Q(B, P(a, e0, 0), P(b, e0, 0), P(b, e0, 0.14f), P(a, e0, 0.14f), R.trimS, -outV);
                        Q(B, P(a, e0, 0.14f), P(b, e0, 0.14f), P(b, e1, 0.14f), P(a, e1, 0.14f), R.trim, up);
                        for (int k = 0; k < 4; k++) { float d0 = 4.7f + k * 0.5f, d1 = d0 + 0.5f, y0 = 0.1f - k * 0.3f, y1 = y0 - 0.3f; Q(B, P(a, sd * d0, y0), P(b, sd * d0, y0), P(b, sd * d1, y1), P(a, sd * d1, y1), k % 2 == 1 ? R.roofS : R.roof, up); }
                        Q(B, P(a, sd * 6.7f, -1.1f), P(b, sd * 6.7f, -1.1f), P(b, sd * 6.7f, -1.3f), P(a, sd * 6.7f, -1.3f), R.roofE, outV);
                        Q(B, P(a, sd * 6.6f, -1.3f), P(b, sd * 6.6f, -1.3f), P(b, sd * 6.6f, -3.2f), P(a, sd * 6.6f, -3.2f), R.wallS + 1, outV);
                        Q(B, P(a, sd * 6.6f, -3.0f), P(b, sd * 6.6f, -3.0f), P(b, sd * (RW + 40), -3.0f), P(a, sd * (RW + 40), -3.0f), R.groundS, up);
                        continue;
                    }
                    FloorQ(ch, a, b, g1, g0, 0, 0, R.gutter, 1);
                    Q(B, P(a, g0, 0), P(b, g0, 0), P(b, g0, 0.16f), P(a, g0, 0.16f), R.curb, -outV);   // meio-fio virado para a rua
                    float fa = FrontD(a.tb, sd), fb = FrontD(b.tb, sd);
                    int wr = joint && Mathf.RoundToInt(a.tb) % 2 == 0 ? R.walkJ : R.walk;
                    FloorQ(ch, a, b, g0, sd * fa, g0, sd * fb, 0.16f, InZ(zLargo, a.tb) && kit.Pattern(2) ? 2 : 0, wr, 2);   // largo: calcada de pedra portuguesa
                    if (view)
                    {   // mirante: mureta e barranco ate a lagoa
                        float m0 = sd * (RW + SW - 0.1f), m1 = sd * (RW + SW + 0.25f);
                        Q(B, P(a, m0, 0.16f), P(b, m0, 0.16f), P(b, m0, 0.52f), P(a, m0, 0.52f), R.trimS, -outV);
                        Q(B, P(a, m0, 0.52f), P(b, m0, 0.52f), P(b, m1, 0.52f), P(a, m1, 0.52f), R.trim, up);
                        Q(B, P(a, m1, 0.52f), P(b, m1, 0.52f), P(b, m1, -2), P(a, m1, -2), R.stoneS, outV);
                        Q(B, P(a, m1, -2), P(b, m1, -2), P(b, sd * (RW + SW + 16), -7.5f), P(a, sd * (RW + SW + 16), -7.5f), R.leafS, up);
                        continue;
                    }
                    Q(B, P(a, sd * fa, 0.12f), P(b, sd * fb, 0.12f), P(b, sd * (fb + 16), 0), P(a, sd * (fa + 16), 0), InZ(zLargo, a.tb) ? R.walkJ : R.ground, up);   // quintais
                    Q(B, P(a, sd * (fa + 16), -0.02f), P(b, sd * (fb + 16), -0.02f), PA(b, sd * (fb + 40), -0.6f), PA(a, sd * (fa + 40), -0.6f), R.groundS, up);   // terreno alem
                    if (a.g > 0.05f) Q(B, P(a, sd * (fa + 16), 0), P(b, sd * (fb + 16), 0), PA(b, sd * (fb + 16), -0.5f), PA(a, sd * (fa + 16), -0.5f), R.stoneS, outV);   // arrimo
                }
            }
        }

        // casario pelo COMPRIMENTO da linha das fachadas (env.js:462-479)
        sealed class HouseSlot { public float tb, w, g, gMax; public Vector3 p, inward; public int sd, idx; public bool flat; public Mulberry rnd; public EnvKitSO.Entry e; }

        static readonly string[] HouseMix = { "casa_porta", "casa_meia", "casa_meia", "casa_sobrado", "casa_orn", "casa_porta", "casa_azulejo", "sobrado3", "casa_azulejo", "casa_esquina", "casa_laje", "casa_esquina_esq", "casa_orn" };   // env.js:233 + pecas novas (unity-assets)
        EnvKitSO.Entry AnyHouse() => kit.Get("casa_porta") ?? kit.Get("casa_meia") ?? kit.Get("casa_orn") ?? kit.Get("casa_sobrado") ?? kit.Get("casa_laje");
        EnvKitSO.Entry House(string id) { var e = kit.Get(id); return e != null && e.weight > 0 ? e : AnyHouse(); }

        void PlaceSide(int sd, float tbA, float tbB, Action<HouseSlot> put)
        {
            var Qs = new List<(float tb, SF s, float d, Vector3 p)>();
            int cnt = Mathf.FloorToInt((tbB - tbA) / DT + 1e-4f);
            for (int i = 0; i <= cnt; i++) { float tb = tbA + i * DT; var s = sp.At(tb); float d = FrontD(tb, sd); var p = s.pos + s.side * (sd * d); p.y = s.g; Qs.Add((tb, s, d, p)); }
            if (Qs.Count < 2) return;
            var Lc = new float[Qs.Count];
            for (int i = 1; i < Qs.Count; i++) { var dd = Qs[i].p - Qs[i - 1].p; dd.y = 0; Lc[i] = Lc[i - 1] + dd.magnitude; }
            (int lo, int hi, float k) At(float len)
            {
                int lo = 0, hi = Qs.Count - 1;
                while (hi - lo > 1) { int m = (lo + hi) >> 1; if (Lc[m] < len) lo = m; else hi = m; }
                return (lo, hi, (len - Lc[lo]) / Mathf.Max(1e-6f, Lc[hi] - Lc[lo]));
            }
            float cur = 0, total = Lc[Lc.Length - 1]; int idx = 0;
            var rnd = new Mulberry(unchecked((uint)(1000 + sd * 77 + Mathf.RoundToInt(tbA * 10))));
            EnvKitSO.Entry last = null, last2 = null;
            while (cur < total - 3)
            {
                int pick = Mathf.Min(HouseMix.Length - 1, (int)(rnd.Next() * HouseMix.Length));
                var e = House(HouseMix[pick]);
                for (int t = 1; t < HouseMix.Length && (e == last || e == last2); t++) e = House(HouseMix[(pick + t) % HouseMix.Length]);   // a rua nao repete: nunca a mesma casa nas 2 anteriores
                last2 = last; last = e;
                float w = e.width * Mathf.Lerp(kit.houseWidthScale.x, kit.houseWidthScale.y, rnd.Next());
                var mid = At(cur + w / 2); var a0 = At(cur); var a1 = At(cur + w);
                var q = Qs[mid.lo]; var q2 = Qs[mid.hi];
                var side = Vector3.Lerp(q.s.side, q2.s.side, mid.k).normalized;
                float g0 = Qs[a0.lo].s.g, g1 = Qs[a1.hi].s.g;
                put(new HouseSlot
                {
                    tb = Mathf.Lerp(q.tb, q2.tb, mid.k), p = Vector3.Lerp(q.p, q2.p, mid.k), inward = side * -sd, sd = sd, w = w,
                    g = Mathf.Min(g0, Mathf.Min(g1, q.s.g)), gMax = Mathf.Max(g0, Mathf.Max(g1, q.s.g)),
                    flat = Mathf.Abs(Qs[a1.hi].d - Qs[a0.lo].d) < 0.05f, idx = idx++, rnd = rnd, e = e,
                });
                cur += w;
            }
        }

        Matrix4x4 HouseM(EnvKitSO.Entry e, Vector3 p, Vector3 inward, float w, float sy = 1) =>
            Matrix4x4.TRS(p, Quaternion.LookRotation(inward, Vector3.up) * Quaternion.Euler(0, e.yawOffset, 0), new Vector3(w / Mathf.Max(0.1f, e.width), sy, 1));

        // coqueiro: o .glb ja vem inclinado; gira para a inclinacao apontar para 'lean' (env.js:283)
        void Palm(Chunk ch, Vector3 pos, float h, Vector3 lean)
        {
            var e = kit.Get("coqueiro"); if (e == null) return;
            var loc = (e.boundsMin + e.boundsMax) * 0.5f; loc.y = 0;
            lean.y = 0;
            var rot = loc.sqrMagnitude > 0.01f && lean.sqrMagnitude > 1e-4f ? Quaternion.FromToRotation(loc.normalized, lean.normalized) : Quaternion.identity;
            float s = h / Mathf.Max(1, e.height - 0.5f);
            {   // corredor da camera (pista REAL): copa de ~3,2 u nao pode entrar na rua; inclina para longe ou nao planta
                var (d, away) = TrackGap(pos);
                if (d < TrackSampler.HW + 2.2f) return;
                var crown = pos + rot * loc * s; var (dc, _) = TrackGap(crown);
                if (dc < TrackSampler.HW + 2.5f + 3.2f && loc.sqrMagnitude > 0.01f)
                {
                    rot = Quaternion.FromToRotation(loc.normalized, away);
                    crown = pos + rot * loc * s; (dc, _) = TrackGap(crown);
                    if (dc < TrackSampler.HW + 2.5f + 2.4f) return;
                }
            }
            Put(ch, e, Matrix4x4.TRS(pos, rot, Vector3.one * s), foliage: true);   // folhas finas: material sem luz (senao viram aranha preta pelo verso)
        }
        static Vector3 RandDir(Mulberry r) { float a = r.Next() * Mathf.PI * 2; return new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); }

        void Houses(float tb0, float tb1)
        {
            float churchTb = zDuel + 7;
            foreach (int sd0 in new[] { -1, 1 })
            {
                int since = 0, lastW = -1;
                int WallOf(HouseSlot h) { int w = (int)(h.rnd.Next() * 6); if (w == lastW) w = (w + 1 + h.idx % 5) % 6; lastW = w; return w; }   // cor da cal nunca igual a vizinha
                PlaceSide(sd0, tb0 + 0.5f, tb1 - 0.5f, h =>
                {
                    var ch = ChunkOf(h.tb); PalAt(h.tb);
                    if (NearArena(h.p, ArenaR + 4)) return;
                    if (h.tb > jb0 - 0.5f) return;
                    if (InZ(zRamp, h.tb) || InZ(zRampDn, h.tb)) return;
                    var pg = h.p; pg.y = h.g;
                    if (!h.flat)
                    {   // transicao do largo: coqueiro no lugar da casa
                        if (h.idx % 2 == 0) Palm(ch, pg - h.inward * 1.5f, 6 + h.rnd.Next() * 2, RandDir(h.rnd));
                        return;
                    }
                    if (h.sd > 0 && InZ(zView, h.tb))
                    {   // mirante: so coqueiros alem da mureta
                        if (h.idx % 3 == 0) Palm(ch, pg - h.inward * 3 + Vector3.down * 2.5f, 7 + h.rnd.Next() * 2, -h.inward);
                        return;
                    }
                    if (IsTel(h.tb))
                    {   // mar de telhados: 3 fileiras com as cumeeiras na altura da laje
                        var F0 = Frame(h.p, h.inward);
                        for (int row = 0; row < 3; row++)
                        {
                            var o = L(F0, (h.rnd.Next() - 0.5f) * 0.8f, 0, -(0.3f + row * 5.4f)); o.y = h.g - 2.7f + h.rnd.Next() * 0.5f + row * 0.45f;
                            bool tank = h.rnd.Next() < 0.4f;
                            var e = tank && kit.Get("casa_laje") != null ? kit.Get("casa_laje") : House(h.rnd.Next() < 0.75f ? "casa_meia" : "casa_porta");
                            Put(ch, e, HouseM(e, o, h.inward, h.w), wall: (int)(h.rnd.Next() * 6), push: -h.inward);
                            var F = Frame(o, h.inward);
                            BoxF(ch.ground, F, -h.w / 2, h.w / 2, -1.5f, 0, -e.depth, 0, f: R.@base, l: R.baseS, r: R.baseS);   // embasamento
                        }
                        return;
                    }
                    if (h.sd > 0 && InZ(zLargo, h.tb, 2))
                    {   // lado da camera do duelo: so coqueiros
                        if (h.idx % 2 == 0) Palm(ch, pg + h.inward * 2.2f + Vector3.up * 0.16f, 6.5f + h.rnd.Next() * 2, RandDir(h.rnd));
                        return;
                    }
                    if (h.sd < 0 && Mathf.Abs(h.tb - churchTb) < churchGapTb) return;   // a igreja fica livre (desvio do protoF)
                    since++;
                    if (since > 4 + (h.idx % 4) && h.rnd.Next() < 0.5f && FrontClear(pg, h.inward, h.w * 0.5f, h.tb) >= CamClear)
                    {   // beco com muro e coqueiro
                        since = 0; var F = Frame(pg, h.inward); int wi = h.idx % 6;
                        BoxF(ch.ground, F, -h.w / 2, h.w / 2, -1, 1.7f, -0.25f, 0, f: R.wall + wi, t: R.trim, l: R.wallS + wi, r: R.wallS + wi, b: R.wallS + wi);
                        BoxF(ch.ground, F, -0.7f, 0.7f, 0, 1.55f, -0.1f, 0.03f, f: R.wood);
                        Palm(ch, L(F, (h.rnd.Next() - 0.5f) * 1.5f, 0, -2.2f), 6.5f + h.rnd.Next() * 2.5f, RandDir(h.rnd));
                        return;
                    }
                    {   // folga: a pista real (camera de perseguicao) nao pode chegar a menos de HW+2,5 da fachada
                        float fc = FrontClear(pg, h.inward, h.w * 0.5f, h.tb);
                        if (fc < CamClear) { float push = CamClear - fc; if (push > 5f) return; pg -= h.inward * push; }
                    }
                    var house = Put(ch, h.e, HouseM(h.e, pg, h.inward, h.w), wall: WallOf(h), push: -h.inward, tb: h.tb);
                    if (house != null) house.lit = (h.idx * 7 + (h.sd > 0 ? 3 : 0)) % 5 < 2;   // a noite, 2 em cada 5 casas com porta e janela acesas
                    if (h.rnd.Next() < 0.55f)
                    {   // fileira de tras: telhados mais altos, em sombra (profundidade)
                        var bk = House("casa_meia");
                        var Fh = Frame(pg, h.inward);
                        var o = L(Fh, (h.rnd.Next() - 0.5f) * 1.2f, 0, -h.e.depth - 1.5f);
                        float top = h.e.height + 0.8f + h.rnd.Next() * 2.2f;
                        Put(ch, bk, HouseM(bk, o, h.inward, h.w, top / Mathf.Max(1, bk.height)), wall: h.idx % 6, dark: true, push: -h.inward);
                    }
                });
            }
        }

        [Header("Povo na calcada (cortejo e tunel)")]
        [Tooltip("Uma fileira de cada lado, como no protoF. Maximo de pessoas no total (custo: cada uma e um ActorRig).")]
        public int sidewalkMax = 110;
        public float sidewalkSpacing = 3.4f;

        // povo assistindo na calcada (protoF: fileira de cada lado no cortejo e no tunel), de frente para a rua
        void Spectators(float tb0, float tb1)
        {
            SpectatorRange(Mathf.Max(tb0, TB(16)), Mathf.Min(tb1, zTun.y), sidewalkMax, 5151);
            // ladeira do CORRE, MATEUS / mirante: povo e barracas nas calcadas (pedido do lead; ate o salto do mirante)
            float la = Mathf.Max(tb0, TB(130)), lb = Mathf.Min(tb1, jb0 - 1.5f);
            SpectatorRange(la, lb, sidewalkMax / 2, 6262);
            Stalls(la, lb);
        }

        void SpectatorRange(float a, float b, int max, uint seed)
        {
            var povo = kit.Get("povo"); if (max <= 0 || b <= a) return;
            int sidewalkMax = max;
            float len = (b - a) * TrackSampler.UnitsPerTb * 2;
            float stepTb = Mathf.Max(sidewalkSpacing, len / sidewalkMax) / TrackSampler.UnitsPerTb;
            var r = new Mulberry(seed); int n = 0;
            var byChunk = new Dictionary<Chunk, List<ActorRig>>();
            foreach (int sd in new[] { -1, 1 })
                for (float tb = a + (sd > 0 ? stepTb * 0.5f : 0); tb < b && n < sidewalkMax; tb += stepTb * (0.8f + r.Next() * 0.4f))
                {
                    if (IsTel(tb) || InZ(zRamp, tb, 1) || InZ(zLargo, tb, 2)) continue;
                    var s = sp.At(tb); float d = RW + 1.1f + r.Next() * 0.6f;   // encostado nas fachadas (longe do corredor da camera)
                    var p = s.pos + s.side * (sd * d); p.y = s.g + 0.16f;
                    var (gap, _) = TrackGap(p); if (gap < TrackSampler.HW + 1.0f) continue;   // fora da pista real
                    if (NearCamPath(p + Vector3.up * 1.1f, 6.5f)) continue;                    // nem no corredor da camera (sway do cortejo chega a 3,6 u)
                    var ch = ChunkOf(tb);
                    var rig = MakeCrowd(ch.root, p, p - s.side * sd * 4 + s.tan * ((r.Next() - 0.5f) * 3), 0, n,
                        CrowdModel(povo, n % 9 == 4 ? "povo_crianca" : n % 5 == 2 ? "povo_leque" : n % 7 == 3 ? "povo_idoso" : n % 6 == 1 ? "povo_vaqueiro" : null));
                    rig.name = "Calcada_" + n; nearHide.Add((rig.transform, null)); n++;
                    if (!byChunk.TryGetValue(ch, out var lst)) byChunk[ch] = lst = new List<ActorRig>(); lst.Add(rig);
                }
            foreach (var kv in byChunk) QueueBake(kv.Key.root, kv.Value);
            Debug.Log($"[WorldBuilder] povo na calcada (sb {map.SB(a):0}-{map.SB(b):0}): {n}");
        }

        // barracas de feira (4 estacas + toldo listrado + tabuleiro) e cestos na calcada da ladeira, fora do corredor da camera
        void Stalls(float a, float b)
        {
            if (b <= a) return;
            var rr = new Mulberry(7373); int n = 0, nc = 0; var cesto = kit.Get("cesto");
            for (float tb = a + 1; tb < b; tb += 2.6f + rr.Next() * 1.6f)
            {
                int sd = (n & 1) == 0 ? -1 : 1; if (sd > 0 && InZ(zView, tb)) sd = -1;
                var s = sp.At(tb); float d = RW + SW - 0.95f;
                var p = s.pos + s.side * (sd * d); p.y = s.g + 0.16f;
                if (NearCamPath(p + Vector3.up * 1.5f, 6f)) { n++; continue; }
                var (gap, _) = TrackGap(p); if (gap < TrackSampler.HW + 1.2f) { n++; continue; }
                var ch = ChunkOf(tb); PalAt(tb); var F = Frame(p, -s.side * sd); var K = ch.ground;
                int c1 = R.flag + n % 5, c2 = R.trim;
                foreach (var (x, z) in new[] { (-0.9f, -0.5f), (0.9f, -0.5f), (-0.9f, 0.45f), (0.9f, 0.45f) }) BoxF(K, F, x - 0.04f, x + 0.04f, 0, 2.0f, z - 0.04f, z + 0.04f, f: R.wood, l: R.woodS, r: R.wood, b: R.woodS);
                BoxF(K, F, -0.95f, 0.95f, 0.75f, 0.85f, -0.5f, 0.5f, f: R.woodS, t: R.wood, l: R.woodS, r: R.woodS);   // tabuleiro
                for (int k = 0; k < 6; k++)   // toldo em listras, caindo para a rua
                {
                    float x0 = -1.05f + k * 0.35f, x1 = x0 + 0.35f; int cr = k % 2 == 0 ? c1 : c2;
                    Q(K, L(F, x0, 2.05f, -0.6f), L(F, x1, 2.05f, -0.6f), L(F, x1, 1.8f, 0.75f), L(F, x0, 1.8f, 0.75f), cr, Vector3.up);
                }
                for (int k = 0; k < 5; k++) { float x = -0.7f + k * 0.35f; BoxF(K, F, x - 0.12f, x + 0.12f, 0.85f, 0.97f + rr.Next() * 0.12f, -0.2f, 0.12f, f: R.flag + (n + k + 2) % 5, t: R.flag + (n + k + 2) % 5, l: R.woodS, r: R.woodS); }   // frutas/panos no tabuleiro
                if (cesto != null && nc < 14) { SpawnProp(cesto, ch.root, Matrix4x4.TRS(L(F, 1.35f, 0, 0.1f), Quaternion.LookRotation(F.f, Vector3.up), Vector3.one)); nc++; }
                n++;
            }
            Debug.Log($"[WorldBuilder] barracas na ladeira: {n} vagas, {nc} cestos");
        }

        // ---- povo de fundo barato (custo medido no cap2: 16-20 ms com ~400 ActorRig): depois de 2 quadros (pose de palma),
        // as figuras de fundo viram UMA malha estatica por grupo e material; so a 1a fileira da roda continua ActorRig animado.
        [Tooltip("Assar o povo de fundo (calcada e fileiras 2+ da roda) em malha estatica.")]
        public bool bakeCrowd = true;
        readonly List<(Transform root, List<ActorRig> rigs, List<ActorRig> owner)> bakeQueue = new();

        void QueueBake(Transform root, List<ActorRig> rigs, List<ActorRig> owner = null)
        {
            if (!bakeCrowd || rigs.Count == 0) return;
            if (!Application.isPlaying) return;
            bakeQueue.Add((root, rigs, owner));
            if (bakeQueue.Count == 1) StartCoroutine(BakeLater());
        }

        System.Collections.IEnumerator BakeLater()
        {
            yield return null; yield return null; yield return null;
            int nRig = 0, nMesh = 0;
            foreach (var (root, rigs, owner) in bakeQueue)
            {
                var groups = new Dictionary<Material, (List<CombineInstance> ci, MaterialPropertyBlock mpb, List<Vector4> piv)>();
                var w2l = root.worldToLocalMatrix;
                foreach (var rig in rigs)
                {
                    if (!rig) continue;
                    var foot = w2l.MultiplyPoint3x4(rig.transform.position);   // pivo do pe (contrato do balanco do povo, ARTE)
                    foreach (var r in rig.GetComponentsInChildren<Renderer>(false))
                    {
                        if (!r.enabled) continue;
                        Mesh mesh = null; Matrix4x4 l2w = r.transform.localToWorldMatrix;
                        if (r is SkinnedMeshRenderer sk) { mesh = new Mesh(); sk.BakeMesh(mesh, true); l2w = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one); }
                        else if (r.TryGetComponent<MeshFilter>(out var mf)) mesh = mf.sharedMesh;
                        if (!mesh) continue;
                        // mascara de braco: antebraco/mao = 1, braco = 0,5 (nos uArm*/fArm*/hand* do rig); malha unica: pela altura e afastamento do eixo
                        float arm = -1;
                        for (var t = r.transform; t && t != rig.transform; t = t.parent)
                        {
                            string nm = t.name;
                            if (nm.StartsWith("fArm") || nm.StartsWith("hand")) { arm = 1; break; }
                            if (nm.StartsWith("uArm")) { arm = 0.5f; break; }
                        }
                        var mv = mesh.vertices; var l2r = w2l * l2w;
                        var piv = new List<Vector4>(mv.Length);
                        for (int vi = 0; vi < mv.Length; vi++)
                        {
                            float w = arm >= 0 ? arm : 0;
                            if (arm < 0) { var lp = rig.transform.InverseTransformPoint(l2w.MultiplyPoint3x4(mv[vi])); w = lp.y > 0.95f && new Vector2(lp.x, lp.z).magnitude > 0.14f ? 1 : 0; }
                            piv.Add(new Vector4(foot.x, foot.y, foot.z, w));
                        }
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mesh.subMeshCount && i < mats.Length; i++)
                        {
                            if (!mats[i]) continue;
                            if (!groups.TryGetValue(mats[i], out var g)) { var b = new MaterialPropertyBlock(); r.GetPropertyBlock(b); b.SetColor("_BaseColor", Color.white); b.SetFloat("_CrowdWobble", 1); b.SetFloat("_CrowdOwn", 0.8f); g = (new List<CombineInstance>(), b, new List<Vector4>()); groups[mats[i]] = g; }
                            // uv3 por vertice da submalha (o CombineMeshes leva os vertices referenciados pela submalha... leva todos): malha copia com uv3
                            var cm = Instantiate(mesh); cm.SetUVs(3, piv);
                            g.ci.Add(new CombineInstance { mesh = cm, subMeshIndex = i, transform = l2r });
                        }
                    }
                    owner?.Remove(rig);
                    for (int k = nearHide.Count - 1; k >= 0; k--) if (nearHide[k].t == rig.transform) nearHide.RemoveAt(k);
                    Destroy(rig.gameObject); nRig++;
                }
                foreach (var kv in groups)
                {
                    var m = new Mesh { name = "povo_assado_" + root.name, indexFormat = IndexFormat.UInt32 };
                    m.CombineMeshes(kv.Value.ci.ToArray(), true, true); m.RecalculateBounds();
                    var go = MeshKit.Spawn("Povo_Assado", m, kv.Key, root);
                    var mr = go.GetComponent<MeshRenderer>(); mr.SetPropertyBlock(kv.Value.mpb); mr.shadowCastingMode = ShadowCastingMode.Off;
                    go.layer = sceneryLayer; nMesh++;
                }
            }
            bakeQueue.Clear();
            Debug.Log($"[WorldBuilder] povo de fundo assado: {nRig} figuras em {nMesh} malhas");
        }

        List<CamPt> camPathCache; double camPathA, camPathB;
        bool NearCamPath(Vector3 p, float r)
        {
            camPathCache ??= CamPath(camPathA, camPathB);
            float r2 = r * r;
            foreach (var c in camPathCache) if ((c.pos - p).sqrMagnitude < r2) return true;
            return false;
        }

        // igreja do largo + coqueiros e postes em volta (env.js:565-571)
        void Church(float tb0, float tb1)
        {
            float tbc = zDuel + 7;
            if (tbc < tb0 || tbc > tb1) return;
            var s = sp.At(tbc); var ch = ChunkOf(tbc); PalAt(tbc);
            var c = s.pos - s.side * (FrontD(tbc, -1) + 13); c.y = s.g;
            var e = kit.Get("igreja");
            if (e != null) Put(ch, e, Matrix4x4.TRS(c, Quaternion.LookRotation(s.side, Vector3.up) * Quaternion.Euler(0, e.yawOffset, 0), Vector3.one), push: -s.side);
            if (e != null) Velas(ch, c + s.side * (e.boundsMax.z + 0.7f) + Vector3.up * 0.02f, s.tan, 7, 3.2f, s.side);
            foreach (int k in new[] { -1, 1 }) Palm(ch, c + s.tan * (k * 9) + s.side * 3.5f, 7.5f, Quaternion.AngleAxis(-k * 23f, Vector3.up) * s.side);
            foreach (int k in new[] { -1, 1 })
            {
                var q = c + s.tan * (k * 5.5f) + s.side * 5.5f; q.y += 0.16f;
                Post(ch, q, s.side);
            }
        }

        /// <summary>Fileira de velas de promessa (REV_ARTE d LEVANTA: malhas pequenas, nao losangos): n velas ao longo de 'along', alturas variadas.</summary>
        void Velas(Chunk ch, Vector3 c, Vector3 along, int n, float len, Vector3 face)
        {
            var e = kit.Get("vela"); if (e == null) return;
            var r = new Mulberry((uint)(Mathf.Abs(c.x * 31 + c.z * 17) + 5));
            for (int i = 0; i < n; i++)
            {
                float t = n > 1 ? i / (float)(n - 1) - 0.5f : 0;
                var p = c + along * (t * len) + face * ((r.Next() - 0.5f) * 0.35f);
                Put(ch, e, Matrix4x4.TRS(p, Quaternion.LookRotation(face, Vector3.up) * Quaternion.Euler(0, r.Next() * 60, 0), Vector3.one * (0.85f + r.Next() * 0.5f)));
            }
        }

        /// <summary>Lanterna de papel pendurada (malha de 6 lados no lugar do losango-moeda). Entra como luz do piso/fachada a noite.</summary>
        void Lanterna(Chunk ch, Vector3 p, float scale = 2.2f)
        {
            var e = kit.Get("lanterna_papel"); if (e == null) return;
            Put(ch, e, Matrix4x4.TRS(p - Vector3.up * e.height * scale, Quaternion.identity, Vector3.one * scale));
        }

        void Post(Chunk ch, Vector3 p, Vector3 inward)
        {
            var e = kit.Get("poste"); if (e == null) return;
            Put(ch, e, Matrix4x4.TRS(p, Quaternion.LookRotation(new Vector3(inward.x, 0, inward.z), Vector3.up) * Quaternion.Euler(0, e.yawOffset, 0), Vector3.one));
        }

        // largo em festa: poca de luz, grade de paralelepipedo, cordoes de lanternas nas fachadas (env.js:572-600)
        void Largo(float tb0, float tb1)
        {
            // poca do largo e calcamento: agora luz de vertice no piso (CollectLights, env.js gouraud)
            var cord = kit.Get("cordao_lanternas"); if (cord == null) return;
            float lenZ = Mathf.Max(0.5f, cord.boundsMax.z - cord.boundsMin.z), topY = cord.boundsMax.y;
            foreach (int sd in new[] { -1, 1 })
            {   // alto e fora do corredor da camera (fachada - 0,6)
                Vector3? prev = null;
                for (float tb = zLargo.x + 3; tb <= zLargo.y - 3 && tb <= tb1; tb += 3)
                {
                    if (sd < 0 && Mathf.Abs(tb - (zDuel + 7)) < 5) { prev = null; continue; }
                    var s2 = sp.At(tb); var q = s2.pos + s2.side * (sd * (FrontD(tb, sd) - 0.6f)); q.y = s2.g + 4.6f;
                    if (prev.HasValue && tb >= tb0) { PalAt(tb); Cord(ChunkOf(tb), cord, prev.Value, q, lenZ, topY); }
                    if (prev.HasValue && tb >= tb0) Garland(ChunkOf(tb), prev.Value + Vector3.down * 0.9f, q + Vector3.down * 0.9f);   // bandeirinhas (seg6) sob o cordao
                    if (tb >= tb0 && sd < 0) { var sl = sp.At(tb + 1.5f); var lq = sl.pos + sl.side * (sd * (FrontD(tb + 1.5f, sd) - 0.5f)); lq.y = sl.g + 3.6f; PalAt(tb + 1.5f); Lanterna(ChunkOf(tb + 1.5f), lq); }
                    prev = q;
                }
            }
        }

        /// <summary>Guirlanda de bandeirinhas (env_bandeirinhas_seg6: socket_a na origem -> socket_b em -X 6 u) esticada de a ate b.</summary>
        void Garland(Chunk ch, Vector3 a, Vector3 b)
        {
            Bunting(ch.ground, a, b, 0.55f, (uint)(Mathf.Abs(Mathf.RoundToInt(a.x * 3 + a.z * 7)) + 3), 0.4f);
            if (ch != null) return;   // a peca seg6 do kit ficou para tras (lia como fita reta)
            var e = kit.Get("bandeirinhas_seg6"); if (e == null) return;
            var d = b - a; d.y = 0; float len = d.magnitude; if (len < 0.5f) return; d /= len;
            float segL = Mathf.Max(0.5f, -e.boundsMin.x);
            Put(ch, e, Matrix4x4.TRS(a, Quaternion.LookRotation(Vector3.Cross(Vector3.up, d), Vector3.up), new Vector3(len / segL, 1, 1)), flag: Mathf.RoundToInt(a.x + a.z) & 3);
        }

        void Cord(Chunk ch, EnvKitSO.Entry cord, Vector3 p0, Vector3 p1, float lenZ, float topY)
        {
            var d = p1 - p0; d.y = 0; float len = d.magnitude; if (len < 0.5f) return;
            var mid = (p0 + p1) * 0.5f; mid.y -= topY;
            Put(ch, cord, Matrix4x4.TRS(mid, Quaternion.LookRotation(d / len, Vector3.up), new Vector3(1, 1, len / lenZ)));
        }

        // luzes do piso: postes, poca do largo (r 9,5), lampioes da igreja (env.js lightSpots)
        void CollectLights(float tb0, float tb1)
        {
            lights.Clear();
            for (float tb = Mathf.Ceil((tb0 - 8) / 8) * 8 + 2; tb < tb1 + 8; tb += 8)
                if (LampAt(tb, out var p, out var s, out int sd)) { var pp = p - s.side * (sd * 1.2f); lights.Add((pp, 5.8f)); }
            if (zLargo.y > zLargo.x) { var cs = sp.At(zDuel - 0.5f); lights.Add((cs.pos, 9.5f)); }
            {
                float tbc = zDuel + 7; var s = sp.At(tbc); var c = s.pos - s.side * (FrontD(tbc, -1) + 13);
                foreach (int k in new[] { -1, 1 }) lights.Add((c + s.tan * (k * 5.5f) + s.side * 6.2f, 5f));
            }
        }
        bool LampAt(float tb, out Vector3 p, out SF s, out int sd)
        {
            s = sp.At(tb); sd = Mathf.FloorToInt(tb / 8) % 2 != 0 ? 1 : -1;
            p = s.pos + s.side * (sd * (RW + 0.45f)); p.y = s.g + 0.16f;
            if (IsTel(tb) || InZ(zRamp, tb) || InZ(zRampDn, tb) || InZ(zLargo, tb, 3)) return false;
            if (NearArena(p, 16.5f)) return false;
            if (FrontClear(p, s.side * -sd, 0.5f, tb) < TrackSampler.HW + 1.2f) return false;
            return true;
        }

        // postes a cada 2 compassos, lado alternado (env.js:602-609)
        void LampPosts(float tb0, float tb1)
        {
            for (float tb = Mathf.Ceil(tb0 / 8) * 8 + 2; tb < tb1 - 2; tb += 8)
            {
                if (IsTel(tb) || InZ(zRamp, tb) || InZ(zRampDn, tb) || InZ(zLargo, tb, 3)) continue;
                var s = sp.At(tb); int sd = Mathf.FloorToInt(tb / 8) % 2 != 0 ? 1 : -1;
                var p = s.pos + s.side * (sd * (RW + 0.45f)); p.y = s.g + 0.16f;
                if (NearArena(p, 16.5f)) continue;
                if (FrontClear(p, s.side * -sd, 0.5f, tb) < TrackSampler.HW + 1.2f) continue;   // poste no corredor da pista real
                var ch = ChunkOf(tb); PalAt(tb);
                Post(ch, p, s.side * -sd);   // a poca de luz e de vertice (CollectLights)
            }
        }

        // tunel: um arco a cada 2 batidas, portal a cada compasso (env.js:610-635). Escala vertical pela lente.
        void Arches(float tb0, float tb1)
        {
            var band = kit.Get("arco_bandeirinhas"); var portal = kit.Get("arco_portal");
            if (band == null && portal == null) return;
            float ra0 = band != null ? band.width * 0.5f : 7.3f, y0 = band != null ? band.boundsMin.y : 1.2f, y1 = band != null ? band.boundsMax.y : 6.4f;
            float span = Mathf.Max(0.5f, kit.archSpanScale), ra = ra0 * span;
            int n = 0; float minLow = 1e9f;
            for (float tb = Mathf.Ceil(tb0) + 1; tb < tb1 - 1; tb += 1)
            {
                int k = Mathf.RoundToInt(tb);
                if (!InZ(zTun, tb) || k % 2 != 0) continue;   // fora do tunel: sem varais (GAMEPLAY)
                var s = sp.At(tb);
                if (NearArena(s.pos, 18)) continue;
                if (k % 4 != 0 || portal == null) continue;   // os varais do tunel agora sao procedurais (TunnelStrings); o portal fica
                var e = portal;
                // corredor da camera: pista (desvio da espinha) +- meia-largura do jogador
                float dev = Vector3.Dot(tr.Sample(tb).pos - s.pos, s.side);
                float xmax = Mathf.Min(Mathf.Abs(dev) + TrackSampler.HW, ra - 0.4f), u = xmax / ra;
                float low = y0 + (y1 - y0) * Mathf.Sqrt(Mathf.Max(0, 1 - u * u)) - 0.5f;   // bandeirinha pendurada ~0,5 abaixo do cordao
                float sy = Mathf.Clamp(kit.archMinHeight / Mathf.Max(0.3f, low), 1, Mathf.Max(1, kit.archMaxScaleY));
                minLow = Mathf.Min(minLow, low * sy); n++;
                var ch = ChunkOf(tb); PalAt(tb);
                Put(ch, e, Matrix4x4.TRS(s.pos, Quaternion.LookRotation(s.tan, Vector3.up) * Quaternion.Euler(0, e.yawOffset, 0), new Vector3(span, sy, 1)), flag: (k >> 1) % 5);
            }
            if (n > 0) Debug.Log($"[WorldBuilder] {n} arcos de bandeirinha; ponto mais baixo no corredor da camera = {minLow:0.0} u acima da rua");
            TunnelStrings(tb0, tb1);
        }

        // varais cruzando a rua do tunel: de fachada a fachada, em camadas (reto + diagonal), catenaria; sobe ate sair do caminho da camera
        // e, acima da beira do telhado, ganha mastro de bambu na fachada (como nas ruas de festa)
        void TunnelStrings(float tb0, float tb1)
        {
            int n = 0, flags = 0, masts = 0, skipped = 0; float hSum = 0;
            var bamboo = H("#B89A5A"); var bambooS = H("#8C7340");
            for (float tb = Mathf.Ceil(tb0); tb < tb1; tb += 1)
            {
                int k = Mathf.RoundToInt(tb);
                if (!InZ(zTun, tb, -0.5f)) continue;
                if (NearArena(sp.At(tb).pos, 20)) continue;
                for (int j = 0; j < (k % 2 == 0 ? 2 : 1); j++)
                {
                    var r = new Mulberry((uint)(k * 131 + j * 17 + 5));
                    float diag = j == 1 ? ((k & 2) == 0 ? 0.9f : -0.9f) : 0;
                    float tA = tb + (r.Next() - 0.5f) * 0.3f - diag, tB = tb + (r.Next() - 0.5f) * 0.3f + diag;
                    var sA = sp.At(tA); var sB = sp.At(tB);
                    var pA = sA.pos - sA.side * (FrontD(tA, -1) - 0.12f); var pB = sB.pos + sB.side * (FrontD(tB, 1) - 0.12f);
                    float h = 4.9f + j * 0.75f + r.Next() * 0.45f, sag = 0.85f + r.Next() * 0.55f;
                    bool ok = false;
                    for (int tries = 0; tries < 9 && !ok; tries++, h += 0.5f)
                    {
                        var a = pA; a.y = sA.g + h; var b = pB; b.y = sB.g + h; float L = new Vector2(b.x - a.x, b.z - a.z).magnitude; float ca = CatA(L, sag);
                        ok = true;
                        for (float t = 0.04f; t < 0.97f && ok; t += 0.04f) { var q = CatAt(a, b, sag, ca, L, t); if (NearCamPath(q, 1.3f) || NearCamPath(q - Vector3.up * 0.6f, 1.3f)) ok = false; }
                    }
                    if (!ok) { skipped++; continue; }
                    h -= 0.5f;
                    var A = pA; A.y = sA.g + h; var B = pB; B.y = sB.g + h;
                    PalAt(tb); var ch = ChunkOf(tb);
                    flags += Bunting(ch.ground, A, B, sag, (uint)(k * 7 + j), 0.4f + r.Next() * 0.08f);
                    n++; hSum += h;
                    foreach (var (P, g, sd, s2) in new[] { (A, sA.g, -1, sA), (B, sB.g, 1, sB) })
                    {
                        var foot = new Vector3(P.x, g, P.z) - s2.side * (sd * 0.1f);
                        if (h > 5.6f)
                        {   // mastro de bambu com nos
                            ch.ground.Box(foot + Vector3.up * ((h + 0.35f) * 0.5f), new Vector3(0.09f, h + 0.35f, 0.09f), bamboo);
                            for (float yy = 0.9f; yy < h; yy += 1.1f) ch.ground.Box(foot + Vector3.up * yy, new Vector3(0.11f, 0.04f, 0.11f), bambooS);
                            masts++;
                        }
                        else ch.ground.Box(P, new Vector3(0.07f, 0.07f, 0.07f), H("#3A2A20"));   // prego/no na fachada
                    }
                }
            }
            if (n > 0) Debug.Log($"[WorldBuilder] varais do tunel: {n} cordoes, {flags} bandeirinhas, altura media {hSum / n:0.0} u, {masts} mastros, {skipped} sem folga da camera");
        }

        // varal de roupa de verdade (obstaculo "varal"): corda clara com flecha, roupas de formas e tamanhos variados presas com pregadores
        // (camisa em T, lencol, toalha listrada, pano de chita, bermuda); dupla face; a barra (~0,95 u) do pulo continua a mesma
        void Clothesline(MeshKit k, float hx, uint seed)
        {
            var r = new Mulberry(seed + 3); var up = Vector3.up;
            Vector3 A = new(-hx, 1.0f, 0), Bp = new(hx, 1.0f, 0); float sag = 0.09f, L = 2 * hx, ca = CatA(L, sag);
            Vector3 At(float x) => CatAt(A, Bp, sag, ca, L, Mathf.Clamp01((x + hx) / L));
            var rope = H("#F1E6CC"); var vt = up * 0.016f; var zz = new Vector3(0, 0, 0.016f);
            for (int i = 0; i < 20; i++) { var p0 = At(-hx + L * i / 20f); var p1 = At(-hx + L * (i + 1) / 20f); k.Quad(p0 - vt, p1 - vt, p1 + vt, p0 + vt, rope, true); k.Quad(p0 - zz, p1 - zz, p1 + zz, p0 + zz, rope, true); }
            var white = H("#EDE6D6"); var peg = H("#C9A86A");
            void Rect(float x0, float x1, float y0, float y1, Color c, float z)
                => k.Quad(new Vector3(x0, y1, z), new Vector3(x1, y1, z), new Vector3(x1, y0, z), new Vector3(x0, y0, z), c, true);
            float x = -hx + 0.35f;
            while (x < hx - 0.4f)
            {
                int kind = (int)(r.Next() * 5); float w;
                float top = At(x + 0.3f).y - 0.01f, z = (r.Next() - 0.5f) * 0.02f;
                Color c = Chita[(int)(r.Next() * Chita.Length)];
                switch (kind)
                {
                    case 0:   // camisa em T (mangas nos ombros), gola escura
                        w = 0.5f; Rect(x + 0.08f, x + w - 0.08f, top - 0.46f, top, c, z);
                        Rect(x, x + 0.08f, top - 0.16f, top, c * 0.92f, z); Rect(x + w - 0.08f, x + w, top - 0.16f, top, c * 0.92f, z);
                        Rect(x + 0.2f, x + w - 0.2f, top - 0.05f, top, Color.Lerp(c, Color.black, 0.3f), z - 0.005f);
                        break;
                    case 1:   // lencol branco grande com barra colorida
                        w = 1.0f + r.Next() * 0.2f; Rect(x, x + w, top - 0.5f, top, white, z); Rect(x, x + w, top - 0.5f, top - 0.44f, c, z - 0.005f);
                        break;
                    case 2:   // toalha listrada
                        w = 0.42f; Rect(x, x + w, top - 0.52f, top, c, z);
                        Rect(x, x + w, top - 0.42f, top - 0.36f, white, z - 0.005f); Rect(x, x + w, top - 0.16f, top - 0.1f, white, z - 0.005f);
                        break;
                    case 3:   // pano de chita com pintas
                        w = 0.66f; Rect(x, x + w, top - 0.42f, top, c, z);
                        for (int q = 0; q < 5; q++) { float px = x + 0.08f + r.Next() * (w - 0.16f), py = top - 0.06f - r.Next() * 0.32f; Rect(px, px + 0.06f, py - 0.06f, py, Chita[(int)(r.Next() * Chita.Length)], z - 0.006f); }
                        break;
                    default:  // bermuda (cos + duas pernas)
                        w = 0.4f; Rect(x, x + w, top - 0.16f, top, c, z); Rect(x, x + 0.17f, top - 0.36f, top - 0.16f, c, z); Rect(x + w - 0.17f, x + w, top - 0.36f, top - 0.16f, c, z);
                        break;
                }
                foreach (var px in new[] { x + 0.04f, x + w - 0.06f }) k.Box(new Vector3(px + 0.01f, top + 0.01f, z), new Vector3(0.03f, 0.08f, 0.05f), peg);   // pregadores
                x += w + 0.06f + r.Next() * 0.12f;
            }
        }

        // obstaculos: props .glb quando cabem; varal/platibanda procedurais (env.js:828-844)
        void ObstaclesKit()
        {
            if (chart == null) return;
            var lime = PsxMaterials.Lit(Color.white, 1);
            foreach (var o in chart.obst)
            {
                if (o.kind == "masc") continue;   // o mascarado e um ator (ActorRig)
                float tb = (float)map.TB(o.b);
                var s = tr.Sample(tb); PalAt(tb);
                var parent = ChunkOf(tb).root;
                var pos = s.Lateral(o.x);
                var across = Quaternion.LookRotation(s.tangent, Vector3.up);   // X local = atravessa a rua
                var along = Quaternion.LookRotation(-s.side, Vector3.up);      // X local = ao longo da rua
                EnvKitSO.Entry e = null;
                switch (o.kind)
                {
                    case "banco" when (e = kit.Get("banco")) != null:
                        SpawnProp(e, parent, Matrix4x4.TRS(pos, across, new Vector3(o.w * 2 / Mathf.Max(0.2f, e.width), 1, Mathf.Min(1, 1.2f / Mathf.Max(0.2f, e.boundsMax.z - e.boundsMin.z))))).name = $"Obst_banco_{o.b}";   // fundo <= 1,2 u (P3)
                        continue;
                    case "carroca" when (e = kit.Get("carroca")) != null:
                        {
                            // atravessada na rua (P3 do playtest: o pulo e julgado no centro; profundidade ao longo da rua <= 1,2 u)
                            float wx = Mathf.Max(0.2f, e.boundsMax.x - e.boundsMin.x), wz = Mathf.Max(0.2f, e.boundsMax.z - e.boundsMin.z);
                            float sc = Mathf.Clamp(o.w * 2 / wx, 0.8f, 1.4f);
                            float cx = (e.boundsMin.x + e.boundsMax.x) * 0.5f * sc;   // pivo da carroca fora do centro: centraliza na raia o.x
                            SpawnProp(e, parent, Matrix4x4.TRS(pos - across * Vector3.right * cx, across, new Vector3(sc, sc, Mathf.Min(sc, 1.2f / wz)))).name = $"Obst_carroca_{o.b}";
                            continue;
                        }
                    case "cesto" when (e = kit.Get("cesto")) != null:
                        SpawnProp(e, parent, Matrix4x4.TRS(pos, across, Vector3.one * Mathf.Clamp(o.w * 2 / Mathf.Max(0.2f, e.width), 0.8f, 1.6f))).name = $"Obst_cesto_{o.b}";
                        continue;
                    case "platibanda" when (e = kit.Get("platibanda")) != null:
                        // mureta colonial de terraco (prop_platibanda.glb, 8,3 u como a procedural): azul + cal, coroamento LIMA (cor do pulo),
                        // vasos e bandeirinhas; pinhas so nas pontas, fora das raias. Fundo <= 1,2 u (P3); escala 1 (o .glb ja tem a largura)
                        SpawnProp(e, parent, Matrix4x4.TRS(pos, across, new Vector3(1, 1, Mathf.Min(1, 1.2f / Mathf.Max(0.2f, e.boundsMax.z - e.boundsMin.z))))).name = $"Obst_platibanda_{o.b}";
                        continue;
                }
                var k = new MeshKit(); var kl = new MeshKit();
                var m = Matrix4x4.TRS(pos, across, Vector3.one);
                k.Push(m); kl.Push(m);
                Color limeC = H("#C8FF3C");
                switch (o.kind)
                {
                    case "varal" when o.low:   // varal de festa baixo: 2 estacas, corda lima (telegrafia), bandeirinhas
                        foreach (var z in new[] { -4.1f, 4.1f }) k.Box(new Vector3(z, 0.625f, 0), new Vector3(0.18f, 1.25f, 0.18f), Col(R.wood));
                        Bunting(k, new Vector3(-4.0f, 1.02f, 0), new Vector3(4.0f, 1.02f, 0), 0.07f, (uint)(o.b * 13), 0.34f, true);
                        kl.Box(new Vector3(0, 1.05f, 0), new Vector3(8.2f, 0.07f, 0.07f), limeC, 1, 1);
                        break;
                    case "varal":
                        foreach (var sd in new[] { -1, 1 }) k.Box(new Vector3(sd * (TrackSampler.HW + 0.5f), 0.6f, 0), new Vector3(0.12f, 1.2f, 0.12f), H("#5A3424"));
                        Clothesline(k, TrackSampler.HW + 0.5f, (uint)(o.b * 29));
                        break;
                    case "platibanda":   // mureta de cal atravessando a laje, cornija, merloes, borda lima
                        k.Box(new Vector3(0, 0.31f, 0), new Vector3(8.2f, 0.62f, 0.34f), Col(R.wall + 1));
                        k.Box(new Vector3(0, 0.66f, 0), new Vector3(8.3f, 0.08f, 0.44f), Col(R.trim));
                        for (int i = 0; i < 6; i++) k.Box(new Vector3(-3.5f + i * 1.4f, 0.81f, 0), new Vector3(0.5f, 0.22f, 0.36f), Col(R.trim));
                        kl.Box(new Vector3(0, 0.73f, 0), new Vector3(8.3f, 0.06f, 0.46f), limeC, 1, 1);
                        break;
                    case "banco":
                        k.Box(new Vector3(0, 0.45f, 0), new Vector3(o.w * 2, 0.12f, 0.6f), H("#8E4436"));
                        k.Box(new Vector3(0, 0.8f, 0.27f), new Vector3(o.w * 2, 0.5f, 0.08f), H("#C26A44"));
                        foreach (var sx in new[] { -0.7f, 0.7f }) k.Box(new Vector3(sx * o.w, 0.2f, 0), new Vector3(0.1f, 0.4f, 0.5f), H("#3A1E16"));
                        break;
                    default:
                        k.Box(new Vector3(0, 0.5f, 0), new Vector3(o.w * 2, 1f, 1f), H("#8F7A6E"));
                        break;
                }
                var go = MeshKit.Spawn($"Obst_{o.kind}_{o.b}", BuildPulse(k, o.kind), EnvMat(kit.groundAffine), parent);
                if (kl.VertexCount > 0) MeshKit.Spawn("Lima", kl.Build(o.kind + "_lima"), lime, go.transform);
            }
        }

        // ------------------------------------------------------------ a roda (world.js:105-171, 226-234 + env.js:701-744)
        void ArenaKit(Vector3 c, List<ActorRig> crowd)
        {
            var arena = new GameObject("Roda").transform; arena.SetParent(transform, false);
            var ch = new Chunk { root = arena };
            var B = ch.ground; PalId("embaixada");
            var rnd = new Mulberry(4242);
            var up = Vector3.up;
            Vector3 Pz(float r, float a, float y) => new(c.x + Mathf.Cos(a) * r, c.y + y, c.z - Mathf.Sin(a) * r);   // angulo do protoF (Z espelhado)
            void RingQ(float r0, float r1, float y, int role, int n = 48, Func<int, int> alt = null)
            {
                for (int i = 0; i < n; i++)
                {
                    float a0 = i * Mathf.PI * 2 / n, a1 = (i + 1) * Mathf.PI * 2 / n; int ro = alt != null ? alt(i) : role;
                    if (r0 <= 0) T(B, Pz(0, 0, y), Pz(r1, a1, y), Pz(r1, a0, y), ro, up);
                    else Q(B, Pz(r0, a0, y), Pz(r1, a0, y), Pz(r1, a1, y), Pz(r0, a1, y), ro, up);
                }
            }
            // anel com padrao pintado (UV planar em ladrilhos do mundo): terra batida (5) e pedra portuguesa (2)
            void RingF(float r0, float r1, float y, int pat, int role, int n = 48, Func<float, Color> colAt = null)
            {
                var tile = kit.Tile(pat); var col = Col(role);
                Color C(float r) => colAt != null ? colAt(r) : col;
                Vector2 U(Vector3 p) => new(p.x / tile.x, p.z / tile.y);
                for (int i = 0; i < n; i++)
                {
                    float a0 = i * Mathf.PI * 2 / n, a1 = (i + 1) * Mathf.PI * 2 / n;
                    Vector3 p0 = Pz(r0, a0, y), p1 = Pz(r1, a0, y), p2 = Pz(r1, a1, y), p3 = Pz(r0, a1, y);
                    if (r0 <= 0) p0 = p3 = Pz(0, 0, y);
                    ch.floor.Quad(pat, p0, p1, p2, p3, U(p0), U(p1), U(p2), U(p3), C(r0), C(r1), C(r1), C(r0));
                }
            }
            // chao: poca de lamparina (pool -> poolE -> terra), anel da ciranda, terra batida
            {   // terra batida (padrao 5) com a poca quente da lamparina em gouraud: aneis finos, centro -> borda (REV_ARTE d EMBAIXADA)
                var L = Light(); Color g = Col(R.ground), pc = Col(R.pool);
                // poca larga e quente (protoF: media do chao ~105,81,89): centro lit, meio pool aquecido, borda no chao da noite so perto do povo
                var warm = Color.Lerp(pc, L.lit, 0.4f); warm.a = 1; var mid = Color.Lerp(pc, g, 0.3f);
                Color At(float r) { float t = SS(2f, 9.5f, r); var c = Color.Lerp(Color.Lerp(warm, mid, SS(0, 4f, r)), g, t); c.a = 1; return c; }
                float[] rs = { 0, 1.2f, 2.4f, 3.6f, 4.8f, 6f, 7.2f, 8.4f, 9.6f, 11, 13, 16 };
                for (int k = 0; k < rs.Length - 1; k++)
                {
                    if (kit.Pattern(5)) RingF(rs[k], rs[k + 1], 0.13f, 5, R.ground, 48, At);
                    else { var c0 = At(rs[k]); var c1 = At(rs[k + 1]); for (int i = 0; i < 48; i++) { float a0 = i * Mathf.PI * 2 / 48, a1 = (i + 1) * Mathf.PI * 2 / 48; B.QuadToward(Pz(rs[k], a0, 0.13f), Pz(rs[k + 1], a0, 0.13f), Pz(rs[k + 1], a1, 0.13f), Pz(rs[k], a1, 0.13f), c0, up); } }
                }
            }
            {   // anel da ciranda: tricolor apagado (55% no chao), como no protoF
                var gF = Col(R.ground);
                for (int i = 0; i < 40; i++)
                {
                    float a0 = i * Mathf.PI * 2 / 40, a1 = (i + 1) * Mathf.PI * 2 / 40; var cc = Color.Lerp(Col(R.flag + i % 3), gF, 0.55f);
                    B.QuadToward(Pz(8.55f, a0, 0.135f), Pz(8.95f, a0, 0.135f), Pz(8.95f, a1, 0.135f), Pz(8.55f, a1, 0.135f), cc, up);
                }
            }
            for (int k = 0; k < 0; k++)   // riscos longos removidos (lead: tracos escuros no chao); confete carrega o chao
            {
                float a = rnd.Next() * 6.283f, r = 7 + rnd.Next() * 8.5f, l = 0.4f + rnd.Next() * 0.6f;
                var cc = Pz(r, a, 0.134f); var t = new Vector3(-Mathf.Sin(a), 0, -Mathf.Cos(a)) * l; var nn = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a)) * 0.05f;
                B.QuadToward(cc - t - nn, cc + t - nn, cc + t + nn, cc - t + nn, Color.Lerp(Col(R.ground), Col(R.groundS), 0.22f), up);   // risco suave
            }
            // calcamento da praca (16 -> 44) em aneis calmos + terreno alem
            for (int k = 0; k < 7; k++) RingQ(16 + k * 4, 20 + k * 4, 0.11f, k % 2 == 1 ? R.walkJ : R.groundS);   // calcamento calmo atras do povo (sem xadrez)
            RingQ(44, 90, 0.1f, R.groundS, 32);
            // casario em anel (abre na entrada, que vem de -x) + igreja ao fundo
            const float rH = 27;
            var church = kit.Get("igreja");
            if (church != null)
            {
                Put(ch, church, Matrix4x4.TRS(c + new Vector3(rH + 3, 0.11f, 0), Quaternion.LookRotation(Vector3.left, up) * Quaternion.Euler(0, church.yawOffset, 0), Vector3.one));
                Velas(ch, c + new Vector3(rH + 3 - church.boundsMax.z - 0.8f, 0.12f, 0), Vector3.forward, 9, 4.5f, Vector3.left);
            }
            lights.Add((c, 9.5f));
            float ang = -Mathf.PI + 0.62f;
            while (ang < Mathf.PI - 0.62f)
            {
                var e = House(HouseMix[Mathf.Min(HouseMix.Length - 1, (int)(rnd.Next() * HouseMix.Length))]);
                float w = e.width * Mathf.Lerp(kit.houseWidthScale.x, kit.houseWidthScale.y, rnd.Next()), am = ang + (w / 2) / rH;
                var p = Pz(rH, am, 0.11f); var inward = c - p; inward.y = 0; inward.Normalize();
                float da = Mathf.Abs(Mathf.Atan2(Mathf.Sin(am), Mathf.Cos(am)));
                if (da < 0.3f) { ang += w / rH; continue; }   // vao da igreja
                if (rnd.Next() < 0.16f) { Palm(ch, p - inward * 2, 6.5f + rnd.Next() * 2.5f, RandDir(rnd)); ang += w / rH; continue; }
                Put(ch, e, HouseM(e, p, inward, w), wall: (int)(rnd.Next() * 6));
                if (rnd.Next() < 0.6f)
                {
                    var bk = House("casa_meia"); var o = p - inward * (e.depth + 1.5f);
                    float top = e.height + 0.6f + rnd.Next() * 2;
                    Put(ch, bk, HouseM(bk, o, inward, w, top / Mathf.Max(1, bk.height)), wall: 2, dark: true);
                }
                ang += w / rH + 0.01f;
            }
            Coreto(B, c + new Vector3(6, 0, 20));
            // 8 postes no raio 12,5 + cordoes de lanternas e bandeirinhas so em ANEL na borda (nunca cruzando a roda)
            var cord = kit.Get("cordao_lanternas");
            var glow = new MeshKit(); var gc = H("#FFE2A0");
            int[] flagCols = { R.flag + 0, R.flag + 1, R.flag + 2 };
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2 / 8 + Mathf.PI / 8, a1 = (i + 1) * Mathf.PI * 2 / 8 + Mathf.PI / 8;
                var p = Pz(12.5f, a, 0); var inw = (c - p).normalized;
                var F = Frame(p, inw);
                BoxF(B, F, -0.08f, 0.08f, 0, 4.6f, -0.08f, 0.08f, f: R.metal, b: R.metal, l: R.metal, r: R.metal);
                BoxF(B, F, -0.03f, 0.03f, 4.47f, 4.53f, 0, 0.7f, f: R.metal, t: R.metal, l: R.metal, r: R.metal);
                var bp = Pz(12.5f * 0.94f, a, 4.4f);
                if (kit.Get("lanterna_papel") != null) Lanterna(ch, bp); else glow.Box(bp, new Vector3(0.24f, 0.34f, 0.24f), gc, 1, 1);
                lights.Add((new Vector3(bp.x, c.y, bp.z), 5.5f));
                if (cord != null) Cord(ch, cord, Pz(12.2f, a, 4.4f), Pz(12.2f, a1, 4.4f), Mathf.Max(0.5f, cord.boundsMax.z - cord.boundsMin.z), cord.boundsMax.y);
                Bunting(B, Pz(12.8f, a, 4.6f), Pz(12.8f, a1, 4.6f), 0.7f, (uint)(900 + i), 0.44f);
                Bunting(B, Pz(12.9f, a, 3.9f), Pz(12.9f, a1, 3.9f), 0.5f, (uint)(950 + i), 0.36f);   // 2a camada mais baixa, mais miuda
            }
            Finish(ch, FloorMat(), FacadeMat());
            if (glow.VertexCount > 0) { var gmesh = glow.Build("lanternas"); PulseAll(gmesh, new Vector2(2, 0)); MeshKit.Spawn("Lanternas_Brilho", gmesh, PsxMaterials.Lit(Color.white, 1), arena); }
            // povo: fileiras densas na borda da arena
            var povo = kit.Get("povo"); var back = new List<ActorRig>(); var fans = new List<(Vector3 p, Vector3 f, int col)>();
            for (int row = 0; row < crowdRows + crowdExtraRows; row++)
            {
                // a camera do duelo chega a ~10-12 u do centro; densidade do protoF: ~1 pessoa a cada 1,85 u de arco
                float r = Mathf.Max(crowdR0, MinCrowdR) + row * crowdRowStep;
                int n = Mathf.Max(crowdPerRow, Mathf.RoundToInt(2 * Mathf.PI * r / (crowdSpacing * crowdDensityK)));
                var jr = new Mulberry((uint)(777 + row * 31));
                for (int i = 0; i < n; i++)
                {
                    float a = (i + row * 0.5f + (jr.Next() - 0.5f) * 0.55f) * Mathf.PI * 2 / n + row * 0.011f;
                    float rr = r + (jr.Next() - 0.5f) * 0.6f;   // fileira irregular +-0,3
                    var p = c + new Vector3(Mathf.Cos(a) * rr, 0.12f + row * 0.18f, Mathf.Sin(a) * rr);
                    bool kid = row == 0 && i % 4 == 1;   // criancas na frente (1 em 4 da 1a fileira), um passo a frente
                    if (kid) p = c + new Vector3(Mathf.Cos(a) * (rr - 0.45f), p.y, Mathf.Sin(a) * (rr - 0.45f));
                    bool leque = row > 0 && i % 5 == 2;
                    var mdl = CrowdModel(povo, kid ? "povo_crianca" : leque ? "povo_leque" : i % 7 == 3 ? "povo_idoso" : (i + row) % 6 == 4 ? "povo_vaqueiro" : null);
                    var rig = MakeCrowd(arena, p, c, row, i, mdl);
                    if (kid && (povo == null || mdl == povo.prefab)) rig.transform.localScale *= 0.66f;   // sem a variante crianca: povo encolhido
                    crowd.Add(rig); nearHide.Add((rig.transform, null));
                    if (row > 0) back.Add(rig);
                    if (leque && kit.Get("povo_leque") == null) fans.Add((p, (c - p).normalized, (i + row) % 5));   // leque de papel so se faltar a variante
                }
            }
            RodaDressing(arena, c, fans);
            TimedProps(arena, c);
            SetLayer(arena);
            QueueBake(arena, back, crowd);   // 1a fileira continua animada (perto da camera do duelo)
        }

        // ---- vestir a roda (pedido do lead, polimento): petalas/confete e marcas no chao, velas na borda, estandartes, cordao legivel, leques no povo
        void RodaDressing(Transform arena, Vector3 c, List<(Vector3 p, Vector3 f, int col)> fans)
        {
            var root = new GameObject("Roda_Enfeites").transform; root.SetParent(arena, false);
            var ch = new Chunk { root = root }; var B = ch.ground; PalId("embaixada");
            var rnd = new Mulberry(9090); var up = Vector3.up; var g = Col(R.ground);
            Vector3 Pz(float r, float a, float y) => new(c.x + Mathf.Cos(a) * r, c.y + y, c.z - Mathf.Sin(a) * r);
            // petalas e confete: pequenos losangos nas cores da chita, apagados 35% no chao, mais densos perto do povo (onde o Boi nao pisa)
            for (int i = 0; i < 420; i++)
            {
                float a = rnd.Next() * Mathf.PI * 2, r = Mathf.Lerp(2.5f, 12.8f, Mathf.Sqrt(rnd.Next())), sz = 0.07f + rnd.Next() * 0.1f, rot = rnd.Next() * Mathf.PI;
                var p = Pz(r, a, 0.14f); var u = new Vector3(Mathf.Cos(rot), 0, Mathf.Sin(rot)) * sz; var v = new Vector3(-u.z, 0, u.x) * 0.6f;
                int role = i % 7 == 0 ? R.trim : R.flag + i % 5;
                B.QuadToward(p - u, p - v, p + u, p + v, Color.Lerp(Col(role), g, 0.35f), up);
            }
            // marcas de pisada: arcos curtos escuros em volta do centro (onde a briga gira)
            for (int i = 0; i < 0; i++)   // arcos removidos: liam como tracos escuros (lead/arte)
            {   // sutis (a 1a captura lia como gravetos pretos)
                float a = rnd.Next() * Mathf.PI * 2, r = 2 + rnd.Next() * 7, l = 0.2f + rnd.Next() * 0.25f;
                var cc = Pz(r, a, 0.137f); var t = new Vector3(-Mathf.Sin(a), 0, -Mathf.Cos(a)) * l; var nn = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a)) * 0.025f;
                B.QuadToward(cc - t - nn, cc + t - nn, cc + t + nn, cc - t + nn, Color.Lerp(g, Color.black, 0.08f), up);
            }
            // cordao: estacas baixas (0,9 u) a cada 15 graus em r 12,9, corda clara com bandeirolas, bem legivel contra o povo
            const int NP = 24; float rc = 12.9f; const float CordH = 0.6f;
            for (int i = 0; i < NP; i++)
            {
                float a0 = i * Mathf.PI * 2 / NP, a1 = (i + 1) * Mathf.PI * 2 / NP;
                var F = Frame(Pz(rc, a0, 0.12f), (c - Pz(rc, a0, 0)).normalized);
                BoxF(B, F, -0.05f, 0.05f, 0, CordH, -0.05f, 0.05f, f: R.wood, b: R.woodS, l: R.woodS, r: R.wood, t: R.wood);
                // sem bandeirolas no cordao (camera do duelo recuada com o Boi 1,35x: elas cortavam a faixa de baixo do quadro); so estaca + corda baixa
                // corda clara (trim) por cima do fio escuro do FlagLine
                for (int k = 0; k < 8; k++)
                {
                    float t0 = k / 8f, t1 = (k + 1) / 8f;
                    Vector3 At(float t) { var q = Vector3.Lerp(Pz(rc, a0, CordH), Pz(rc, a1, CordH), t); q.y -= Mathf.Sin(Mathf.PI * t) * 0.1f; return q; }
                    var q0 = At(t0); var q1 = At(t1); var dn = Vector3.down * 0.045f;
                    B.QuadToward(q0, q1, q1 + dn, q0 + dn, Col(R.trim), (c - q0).normalized);
                }
            }
            // velas em grupos de 3 na borda de dentro do cordao (luz no chao a noite)
            for (int i = 0; i < 10; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2 / 10 + 0.11f; var p = Pz(rc - 0.55f, a, 0.13f);
                Velas(ch, p, new Vector3(-Mathf.Sin(a), 0, -Mathf.Cos(a)), 3, 0.5f, (c - p).normalized);
                lights.Add((new Vector3(p.x, c.y, p.z), 2.6f));
            }
            // estandartes em mastros, 4 em volta (fora do cordao, na frente do povo)
            var est = kit.Get("estandarte");
            if (est != null) for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 2 + Mathf.PI / 4; var p = Pz(rc + 0.35f, a, 0.12f); Put(ch, est, Matrix4x4.TRS(p, Quaternion.LookRotation((c - p).normalized, up), Vector3.one * 1.25f), flag: i); }
            // leques de papel no povo de tras (meia-lua na altura do peito, nas cores da chita)
            foreach (var (p, f, col) in fans)
            {
                var side = Vector3.Cross(up, f).normalized; var o = p + f * 0.32f + side * 0.22f + up * 1.3f;
                for (int k = 0; k < 5; k++)
                {
                    float a0 = Mathf.PI * (0.1f + k * 0.16f), a1 = a0 + Mathf.PI * 0.16f;
                    Vector3 E(float a) => o + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * 0.32f;
                    T(B, o, E(a0), E(a1), k % 2 == 0 ? R.flag + col : R.trim, f);
                }
            }
            Finish(ch, FloorMat(), FacadeMat());
        }

        // ---- pecas da Levanta/Festa na roda, ligadas pelo tempo (unity-setup: Boi no chao 352-382, Levantada 382, garupa 384-416, Festa 416-456)
        readonly List<(GameObject go, double b0, double b1, float blink)> timed = new();

        void TimedProps(Transform arena, Vector3 c)
        {
            timed.Clear();
            GameObject Group(string name, Action<Chunk> fill)
            {
                var root = new GameObject(name).transform; root.SetParent(arena, false);
                var ch = new Chunk { root = root }; fill(ch);
                if (ch.pending.Count == 0) { Destroy(root.gameObject); return null; }
                Finish(ch, FloorMat(), FacadeMat()); root.gameObject.SetActive(false); return root.gameObject;
            }
            void Add(GameObject go, double b0, double b1, float blink = 0) { if (go) timed.Add((go, b0, b1, blink)); }
            var rnd = new Mulberry(3810);
            // anel de 16 velas em volta do Boi caido (r 2,4)
            Add(Group("Levanta_Velas", ch => Put(ch, kit.Get("roda_velas"), Matrix4x4.TRS(c + Vector3.up * 0.14f, Quaternion.identity, Vector3.one))), 352, 416);
            // fitas-vaga-lume subindo entre a roda e o povo
            {   // fitas-vaga-lume subindo entre a roda e o povo: material proprio com luz rolando no tempo (ARTE: _UVScroll + _BeatPhase)
                var e = kit.Get("vagalumes_fita");
                if (e != null)
                {
                    var root = new GameObject("Levanta_Vagalumes").transform; root.SetParent(arena, false);
                    var mat = VagalumeMat();
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI / 2 + 0.4f;
                        var go = Spawn(e, root, Matrix4x4.TRS(c + new Vector3(Mathf.Cos(a) * 10.5f, 0.2f, Mathf.Sin(a) * 10.5f), Quaternion.Euler(0, a * Mathf.Rad2Deg, 0), Vector3.one));
                        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { var arr = r.sharedMaterials; for (int k = 0; k < arr.Length; k++) arr[k] = mat; r.sharedMaterials = arr; r.shadowCastingMode = ShadowCastingMode.Off; }
                        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                        {   // cor de vertice branca: a cor vem da textura (a assada lia como fita oliva)
                            var src = mf.sharedMesh; if (!src || !src.isReadable) continue;
                            if (!whiteMeshes.TryGetValue(src, out var wm) || !wm) { wm = Instantiate(src); var w = new Color[src.vertexCount]; for (int q = 0; q < w.Length; q++) w[q] = Color.white; wm.colors = w; whiteMeshes[src] = wm; }
                            mf.sharedMesh = wm;
                        }
                    }
                    root.gameObject.SetActive(false); Add(root.gameObject, 352, 384);
                }
            }
            // fogos: estouros altos em volta + 2 choroes; piscam no compasso
            GameObject Fogos(string n) => Group(n, ch =>
            {
                for (int i = 0; i < 7; i++) { float a = rnd.Next() * Mathf.PI * 2, r = 8 + rnd.Next() * 12; Put(ch, kit.Get("fogos_estouro"), Matrix4x4.TRS(c + new Vector3(Mathf.Cos(a) * r, 14 + rnd.Next() * 7, Mathf.Sin(a) * r), Quaternion.Euler(rnd.Next() * 360, rnd.Next() * 360, 0), Vector3.one * (3 + rnd.Next() * 1.5f)), flag: i % 5); }
                for (int i = 0; i < 2; i++) { float a = i * Mathf.PI + 1; Put(ch, kit.Get("fogos_chuveiro"), Matrix4x4.TRS(c + new Vector3(Mathf.Cos(a) * 14, 17, Mathf.Sin(a) * 14), Quaternion.identity, Vector3.one * 3)); }
            });
            Add(Fogos("Festa_Fogos_Levantada"), 382, 388, 2);
            Add(Fogos("Festa_Fogos"), 416, 456, 2);
            // serpentinas caindo sobre o povo
            Add(Group("Festa_Serpentinas", ch => { for (int i = 0; i < 14; i++) { float a = rnd.Next() * Mathf.PI * 2, r = 10.5f + rnd.Next() * 3; Put(ch, kit.Get("serpentinas"), Matrix4x4.TRS(c + new Vector3(Mathf.Cos(a) * r, 2.5f + rnd.Next() * 3.5f, Mathf.Sin(a) * r), Quaternion.Euler(0, rnd.Next() * 360, 0), Vector3.one * 1.5f), flag: i % 5); } }), 382, 456);
            if (timed.Count > 0) Debug.Log($"[WorldBuilder] pecas da Levanta/Festa na roda: {timed.Count} grupos");
        }

        Material VagalumeMat() => CachedMat("env_vagalume", () =>
        {
            // tira de 64x4: pontos de luz a cada 8 px sobre 15% (cinza: a cor vem do vertice da fita)
            var t = new Texture2D(64, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "T_Vagalume" };
            var px = new Color32[64 * 4];
            // ARTE: so os pontos desenham (recorte alfa), 2 px a cada 8, verde-amarelo quente #E8F070
            for (int x = 0; x < 64; x++) { bool dot = x % 8 < 2; for (int y = 0; y < 4; y++) px[y * 64 + x] = dot ? new Color32(0xE8, 0xF0, 0x70, 255) : new Color32(0, 0, 0, 0); }
            t.SetPixels32(px); t.Apply(false, true);
            var m = new Material(PsxMaterials.VertexLit(0, 1)) { name = "PSX_Env_Vagalume" };
            m.SetTexture("_BaseMap", t); m.SetFloat("_Unlit", 1); m.SetFloat("_Emission", 1); m.SetFloat("_Cull", 0); m.SetFloat("_Cutoff", 0.5f);
            m.SetVector("_UVScroll", new Vector4(0.25f, 4, 0, 0));
            return m;
        });

        void UpdateTimed()
        {
            if (timed.Count == 0) return;
            var st = Services.Get<StageContext>(); if (st == null) return;
            double sb = st.sb;
            foreach (var (go, b0, b1, blink) in timed)
            {
                if (!go) continue;
                bool on = sb >= b0 && sb < b1 && (blink <= 0 || (sb - b0) % blink < blink * 0.6);
                if (go.activeSelf != on) go.SetActive(on);
            }
        }

        // povo perto da lente some (camera do duelo/grua passa por cima da roda): < nearHideR da camera ou entre a camera e o centro
        public float nearHideR = 4.5f;
        readonly List<(Transform t, Renderer[] r)> nearHide = new();
        [Tooltip("Loga tempo de quadro (media e p95) a cada 2 s com o trecho (diagnostico do custo do povo).")]
        public bool logFrameTime = false;
        readonly List<float> ft = new(); float ftT;
        void FrameStats()
        {
            ft.Add(Time.unscaledDeltaTime * 1000); ftT += Time.unscaledDeltaTime;
            if (ftT < 2) return;
            var st = Services.Get<StageContext>(); ft.Sort(); float sum = 0; foreach (var x in ft) sum += x;
            Debug.Log($"[Quadro] sb{(st != null ? st.sb : -1):0} {(st != null && st.inFight ? "roda" : "rua")} n={ft.Count} media={sum / ft.Count:0.0}ms p95={ft[Mathf.Min(ft.Count - 1, (int)(ft.Count * 0.95f))]:0.0}ms rigs={FindObjectsByType<ActorRig>(FindObjectsSortMode.None).Length}");
            ft.Clear(); ftT = 0;
        }

        void LateUpdate()
        {
            if (logFrameTime) FrameStats();
            var cam = Camera.main; if (!cam) return;
            UpdateHorizon(cam);
            UpdateTimed();
            if (nearHide.Count == 0) return;
            var cp = cam.transform.position;
            for (int i = 0; i < nearHide.Count; i++)
            {
                var (t, rs) = nearHide[i]; if (!t) continue;
                if (rs == null || rs.Length == 0) { rs = t.GetComponentsInChildren<Renderer>(true); nearHide[i] = (t, rs); }
                bool show = (t.position + Vector3.up * 1.1f - cp).sqrMagnitude > nearHideR * nearHideR;
                foreach (var r in rs) if (r && r.enabled != show) r.enabled = show;
            }
        }

        // =====================================================================================================
        // CEU: horizonte de Maceio (env.js buildSky): serra, morros, predios da orla, coqueiros e igreja em silhueta,
        // camada do meio em contraluz (60% do caminho), lagoa em aneis, nuvens e sol/lua. Segue a camera em x/z e troca
        // de cor no corte de clipe. Raios do protoF x0,6 (o far clip da Unity e 260).
        // =====================================================================================================
        [Header("Horizonte")]
        public bool horizon = true;
        [Tooltip("Escala dos raios do protoF (380/345/300/170) para caber no far clip 260.")]
        public float horizonScale = 0.6f;
        [Range(0, 1)] public float horizonFog = 0.3f;
        Transform skyT, sunT; Mesh skyMesh; int[] skyRoles; string skyPal; Color[] skyCols;

        sealed class RoleKit
        {
            public readonly List<Vector3> v = new(); public readonly List<int> r = new(), t = new();
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int role) { int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); for (int k = 0; k < 4; k++) r.Add(role); t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
            public void Tri(Vector3 a, Vector3 b, Vector3 c, int role) { int i = v.Count; v.Add(a); v.Add(b); v.Add(c); for (int k = 0; k < 3; k++) r.Add(role); t.Add(i); t.Add(i + 2); t.Add(i + 1); }
        }

        void BuildHorizon()
        {
            if (!horizon || skyT) return;
            const float TAU = Mathf.PI * 2; float S = horizonScale;
            var B = new RoleKit(); var rnd = new Mulberry(77);
            // P: angulo do protoF (destro, z = sin) -> Unity com Z espelhado
            Vector3 P(float a, float y, float r) => new(Mathf.Cos(a) * r * S, y * S, -Mathf.Sin(a) * r * S);
            void Ring(float r, float az0, float az1, Func<float, float> prof, int role, float yBot)
            {
                int N = Mathf.Max(2, Mathf.CeilToInt((az1 - az0) / 0.02f));
                for (int i = 0; i < N; i++)
                {
                    float a0 = az0 + (az1 - az0) * i / N, a1 = az0 + (az1 - az0) * (i + 1) / N;
                    B.Quad(P(a0, yBot, r), P(a1, yBot, r), P(a1, prof(a1), r), P(a0, prof(a0), r), role);
                }
            }
            float Noise(float a, float f, float s) => Mathf.Sin(a * f + s) * 0.5f + Mathf.Sin(a * f * 2.3f + s * 1.7f) * 0.3f + Mathf.Sin(a * f * 5.1f + s * 0.3f) * 0.2f;
            Ring(380, 0, TAU, a => 26 + 12 * Noise(a, 3, 1.2f), R.far3, -60);   // serra distante
            Ring(345, 0, TAU, a => 9 + 6 * Noise(a, 5, 4.1f), R.far2, -60);     // morros
            const float near = 300;
            for (int i = 0; i < 70; i++)
            {   // predios da orla e caixas d'agua em setores
                float a = rnd.Next() * TAU; bool cluster = Mathf.Sin(a * 2 + 0.7f) > 0.2f;
                if (!cluster && rnd.Next() < 0.6f) continue;
                float w = 0.012f + rnd.Next() * 0.02f, h = cluster ? 14 + rnd.Next() * 34 : 6 + rnd.Next() * 10;
                Ring(near, a, a + w, _ => h, R.far1, -60);
                if (rnd.Next() < 0.3f) Ring(near, a + w * 0.3f, a + w * 0.7f, _ => h + 3, R.far1, h - 1);
            }
            Ring(near + 2, 0, TAU, a => 5 + 3 * Noise(a, 9, 2.2f), R.far1, -60);
            for (int i = 0; i < 46; i++)
            {   // coqueiros no horizonte
                float a = rnd.Next() * TAU, h = 12 + rnd.Next() * 9, lean = (rnd.Next() - 0.5f) * 0.01f, r = near - 4;
                var top = P(a + lean, h, r);
                B.Quad(P(a - 0.0015f, 0, r), P(a + 0.0015f, 0, r), P(a + lean + 0.0012f, h, r), P(a + lean - 0.0012f, h, r), R.far1);
                for (int k = 0; k < 6; k++) { float da = (k - 2.5f) * 0.006f, dy = Mathf.Abs(k - 2.5f) > 1.5f ? -4 : 1.2f; B.Tri(top, P(a + lean + da, h + dy + 0.6f, r), P(a + lean + da * 1.15f, h + dy - 1.4f, r), R.far1); }
            }
            {   // igreja distante (duas torres)
                const float a = 0.35f, r = near - 6;
                B.Quad(P(a - 0.02f, 0, r), P(a + 0.02f, 0, r), P(a + 0.02f, 14, r), P(a - 0.02f, 14, r), R.far1);
                foreach (int sx in new[] { -1, 1 }) { B.Quad(P(a + sx * 0.02f, 0, r), P(a + sx * 0.028f, 0, r), P(a + sx * 0.028f, 24, r), P(a + sx * 0.02f, 24, r), R.far1); B.Tri(P(a + sx * 0.02f, 24, r), P(a + sx * 0.028f, 24, r), P(a + sx * 0.024f, 29, r), R.far1); }
            }
            {   // camada do meio: casario em contraluz com empenas, coqueiros e uma igreja (tira a "parede branca" do fim da rua)
                const float rm = 170; float a = 0;
                while (a < TAU)
                {
                    float w = 0.03f + rnd.Next() * 0.035f, h = 5 + rnd.Next() * 4.5f; bool gab = rnd.Next() < 0.6f;
                    B.Quad(P(a, -5, rm), P(a + w, -5, rm), P(a + w, h, rm), P(a, h, rm), R.far0);
                    if (gab) B.Tri(P(a - 0.003f, h, rm), P(a + w + 0.003f, h, rm), P(a + w / 2, h + w * rm * 0.28f, rm), R.far0);
                    if (rnd.Next() < 0.18f)
                    {
                        float pa = a + w * 0.5f, ph = h + 6 + rnd.Next() * 4; var top = P(pa, ph, rm - 2);
                        B.Quad(P(pa - 0.0016f, h, rm - 2), P(pa + 0.0016f, h, rm - 2), P(pa + 0.0012f, ph, rm - 2), P(pa - 0.0012f, ph, rm - 2), R.far0);
                        for (int k = 0; k < 6; k++) { float da = (k - 2.5f) * 0.0085f, dy = Mathf.Abs(k - 2.5f) > 1.5f ? -2.6f : 0.8f; B.Tri(top, P(pa + da, ph + dy + 0.5f, rm - 2), P(pa + da * 1.2f, ph + dy - 1.1f, rm - 2), R.far0); }
                    }
                    a += w + (rnd.Next() < 0.25f ? 0.02f + rnd.Next() * 0.05f : 0);
                }
                const float ca = 2.2f;
                foreach (int sx in new[] { -1, 1 }) { B.Quad(P(ca + sx * 0.012f, -5, rm), P(ca + sx * 0.028f, -5, rm), P(ca + sx * 0.028f, 17, rm), P(ca + sx * 0.012f, 17, rm), R.far0); B.Tri(P(ca + sx * 0.012f, 17, rm), P(ca + sx * 0.028f, 17, rm), P(ca + sx * 0.02f, 21, rm), R.far0); }
                B.Quad(P(ca - 0.012f, -5, rm), P(ca + 0.012f, -5, rm), P(ca + 0.012f, 12, rm), P(ca - 0.012f, 12, rm), R.far0); B.Tri(P(ca - 0.014f, 12, rm), P(ca + 0.014f, 12, rm), P(ca, 15, rm), R.far0);
            }
            // lagoa: aneis concentricos (5 u abaixo da rua no protoF) + reflexos
            for (int ri = 0; ri < 6; ri++)
            {
                float r0 = ri == 0 ? 0 : 20 * Mathf.Pow(1.75f, ri - 1), r1 = 20 * Mathf.Pow(1.75f, ri);
                for (int i = 0; i < 24; i++)
                {
                    float a0 = i / 24f * TAU, a1 = (i + 1) / 24f * TAU;
                    float wy = -5f / S;   // a lagoa fica 5 u abaixo da rua (sem escala: a laje dos telhados desce a -3)
                    if (ri == 0) B.Tri(P(0, wy, 0), P(a1, wy, r1), P(a0, wy, r1), R.water); else B.Quad(P(a0, wy, r0), P(a1, wy, r0), P(a1, wy, r1), P(a0, wy, r1), R.water);
                }
            }
            for (int i = 0; i < 60; i++)
            {
                float a = rnd.Next() * TAU, rr = (40 + rnd.Next() * 220) * S, l = (2 + rnd.Next() * 5) * S; var c = new Vector3(Mathf.Cos(a) * rr, -5f + 0.02f, -Mathf.Sin(a) * rr);
                B.Quad(c + new Vector3(-l, 0, -0.15f), c + new Vector3(-l, 0, 0.15f), c + new Vector3(l, 0, 0.15f), c + new Vector3(l, 0, -0.15f), R.waterL);
            }
            for (int i = 0; i < 14; i++)
            {   // nuvens em 3 camadas
                float a = rnd.Next() * TAU, el = 0.06f + rnd.Next() * 0.16f, r = 390, w = 0.06f + rnd.Next() * 0.1f, y0 = Mathf.Tan(el) * r, hh = 5 + rnd.Next() * 6;
                for (int k = 0; k < 3; k++)
                {
                    float ww = w * (1 - k * 0.28f), yy = y0 + k * hh * 0.45f, ox = (rnd.Next() - 0.5f) * w * 0.4f;
                    B.Quad(P(a + ox - ww / 2, yy, r), P(a + ox + ww / 2, yy, r), P(a + ox + ww / 2, yy + hh * 0.6f, r), P(a + ox - ww / 2, yy + hh * 0.6f, r), k == 0 ? R.cloudS : R.cloud);
                }
            }
            skyT = new GameObject("Horizonte").transform; skyT.SetParent(transform, false);
            skyMesh = new Mesh { name = "horizonte", indexFormat = IndexFormat.UInt32 };
            skyMesh.SetVertices(B.v); skyMesh.SetTriangles(B.t, 0);
            var nn = new Vector3[B.v.Count]; for (int i = 0; i < nn.Length; i++) nn[i] = Vector3.up; skyMesh.normals = nn;
            skyMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000);
            skyRoles = B.r.ToArray(); skyCols = new Color[skyRoles.Length];
            var mat = CachedMat("env_horizonte", () => { var m = new Material(PsxMaterials.VertexLit(0, 0)) { name = "PSX_Env_Horizonte" }; m.SetFloat("_Cull", 0); m.SetFloat("_Unlit", 1); m.SetFloat("_FogK", horizonFog); return m; });
            MeshKit.Spawn("Silhuetas", skyMesh, mat, skyT);
            // sol / lua: disco + halo, girado para o azimute da paleta
            var Sb = new RoleKit();
            for (int i = 0; i < 12; i++)
            {
                float a0 = i / 12f * TAU, a1 = (i + 1) / 12f * TAU;
                Sb.Tri(Vector3.zero, new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0), new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0), R.sun);
                Sb.Quad(new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0.01f), new Vector3(Mathf.Cos(a0) * 1.5f, Mathf.Sin(a0) * 1.5f, 0.01f), new Vector3(Mathf.Cos(a1) * 1.5f, Mathf.Sin(a1) * 1.5f, 0.01f), new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0.01f), R.sunL);
            }
            var sm = new Mesh { name = "sol" }; sm.SetVertices(Sb.v); sm.SetTriangles(Sb.t, 0); sm.bounds = new Bounds(Vector3.zero, Vector3.one * 10);
            sunRoles = Sb.r.ToArray(); sunMesh = sm;
            sunT = MeshKit.Spawn("Sol", sm, mat, skyT).transform;
            skyPal = null;
            SetLayer(skyT);
        }
        Mesh sunMesh; int[] sunRoles;

        void UpdateHorizon(Camera cam)
        {
            if (!skyT) return;
            var cp = cam.transform.position; skyT.position = new Vector3(cp.x, 0, cp.z);
            var st = Services.Get<StageContext>();
            string id = st != null ? (st.mode == StageContext.Mode.Title ? "apito" : ClipAt(st.sb)) : "cortejo";
            if (id == skyPal) return;
            skyPal = id; string keep = palId; PalId(id);
            for (int i = 0; i < skyRoles.Length; i++) skyCols[i] = Col(skyRoles[i]);
            skyMesh.colors = skyCols;
            var sc = new Color[sunRoles.Length]; for (int i = 0; i < sc.Length; i++) sc[i] = Col(sunRoles[i]); sunMesh.colors = sc;
            if (palDir.TryGetValue(id, out var sd))
            {   // env.js:867: azimute (0 = +x, 90 = +z destro), elevacao, tamanho; r 395
                float a = sd.x * Mathf.Deg2Rad, e = sd.y * Mathf.Deg2Rad, r = 395 * horizonScale;
                sunT.localPosition = new Vector3(Mathf.Cos(a) * Mathf.Cos(e) * r, Mathf.Sin(e) * r, -Mathf.Sin(a) * Mathf.Cos(e) * r);
                sunT.localScale = Vector3.one * sd.z * horizonScale;
                sunT.rotation = Quaternion.LookRotation(sunT.localPosition.normalized, Vector3.up);
            }
            if (keep != null) PalId(keep);
        }

        // variantes do povo (unity-assets: mesmo contrato do povo.glb); sem a peca no kit cai no povo comum
        GameObject CrowdModel(EnvKitSO.Entry povo, string variant)
        {
            if (variant != null) { var v = kit.Get(variant); if (v != null && v.prefab) return v.prefab; }
            return povo != null ? povo.prefab : null;
        }

        ActorRig MakeCrowd(Transform parent, Vector3 p, Vector3 c, int row, int i, GameObject model)
        {
            var go = new GameObject("Povo_" + row + "_" + i); go.SetActive(false);   // o Awake (EnsureBuilt) so roda depois do modelo
            go.transform.SetParent(parent, false);
            uint hh = (uint)(i * 2654435761u ^ (uint)(row * 40503)); float jit = 0.92f + (hh % 1000) / 1000f * 0.16f;   // altura variada +-8%
            go.transform.localScale = Vector3.one * (crowdScale + row * 0.05f) * jit;
            var rig = go.AddComponent<ActorRig>(); rig.kind = ActorRig.Kind.Povo; rig.model = model;
            rig.tint = Color.Lerp(Color.white, Chita[(i + row) % Chita.Length].gamma, 0.35f);   // cor de material: sRGB
            rig.DanceIdle = "pisada"; rig.Speed01 = 0.5f;
            var f = c - p; f.y = 0;
            rig.SetPose(p, f.normalized, 0, 0, 0);
            go.SetActive(true);
            return rig;
        }

        // coreto octogonal (env.js:730-734)
        void Coreto(MeshKit B, Vector3 c)
        {
            Vector3 P(float rr, float aa, float y) => new(c.x + Mathf.Cos(aa) * rr, c.y + y, c.z + Mathf.Sin(aa) * rr);
            for (int i = 0; i < 8; i++)
            {
                float a0 = i * Mathf.PI * 2 / 8, a1 = (i + 1) * Mathf.PI * 2 / 8;
                var outV = new Vector3(Mathf.Cos((a0 + a1) / 2), 0, Mathf.Sin((a0 + a1) / 2));
                Q(B, P(3.2f, a0, 0.1f), P(3.2f, a1, 0.1f), P(3.2f, a1, 0.8f), P(3.2f, a0, 0.8f), i % 2 == 1 ? R.trim : R.trimS, outV);
                T(B, P(0, 0, 0.8f), P(3.2f, a0, 0.8f), P(3.2f, a1, 0.8f), R.walk, Vector3.up);
                BoxF(B, Frame(P(2.9f, a0, 0), new Vector3(-Mathf.Cos(a0), 0, -Mathf.Sin(a0))), -0.1f, 0.1f, 0.8f, 3.3f, -0.1f, 0.1f, f: R.trim, l: R.trimS, r: R.trimS, b: R.trimS);
                T(B, P(3.5f, a0, 3.3f), P(3.5f, a1, 3.3f), P(0, 0, 4.9f), i % 2 == 1 ? R.roof : R.roofS, outV + Vector3.up);
                Q(B, P(3.5f, a0, 3.1f), P(3.5f, a1, 3.1f), P(3.5f, a1, 3.3f), P(3.5f, a0, 3.3f), R.roofE, outV);
            }
        }

        // =====================================================================================================
        // SEM KIT: cenario provisorio procedural (versao anterior)
        // =====================================================================================================
        void BuildFallback(double sb0, double sb1, IList<SetPieceDef> setPieces)
        {
            float tb0 = Mathf.Max(0, (float)map.TB(sb0) - 6), tb1 = Mathf.Min(tr.TbEnd - 1, (float)map.TB(sb1) + 10);
            SetPieceDef tun = null; foreach (var s in setPieces) if (s.id == "bandeirinhas") tun = s;
            float tunA = tun != null ? (float)map.TB(tun.b0) : -1, tunB = tun != null ? (float)map.TB(tun.b1) : -1;
            var mat = PsxMaterials.VertexLit(0, 1);
            var matFacade = PsxMaterials.VertexLit(0.6f, 1);
            for (float a = tb0; a < tb1; a += chunkTb)
            {
                float b = Mathf.Min(tb1, a + chunkTb);
                var ground = new MeshKit(); var houses = new MeshKit(); var props = new MeshKit();
                FbRoad(ground, a, b);
                FbHouses(houses, a, b);
                FbPoles(props, a, b, tunA, tunB);
                var root = new GameObject($"Rua_tb{a:000}").transform; root.SetParent(transform, false);
                MeshKit.Spawn("Chao", ground.Build("chao"), mat, root);
                MeshKit.Spawn("Casario", houses.Build("casario"), matFacade, root);
                MeshKit.Spawn("Postes", props.Build("postes"), mat, root);
            }
            FbObstacles();
        }

        void FbRoad(MeshKit k, float a, float b)
        {
            const float step = 0.5f, HW = TrackSampler.HW;
            for (float t = a; t < b - 1e-3f; t += step)
            {
                var s0 = tr.Sample(t); var s1 = tr.Sample(t + step);
                bool odd = Mathf.FloorToInt(t) % 2 == 1;
                Color pedra = odd ? H("#5a5560") : H("#4b4752"), calc = odd ? H("#C9B9A0") : H("#B8A88E"), meio = H("#3E3A45");
                Vector3 y15 = Vector3.up * 0.15f, y32 = Vector3.up * 0.32f;
                for (int i = 0; i < 4; i++)
                {
                    float x0 = -HW + i * HW / 2, x1 = x0 + HW / 2;
                    k.QuadToward(s0.Lateral(x0) + y15, s0.Lateral(x1) + y15, s1.Lateral(x1) + y15, s1.Lateral(x0) + y15, (i == 1 || i == 2) && Mathf.FloorToInt(t * 2) % 4 == 0 ? meio : pedra, Vector3.up);
                }
                foreach (var sd in new[] { -1, 1 })
                {
                    float xi = sd * HW, xo = sd * (HW + 1.6f);
                    k.QuadToward(s0.Lateral(xi) + y32, s0.Lateral(xo) + y32, s1.Lateral(xo) + y32, s1.Lateral(xi) + y32, calc, Vector3.up);
                    k.QuadToward(s0.Lateral(xi) + y15, s0.Lateral(xi) + y32, s1.Lateral(xi) + y32, s1.Lateral(xi) + y15, calc * 0.8f, -s0.side * sd);
                }
                if (s0.pos.y > 0.4f && Mathf.FloorToInt(t * 2) % 2 == 0)
                    foreach (var sd in new[] { -1, 1 }) k.Box(s0.Lateral(sd * (HW + 0.9f)) - Vector3.up * (s0.pos.y * 0.5f - 0.15f), new Vector3(0.5f, s0.pos.y, 0.5f), H("#8a6a4a"));
            }
            for (float t = a; t < b - 1e-3f; t += 2)
            {
                var s0 = tr.Sample(t); var s1 = tr.Sample(Mathf.Min(b, t + 2));
                foreach (var sd in new[] { -1, 1 })
                {
                    Vector3 Fl(TrackFrame f, float x) { var p = f.Lateral(x); p.y = Mathf.Min(0, f.pos.y); return p; }
                    float a0 = sd * (HW + 1.6f), a1 = sd * 40;
                    k.QuadToward(Fl(s0, a0), Fl(s0, a1), Fl(s1, a1), Fl(s1, a0), H("#2E2A55"), Vector3.up);
                }
            }
        }

        void FbHouses(MeshKit k, float a, float b)
        {
            foreach (var sd in new[] { -1, 1 })
            {
                float t = a + (float)rng.NextDouble() * 0.5f;
                while (t < b)
                {
                    float w = 4 + (float)rng.NextDouble() * 3, h = 4 + (float)rng.NextDouble() * 3.2f, d = 5;
                    float dt = w / TrackSampler.UnitsPerTb;
                    var f = tr.Sample(t + dt * 0.5f);
                    float baseY = Mathf.Min(0.32f, f.pos.y + 0.32f);
                    var ctr = f.pos + f.side * sd * (TrackSampler.HW + 1.6f + d * 0.5f);
                    ctr.y = baseY + h * 0.5f;
                    var rot = Quaternion.LookRotation(-f.side * sd, Vector3.up);
                    Color c = Casas[rng.Next(Casas.Length)];
                    k.Push(Matrix4x4.TRS(ctr, rot, Vector3.one));
                    k.Box(Vector3.zero, new Vector3(w - 0.15f, h, d), c, 1.0f, 0.7f);
                    k.Box(new Vector3(0, h * 0.5f + 0.25f, -d * 0.5f + 0.15f), new Vector3(w - 0.1f, 0.5f, 0.3f), c * 1.12f);
                    k.Box(new Vector3(0, h * 0.5f - 0.05f, -d * 0.5f - 0.02f), new Vector3(w - 0.1f, 0.12f, 0.06f), H("#F1E6CC"));
                    float doorX = ((float)rng.NextDouble() - 0.5f) * (w - 2.2f);
                    k.Box(new Vector3(doorX, -h * 0.5f + 1.05f, -d * 0.5f - 0.03f), new Vector3(1.0f, 2.1f, 0.06f), H("#1F3B32"));
                    int nw = Mathf.Max(1, Mathf.FloorToInt((w - 1.5f) / 1.6f));
                    for (int i = 0; i < nw; i++)
                    {
                        float wx = -w * 0.5f + 1.1f + i * (w - 2.2f) / Mathf.Max(1, nw - 1);
                        if (Mathf.Abs(wx - doorX) < 1.0f) continue;
                        k.Box(new Vector3(wx, -h * 0.5f + 1.5f, -d * 0.5f - 0.03f), new Vector3(0.8f, 1.1f, 0.06f), rng.NextDouble() < 0.5 ? H("#163E4E") : H("#2E7480"));
                        if (h > 5.2f) k.Box(new Vector3(wx, -h * 0.5f + 3.8f, -d * 0.5f - 0.03f), new Vector3(0.7f, 0.9f, 0.06f), H("#163E4E"));
                    }
                    k.Reset();
                    t += dt + 0.05f + (float)rng.NextDouble() * 0.25f;
                }
            }
        }

        void FbPoles(MeshKit k, float a, float b, float tunA, float tunB)
        {
            const float HW = TrackSampler.HW;
            for (float t = Mathf.Ceil(a * 2) / 2; t < b; t += 0.5f)
            {
                bool tun = t >= tunA && t < tunB;
                if (!tun && Mathf.Abs(t % 2) > 0.01f) continue;
                var s = tr.Sample(t);
                if (Mathf.RoundToInt(t * 2) % 4 == 0)
                    foreach (var sd in new[] { -1, 1 }) k.Box(s.Lateral(sd * (HW + 0.8f)) + Vector3.up * 1.95f, new Vector3(0.16f, 3.6f, 0.16f), H("#343B42"));
                float hgt = tun ? 2.4f : 3.4f; const int K = 9;
                var rot = Quaternion.LookRotation(s.tangent, Vector3.up);
                for (int q = 0; q < K; q++)
                {
                    float u = (q + 0.5f) / K, x = (u - 0.5f) * 2 * (HW + 0.8f);
                    var p = s.Lateral(x) + Vector3.up * (hgt - Mathf.Sin(u * Mathf.PI) * 0.45f);
                    var c = Chita[(q + Mathf.RoundToInt(t * 2)) % Chita.Length];
                    k.Push(Matrix4x4.TRS(p, rot, Vector3.one));
                    k.Tri(new Vector3(-0.17f, 0, 0), new Vector3(0.17f, 0, 0), new Vector3(0, -0.4f, 0), c);
                    k.Tri(new Vector3(0.17f, 0, 0), new Vector3(-0.17f, 0, 0), new Vector3(0, -0.4f, 0), c * 0.8f);
                    k.Reset();
                }
            }
        }

        void FbObstacles()
        {
            if (chart == null) return;
            var mat = PsxMaterials.VertexLit(0, 1);
            foreach (var o in chart.obst)
            {
                if (o.kind == "masc") continue;
                float tb = (float)map.TB(o.b);
                var s = tr.Sample(tb);
                var k = new MeshKit();
                k.Push(Matrix4x4.TRS(s.Lateral(o.x) + Vector3.up * 0.15f, Quaternion.LookRotation(s.tangent, Vector3.up), Vector3.one));
                switch (o.kind)
                {
                    case "banco":
                        k.Box(new Vector3(0, 0.45f, 0), new Vector3(o.w * 2, 0.12f, 0.6f), H("#8E4436"));
                        k.Box(new Vector3(0, 0.8f, 0.27f), new Vector3(o.w * 2, 0.5f, 0.08f), H("#C26A44"));
                        foreach (var sx in new[] { -0.7f, 0.7f }) k.Box(new Vector3(sx * o.w, 0.2f, 0), new Vector3(0.1f, 0.4f, 0.5f), H("#3A1E16"));
                        break;
                    case "varal":
                        foreach (var sd in new[] { -1, 1 }) k.Box(new Vector3(sd * (TrackSampler.HW + 0.5f), 0.6f, 0), new Vector3(0.12f, 1.2f, 0.12f), H("#5A3424"));
                        k.Box(new Vector3(0, 0.95f, 0), new Vector3(TrackSampler.HW * 2 + 1, 0.04f, 0.04f), H("#F1E6CC"));
                        for (int i = 0; i < 7; i++) k.Box(new Vector3(-3f + i, 0.7f, 0), new Vector3(0.55f, 0.5f, 0.03f), Chita[i % Chita.Length]);
                        break;
                    case "platibanda":
                        k.Box(new Vector3(0, 0.35f, 0), new Vector3(TrackSampler.HW * 2, 0.7f, 0.4f), H("#E8A86A"));
                        k.Box(new Vector3(0, 0.75f, 0), new Vector3(TrackSampler.HW * 2 + 0.2f, 0.12f, 0.5f), H("#F1E6CC"));
                        break;
                    default:
                        k.Box(new Vector3(0, 0.5f, 0), new Vector3(o.w * 2, 1f, 1f), H("#8F7A6E"));
                        break;
                }
                MeshKit.Spawn($"Obst_{o.kind}_{o.b}", k.Build(o.kind), mat, transform);
            }
        }

        /// <summary>A roda provisoria: chao de terra batida, 8 postes no raio 12,5 com lanternas e fios, e o povo em volta.</summary>
        void ArenaFallback(Vector3 c, List<ActorRig> crowd)
        {
            var k = new MeshKit();
            k.Cylinder(c + Vector3.down * 0.05f, 0.2f, 16, 16, 24, H("#8F7A6E"), true);
            k.Cylinder(c + Vector3.up * 0.15f, 0.02f, 9.5f, 9.5f, 24, H("#B79F86"), true);
            for (int i = 0; i < 8; i++)
            {
                float a = (22.5f + i * 45) * Mathf.Deg2Rad; var p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 12.5f;
                k.Box(p + Vector3.up * 2.4f, new Vector3(0.22f, 4.8f, 0.22f), H("#343B42"));
                k.Box(p + Vector3.up * 4.6f, new Vector3(0.35f, 0.45f, 0.35f), H("#FFC86B"));
                float a2 = (22.5f + (i + 3) * 45) * Mathf.Deg2Rad; var p2 = c + new Vector3(Mathf.Cos(a2), 0, Mathf.Sin(a2)) * 12.5f;
                for (int q = 1; q < 14; q++)
                {
                    float u = q / 14f; var fp = Vector3.Lerp(p, p2, u) + Vector3.up * (4.4f - Mathf.Sin(u * Mathf.PI) * 0.8f);
                    var rot = Quaternion.LookRotation(p2 - p, Vector3.up);
                    k.Push(Matrix4x4.TRS(fp, rot, Vector3.one));
                    k.Tri(new Vector3(0, 0, -0.17f), new Vector3(0, 0, 0.17f), new Vector3(0, -0.4f, 0), Chita[(q + i) % Chita.Length]);
                    k.Tri(new Vector3(0, 0, 0.17f), new Vector3(0, 0, -0.17f), new Vector3(0, -0.4f, 0), Chita[(q + i) % Chita.Length] * 0.8f);
                    k.Reset();
                }
            }
            var arena = new GameObject("Roda").transform; arena.SetParent(transform, false);
            MeshKit.Spawn("Chao_Roda", k.Build("roda"), PsxMaterials.VertexLit(0, 1), arena);
            MeshKit.Spawn("Lanternas_Brilho", FbLampGlow(c), PsxMaterials.Lit(Color.white, 1), arena);
            for (int ring = 0; ring < 2; ring++)
            {
                int n = ring == 0 ? 22 : 30; float r = ring == 0 ? 13.6f : 15.2f;
                for (int i = 0; i < n; i++)
                {
                    float a = (i + ring * 0.5f) * Mathf.PI * 2 / n; var p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                    crowd.Add(MakeCrowd(arena, p, c, ring, i, null));
                }
            }
            SetLayer(arena);
        }

        Mesh FbLampGlow(Vector3 c)
        {
            var k = new MeshKit();
            for (int i = 0; i < 8; i++) { float a = (22.5f + i * 45) * Mathf.Deg2Rad; var p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 12.5f; k.Box(p + Vector3.up * 4.6f, new Vector3(0.25f, 0.32f, 0.25f), H("#FFE2A0")); }
            return k.Build("lanternas");
        }
    }
}
