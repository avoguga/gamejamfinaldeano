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
        [Tooltip("Igreja do largo livre: sem casa na frente dela (+-tb).")]
        public float churchGapTb = 2.4f;

        TrackSampler tr;
        RunChart chart;
        Rhythm.TrackBeatMap map;
        System.Random rng = new(91823);
        static Color H(string h) => LBMath.Hex(h);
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
                groundS = 56, glassD = 57, stone = 58, stoneS = 59, shutAS = 60, shutBS = 61, baseS = 62, sunL = 63, pool = 64, poolE = 65, roadS = 66;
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
                    if (ec != null) foreach (var kv in ec) { var p = kv.Value.AsObj(); if (p != null) { palCache[kv.Key] = BakePal(p); palMeta[kv.Key] = Meta(p); } }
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
            var tint = H(G("tint") ?? "#4A4778"); float kk = (float)p.Num("k", 0.36);
            Color Sh(string h, float k) { var x = H(h); return new Color((x.r + (tint.r - x.r) * k) * 0.94f, (x.g + (tint.g - x.g) * k) * 0.94f, (x.b + (tint.b - x.b) * k) * 0.94f, 1); }
            void Set(int i, string h) { if (h != null) o[i] = H(h); }
            void SetS(int i, string h, float k) { if (h != null) o[i] = Sh(h, k); }
            void SetM(int i, string a, string b, float k) { if (a != null && b != null) { var c = Color.Lerp(H(a), H(b), k); c.a = 1; o[i] = c; } }
            string road = G("road"), roadJ = G("roadJ"), walk = G("walk"), trim = G("trim"), roof = G("roof"), wood = G("wood"), shutA = G("shutA"), shutB = G("shutB");
            string glass = G("glass"), bas = G("base"), leaf = G("leaf"), ground = G("ground"), laje = G("laje"), tank = G("tank"), churchW = G("churchW"), stone = G("stone"), pool = G("pool");
            Set(R.road, road); Set(R.roadJ, roadJ); SetM(R.roadS, road, roadJ, 0.55f); SetS(R.gutter, road, kk * 0.5f); Set(R.curb, G("curb")); Set(R.walk, walk); SetS(R.walkJ, walk, kk * 0.35f);
            Set(R.trim, trim); SetS(R.trimS, trim, kk); Set(R.roof, roof); SetS(R.roofS, roof, kk * 0.55f); SetS(R.roofE, roof, 0.75f);
            Set(R.wood, wood); SetS(R.woodS, wood, kk); Set(R.shutA, shutA); Set(R.shutB, shutB); SetS(R.shutAS, shutA, kk); SetS(R.shutBS, shutB, kk);
            Set(R.glass, glass); Set(R.glassD, G("glassD") ?? glass); Set(R.@base, bas); SetS(R.baseS, bas, kk);
            Set(R.leaf, leaf); SetS(R.leafS, leaf, kk); Set(R.trunk, G("trunk")); Set(R.metal, G("metal")); Set(R.water, G("water")); Set(R.waterL, G("waterL"));
            Set(R.ground, ground); SetS(R.groundS, ground, kk); Set(R.far1, G("far1")); Set(R.far2, G("far2")); Set(R.far3, G("far3"));
            Set(R.cloud, G("cloud")); Set(R.sun, G("sun")); Set(R.@string, G("string")); Set(R.lantern, G("lantern"));
            Set(R.laje, laje); SetS(R.lajeS, laje, kk); Set(R.tank, tank); SetS(R.tankS, tank, kk);
            Set(R.pool, pool ?? road); if (pool != null) SetM(R.poolE, pool, road, 0.5f); else Set(R.poolE, road);
            Set(R.churchW, churchW); Set(R.churchT, G("churchT")); SetS(R.churchS, churchW, kk); Set(R.stone, stone); SetS(R.stoneS, stone, kk);
            var walls = p.Get("walls").AsList();
            for (int i = 0; i < walls.Count && i < 6; i++) { var h = walls[i] as string; Set(R.wall + i, h); SetS(R.wallS + i, h, kk); }
            var flags = p.Get("flags").AsList();
            for (int i = 0; i < flags.Count && i < 5; i++) Set(R.flag + i, flags[i] as string);
            return o;
        }

        static string ClipAt(double sb) => sb < 16 ? "apito" : sb < 48 ? "cortejo" : sb < 80 ? "tunel" : sb < 96 ? "telhados" : sb < 128 ? "boi" : sb < 160 ? "corre" : sb < 192 ? "mirante" : "embaixada";

        Color[] pal; string palId;

        // luz do clipe (env.js setClip: uLit/uLK): noite = lampioes quentes sobre a base escurecida; dia = sombra das casas
        struct PalLight { public bool moon; public Color lit; public float litK, shK; public Vector3 sun; public float sunEl; }
        static readonly Dictionary<string, PalLight> palMeta = new();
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
            return m;
        });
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

        Material PatFloorMat(int pat) => CachedMat($"env_chao_p{pat}_{kit.groundAffine:0.00}", () =>
        {
            var m = new Material(FloorMat()) { name = "PSX_Env_Chao_p" + pat };
            var tex = kit.Pattern(pat);
            if (tex) { m.SetTexture("_BaseMap", tex); float g = 1f / kit.Mean(pat); m.SetColor("_BaseColor", new Color(g, g, g, 1)); }
            return m;
        });

        sealed class Chunk { public float tb0, tb1; public Transform root; public readonly MeshKit ground = new(); public readonly FloorKit floor = new(); public readonly List<CombineInstance> env = new(), foliage = new(); }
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
        Mesh Variant(Mesh src, int wall, int flag, bool dark)
        {
            if (!src || !src.isReadable) return src;
            var key = (src, palId, wall, flag, dark);
            if (variants.TryGetValue(key, out var m) && m) return m;
            int n = src.vertexCount;
            var cols = new List<Color>(n); src.GetColors(cols);
            if (cols.Count != n) { cols.Clear(); for (int i = 0; i < n; i++) cols.Add(Color.white); }
            var uv1 = new List<Vector2>(n); src.GetUVs(1, uv1);
            if (uv1.Count == n && pal != null)
                for (int i = 0; i < n; i++)
                {
                    int r = Remap(Mathf.RoundToInt(uv1[i].y * 255), wall, flag, dark);
                    if (r >= 0 && r < pal.Length && pal[r].a > 0) cols[i] = pal[r];
                }
            var uv2 = new List<Vector2>(n); src.GetUVs(2, uv2);
            if (uv2.Count == n)   // TEXCOORD_2.x = sombra/AO assada (0,5 neutro; env.js canal g): so escurece (a luz quente de lampiao fica para a noite)
                for (int i = 0; i < n; i++) { float k = Mathf.Lerp(0.58f, 1f, Mathf.Clamp01(uv2[i].x * 2)); var c = cols[i]; cols[i] = new Color(c.r * k, c.g * k, c.b * k, c.a); }
            m = Instantiate(src); m.name = $"{src.name}_{palId}_{wall}{flag}{(dark ? "d" : "")}";
            m.SetColors(cols);
            variants[key] = m; return m;
        }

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

        /// <summary>Poe uma peca do kit no pedaco: entra na malha combinada (ou instancia, se a malha nao for legivel).</summary>
        void Put(Chunk ch, EnvKitSO.Entry e, Matrix4x4 m, int wall = 0, int flag = 0, bool dark = false, bool foliage = false)
        {
            if (e == null || !e.prefab) return;
            if (diagPut) { var bb = new Bounds(m.MultiplyPoint3x4((e.boundsMin + e.boundsMax) * 0.5f), Vector3.zero); for (int i = 0; i < 8; i++) bb.Encapsulate(m.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? e.boundsMin.x : e.boundsMax.x, (i & 2) == 0 ? e.boundsMin.y : e.boundsMax.y, (i & 4) == 0 ? e.boundsMin.z : e.boundsMax.z))); diagList.Add((e.id, bb)); }
            var ps = Parts(e.prefab);
            bool ok = ps.Count > 0; foreach (var p in ps) if (!p.mesh.isReadable) ok = false;
            if (ok)
            {
                foreach (var (mesh, rel) in ps)
                {
                    var v = Variant(mesh, wall, flag, dark);
                    for (int s = 0; s < v.subMeshCount; s++) (foliage ? ch.foliage : ch.env).Add(new CombineInstance { mesh = v, subMeshIndex = s, transform = m * rel });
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
                T(k, p - dir * hw, p + dir * hw, p + Vector3.down * size * 1.15f, cols[(i + phase) % cols.Length], perp);
            }
        }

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
            jb0 = TB(jumpSb);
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
            Church(tb0, tb1);
            Largo(tb0, tb1);
            LampPosts(tb0, tb1);
            Arches(tb0, tb1);
            ObstaclesKit();
            var gm = FloorMat(); var em = FacadeMat();
            foreach (var c in chunks) Finish(c, gm, em);
            if (diagPut)
            {   // DIAG temporario: pecas do kit que contem a camera de perseguicao (pista real, recuo 10,6, altura 3,5)
                var seen = new HashSet<int>();
                for (float tb = 3; tb < tr.TbEnd; tb += 0.25f)
                {
                    var cp = tr.Sample(tb - 10.6f / 4).pos + Vector3.up * 3.5f;
                    for (int i = 0; i < diagList.Count; i++)
                    {
                        var b2 = diagList[i].b; b2.Expand(1f);
                        if (b2.Contains(cp) && seen.Add(i)) Debug.Log($"[DiagCam] tb{tb:0.0} {diagList[i].id} c={diagList[i].b.center} size={diagList[i].b.size}");
                    }
                }
                diagList.Clear();
            }
        }

        void Finish(Chunk c, Material groundMat, Material envMat)
        {
            if (c.ground.VertexCount > 0) MeshKit.Spawn("Chao", c.ground.Build("chao"), groundMat, c.root);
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

        // coqueiros: cor assada pura (como o protoF), dos dois lados, sem gouraud
        Material FoliageMat() => CachedMat($"env_folha_{kit.facadeAffine:0.00}", () =>
        {
            var m = new Material(PsxMaterials.VertexLit(kit.facadeAffine, 1)) { name = "PSX_Env_Folha" };
            m.SetFloat("_Cull", 0); m.SetFloat("_Unlit", 1);
            return m;
        });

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
        static bool diagPut = false; /* liga o [DiagCam] */ readonly List<(string id, Bounds b)> diagList = new();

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
                    FloorQ(ch, a, b, g0, sd * fa, g0, sd * fb, 0.16f, 0, wr, 2);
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

        static readonly string[] HouseMix = { "casa_porta", "casa_meia", "casa_meia", "casa_sobrado", "casa_orn", "casa_porta", "casa_azulejo", "sobrado3", "casa_azulejo", "casa_esquina" };   // env.js:233 + pecas novas (unity-assets)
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
            while (cur < total - 3)
            {
                var e = House(HouseMix[Mathf.Min(HouseMix.Length - 1, (int)(rnd.Next() * HouseMix.Length))]);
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
                int since = 0;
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
                            Put(ch, e, HouseM(e, o, h.inward, h.w), wall: (int)(h.rnd.Next() * 6));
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
                    Put(ch, h.e, HouseM(h.e, pg, h.inward, h.w), wall: (int)(h.rnd.Next() * 6));
                    if (h.rnd.Next() < 0.55f)
                    {   // fileira de tras: telhados mais altos, em sombra (profundidade)
                        var bk = House("casa_meia");
                        var Fh = Frame(pg, h.inward);
                        var o = L(Fh, (h.rnd.Next() - 0.5f) * 1.2f, 0, -h.e.depth - 1.5f);
                        float top = h.e.height + 0.8f + h.rnd.Next() * 2.2f;
                        Put(ch, bk, HouseM(bk, o, h.inward, h.w, top / Mathf.Max(1, bk.height)), wall: h.idx % 6, dark: true);
                    }
                });
            }
        }

        // igreja do largo + coqueiros e postes em volta (env.js:565-571)
        void Church(float tb0, float tb1)
        {
            float tbc = zDuel + 7;
            if (tbc < tb0 || tbc > tb1) return;
            var s = sp.At(tbc); var ch = ChunkOf(tbc); PalAt(tbc);
            var c = s.pos - s.side * (FrontD(tbc, -1) + 13); c.y = s.g;
            var e = kit.Get("igreja");
            if (e != null) Put(ch, e, Matrix4x4.TRS(c, Quaternion.LookRotation(s.side, Vector3.up) * Quaternion.Euler(0, e.yawOffset, 0), Vector3.one));
            foreach (int k in new[] { -1, 1 }) Palm(ch, c + s.tan * (k * 9) + s.side * 3.5f, 7.5f, Quaternion.AngleAxis(-k * 23f, Vector3.up) * s.side);
            foreach (int k in new[] { -1, 1 })
            {
                var q = c + s.tan * (k * 5.5f) + s.side * 5.5f; q.y += 0.16f;
                Post(ch, q, s.side);
            }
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
                    prev = q;
                }
            }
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
                var e = (k % 4 == 0 ? portal : band) ?? band ?? portal;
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
                        SpawnProp(e, parent, Matrix4x4.TRS(pos, across, new Vector3(o.w * 2 / Mathf.Max(0.2f, e.width), 1, 1))).name = $"Obst_banco_{o.b}";
                        continue;
                    case "carroca" when (e = kit.Get("carroca")) != null:
                        {
                            float wz = Mathf.Max(0.2f, e.boundsMax.z - e.boundsMin.z);
                            SpawnProp(e, parent, Matrix4x4.TRS(pos, along, Vector3.one * Mathf.Clamp(o.w * 2 / wz, 0.8f, 1.4f))).name = $"Obst_carroca_{o.b}";
                            continue;
                        }
                    case "cesto" when (e = kit.Get("cesto")) != null:
                        SpawnProp(e, parent, Matrix4x4.TRS(pos, across, Vector3.one * Mathf.Clamp(o.w * 2 / Mathf.Max(0.2f, e.width), 0.8f, 1.6f))).name = $"Obst_cesto_{o.b}";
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
                        for (int i = 0; i < 13; i++)
                        {
                            float z = -3.6f + i * 0.6f; var c = Col(R.flag + i % 5);
                            k.Tri(new Vector3(z - 0.2f, 1.0f, 0), new Vector3(z + 0.2f, 1.0f, 0), new Vector3(z, 0.66f, 0), c);
                            k.Tri(new Vector3(z + 0.2f, 1.0f, 0), new Vector3(z - 0.2f, 1.0f, 0), new Vector3(z, 0.66f, 0), c * 0.85f);
                        }
                        kl.Box(new Vector3(0, 1.05f, 0), new Vector3(8.2f, 0.07f, 0.07f), limeC, 1, 1);
                        break;
                    case "varal":
                        foreach (var sd in new[] { -1, 1 }) k.Box(new Vector3(sd * (TrackSampler.HW + 0.5f), 0.6f, 0), new Vector3(0.12f, 1.2f, 0.12f), H("#5A3424"));
                        k.Box(new Vector3(0, 0.95f, 0), new Vector3(TrackSampler.HW * 2 + 1, 0.04f, 0.04f), H("#F1E6CC"));
                        for (int i = 0; i < 7; i++) k.Box(new Vector3(-3f + i, 0.7f, 0), new Vector3(0.55f, 0.5f, 0.03f), Chita[i % Chita.Length]);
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
                var go = MeshKit.Spawn($"Obst_{o.kind}_{o.b}", k.Build(o.kind), EnvMat(kit.groundAffine), parent);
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
            // chao: poca de lamparina (pool -> poolE -> terra), anel da ciranda, terra batida
            RingQ(0, 4.2f, 0.13f, R.pool); RingQ(4.2f, 6.6f, 0.13f, R.poolE); RingQ(6.6f, 16, 0.13f, R.ground);
            RingQ(8.55f, 8.95f, 0.135f, 0, 40, i => R.flag + i % 3);
            for (int k = 0; k < 40; k++)
            {
                float a = rnd.Next() * 6.283f, r = 7 + rnd.Next() * 8.5f, l = 0.4f + rnd.Next() * 0.6f;
                var cc = Pz(r, a, 0.134f); var t = new Vector3(-Mathf.Sin(a), 0, -Mathf.Cos(a)) * l; var nn = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a)) * 0.08f;
                Q(B, cc - t - nn, cc + t - nn, cc + t + nn, cc - t + nn, R.groundS, up);
            }
            // calcamento da praca (16 -> 44) em aneis calmos + terreno alem
            for (int k = 0; k < 7; k++) RingQ(16 + k * 4, 20 + k * 4, 0.11f, k % 2 == 1 ? R.walk : R.walkJ);
            RingQ(44, 90, 0.1f, R.groundS, 32);
            // casario em anel (abre na entrada, que vem de -x) + igreja ao fundo
            const float rH = 27;
            var church = kit.Get("igreja");
            if (church != null) Put(ch, church, Matrix4x4.TRS(c + new Vector3(rH + 3, 0.11f, 0), Quaternion.LookRotation(Vector3.left, up) * Quaternion.Euler(0, church.yawOffset, 0), Vector3.one));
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
                var bp = Pz(12.5f * 0.94f, a, 4.25f); glow.Box(bp, new Vector3(0.24f, 0.34f, 0.24f), gc, 1, 1);
                if (cord != null) Cord(ch, cord, Pz(12.2f, a, 4.4f), Pz(12.2f, a1, 4.4f), Mathf.Max(0.5f, cord.boundsMax.z - cord.boundsMin.z), cord.boundsMax.y);
                FlagLine(B, Pz(12.8f, a, 4.6f), Pz(12.8f, a1, 4.6f), 0.55f, 9, flagCols, 0.5f, i);
            }
            Finish(ch, FloorMat(), FacadeMat());
            MeshKit.Spawn("Lanternas_Brilho", glow.Build("lanternas"), PsxMaterials.Lit(Color.white, 1), arena);
            // povo: fileiras densas na borda da arena
            var povo = kit.Get("povo");
            for (int row = 0; row < crowdRows; row++)
            {
                // a camera do duelo chega a ~10-12 u do centro; densidade do protoF: ~1 pessoa a cada 1,85 u de arco
                float r = Mathf.Max(crowdR0, MinCrowdR) + row * crowdRowStep;
                int n = Mathf.Max(crowdPerRow, Mathf.RoundToInt(2 * Mathf.PI * r / crowdSpacing));
                var jr = new Mulberry((uint)(777 + row * 31));
                for (int i = 0; i < n; i++)
                {
                    float a = (i + row * 0.5f + (jr.Next() - 0.5f) * 0.55f) * Mathf.PI * 2 / n + row * 0.011f;
                    float rr = r + (jr.Next() - 0.5f) * 0.6f;   // fileira irregular +-0,3
                    var p = c + new Vector3(Mathf.Cos(a) * rr, 0.12f + row * 0.18f, Mathf.Sin(a) * rr);
                    var rig = MakeCrowd(arena, p, c, row, i, povo != null ? povo.prefab : null);
                    crowd.Add(rig); nearHide.Add((rig.transform, null));
                }
            }
            SetLayer(arena);
        }

        // povo perto da lente some (camera do duelo/grua passa por cima da roda): < nearHideR da camera ou entre a camera e o centro
        public float nearHideR = 4.5f;
        readonly List<(Transform t, Renderer[] r)> nearHide = new();
        void LateUpdate()
        {
            if (nearHide.Count == 0) return;
            var cam = Camera.main; if (!cam) return;
            var cp = cam.transform.position;
            for (int i = 0; i < nearHide.Count; i++)
            {
                var (t, rs) = nearHide[i]; if (!t) continue;
                if (rs == null || rs.Length == 0) { rs = t.GetComponentsInChildren<Renderer>(true); nearHide[i] = (t, rs); }
                bool show = (t.position - cp).sqrMagnitude > nearHideR * nearHideR;
                foreach (var r in rs) if (r && r.enabled != show) r.enabled = show;
            }
        }

        ActorRig MakeCrowd(Transform parent, Vector3 p, Vector3 c, int row, int i, GameObject model)
        {
            var go = new GameObject("Povo_" + row + "_" + i); go.SetActive(false);   // o Awake (EnsureBuilt) so roda depois do modelo
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * (crowdScale + row * 0.05f);
            var rig = go.AddComponent<ActorRig>(); rig.kind = ActorRig.Kind.Povo; rig.model = model;
            rig.tint = Color.Lerp(Color.white, Chita[(i + row) % Chita.Length], 0.35f); rig.DanceIdle = "pisada"; rig.Speed01 = 0.5f;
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
