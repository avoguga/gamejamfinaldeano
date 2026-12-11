using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// Porte de ACT.pose / applyChar / poseBoi do protoF sobre os pivos nomeados do .glb (rig rigido, sem skinning).
    /// Euler three.js XYZ destro -> Unity: (x, y, z) -> (x, -y, -z), posicao (x, y, z) -> (-x, y, z), igual ao glTFast.
    /// Toda rotacao e aplicada sobre a rotacao de repouso do no (repouso * pose).
    /// </summary>
    public sealed partial class DancePlayer
    {
        public enum RigType { Person, Boi, Crowd }
        public readonly RigType type;
        public int exprBase;          // expressao padrao do rosto (0..3)
        public float phase;           // defasagem em batidas (povo)

        readonly DanceDataSO data;

        // ------------------------------------------------------------ pivo com repouso guardado
        sealed class Piv
        {
            public readonly Transform t; readonly Vector3 p, s; readonly Quaternion r;
            public Piv(Transform t) { this.t = t; p = t.localPosition; r = t.localRotation; s = t.localScale; }
            public void Rot(float x, float y, float z) => t.localRotation = r * R(x, y, z);
            public void Off(Vector3 d) => t.localPosition = p + d;
            public void Scl(Vector3 k) => t.localScale = Vector3.Scale(s, k);
            public Vector3 RestScale => s;
        }

        static Quaternion R(float x, float y, float z) =>
            Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(-y * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(-z * Mathf.Rad2Deg, Vector3.forward);
        static Vector3 P(float x, float y, float z) => new Vector3(-x, y, z);
        static double Step12(double b) => Math.Floor(b * 6) / 6;
        static float Mod(float a, float m) => m <= 0 ? 0 : ((a % m) + m) % m;

        // personagem
        readonly float legA, legB;
        readonly Piv body, hips, chest, head, hatPivot, uArmL, fArmL, uArmR, fArmR, thighL, shinL, footL, thighR, shinR, footR, itemPivot;
        // Boi
        readonly Piv rig, bBody, neck, neck2, bHead, jaw, eyeL, eyeR, lidL, lidR, earL, earR, tail, dthL, dshL, dftL, dthR, dshR, dftR, skirtG;
        // povo
        readonly Piv cBody, armL, armR;

        // indices das chaves
        readonly int N, kHy, kHx, kHY, kHz, kCx, kCY, kCz, kDx, kDY, kDz, kALx, kALy, kALz, kEL, kARx, kARy, kARz, kER,
            kLLx, kLLz, kKL, kFL, kLRx, kLRz, kKR, kFR, kSw, kSpin, kLift, kFz, kFx, kHatX, kHatZ;
        readonly float[] gA, gB, tmp;
        readonly bool[] legMask;

        // rosto (atlas de 4 expressoes, offset U 0,25)
        struct FaceSlot { public Renderer r; public int index; public Vector4 st; }
        readonly List<FaceSlot> faces = new();
        MaterialPropertyBlock mpb;
        int faceFrame = -1;
        float blinkAt = 2f;

        public DancePlayer(DanceDataSO data, Dictionary<string, Transform> pivots, bool modelLegs = false, AnimClipsSO clips = null)
        {
            this.data = data; legA = data.dimThigh; legB = data.dimShin;
            Piv G(string n) => pivots.TryGetValue(n, out var t) && t ? new Piv(t) : null;
            if (pivots.ContainsKey("hips")) type = RigType.Person;
            else if (pivots.ContainsKey("neck") && pivots.ContainsKey("rig")) type = RigType.Boi;
            else type = RigType.Crowd;

            if (type == RigType.Person)
            {
                body = G("body"); hips = G("hips"); chest = G("chest"); head = G("head"); hatPivot = G("hatPivot");
                uArmL = G("uArmL"); fArmL = G("fArmL"); uArmR = G("uArmR"); fArmR = G("fArmR");
                thighL = G("thighL"); shinL = G("shinL"); footL = G("footL"); thighR = G("thighR"); shinR = G("shinR"); footR = G("footR");
                itemPivot = G("itemPivot");
                // modelo com pele: coxa = quadril->joelho (shinL), canela = joelho->tornozelo (footL), na escala do quadril
                if (modelLegs && shinL != null && footL != null && thighL != null)
                {
                    float sc = thighL.t.lossyScale.y / Mathf.Max(1e-4f, (hips?.t ?? thighL.t).lossyScale.y);
                    float a = shinL.t.localPosition.magnitude * sc, b = footL.t.localPosition.magnitude * sc;
                    if (a > 0.1f && b > 0.1f) { legA = a; legB = b; }
                }
            }
            else if (type == RigType.Boi)
            {
                rig = G("rig"); bBody = G("body"); neck = G("neck"); neck2 = G("neck2"); bHead = G("head"); jaw = G("jaw");
                eyeL = G("eyeL"); eyeR = G("eyeR"); lidL = G("lidL"); lidR = G("lidR"); earL = G("earL"); earR = G("earR");
                tail = G("tailRibbon.012") ?? G("tail");
                dthL = G("dancer_thL"); dshL = G("dancer_shL"); dftL = G("dancer_ftL"); dthR = G("dancer_thR"); dshR = G("dancer_shR"); dftR = G("dancer_ftR");
                skirtG = G("skirtG");
            }
            else { cBody = G("body"); armL = G("armL"); armR = G("armR"); }

            N = data != null ? data.keys.Length : 0;
            int I(string k) => data != null ? data.KeyIndex(k) : -1;
            kHy = I("hy"); kHx = I("hx"); kHY = I("hY"); kHz = I("hz"); kCx = I("cx"); kCY = I("cY"); kCz = I("cz"); kDx = I("dx"); kDY = I("dY"); kDz = I("dz");
            kALx = I("aLx"); kALy = I("aLy"); kALz = I("aLz"); kEL = I("eL"); kARx = I("aRx"); kARy = I("aRy"); kARz = I("aRz"); kER = I("eR");
            kLLx = I("lLx"); kLLz = I("lLz"); kKL = I("kL"); kFL = I("fL"); kLRx = I("lRx"); kLRz = I("lRz"); kKR = I("kR"); kFR = I("fR");
            kSw = I("sw"); kSpin = I("spin"); kLift = I("lift"); kFz = I("fz"); kFx = I("fx"); kHatX = I("hatX"); kHatZ = I("hatZ");
            gA = new float[N]; gB = new float[N]; tmp = new float[N]; legMask = new bool[N];
            if (data != null) foreach (var lk in data.legKeys) { int i = data.KeyIndex(lk); if (i >= 0) legMask[i] = true; }
            blinkAt = Time.time + 2 + UnityEngine.Random.value * 3;
            InitBaked(clips, pivots);   // ANIMADOR: passos assados do Blender (anim.json), se houver
        }

        public void AddFace(Renderer r, int materialIndex, Vector4 st) { if (r) faces.Add(new FaceSlot { r = r, index = materialIndex, st = st }); }

        /// <summary>Aplica a pose da batida sb. Devolve false quando o passo pedido acabou (o rig volta ao idle).</summary>
        public bool Apply(double sb, float dt, string idle, float speed01, string move, double t0, double hit, float lenBeats, int alt)
        {
            bool req = !string.IsNullOrEmpty(move) && move != idle;
            switch (type)
            {
                case RigType.Person: return bind != null ? PosePersonBaked(sb, idle, speed01, req ? move : null, t0, hit, lenBeats, alt) : PosePerson(sb, idle, speed01, req ? move : null, t0, hit, lenBeats, alt);
                case RigType.Boi: return bind != null ? PoseBoiBaked(sb, idle, speed01, req ? move : null, t0, hit, lenBeats, alt) : PoseBoi(sb, idle, speed01, req ? move : null, t0, hit, lenBeats, alt);
                default: return bind != null ? PoseCrowdBaked(sb, req, t0, lenBeats) : PoseCrowd(sb, req, t0, lenBeats);
            }
        }

        // ------------------------------------------------------------ nomes do gameplay -> dance.json
        static readonly Dictionary<string, string> Extra = new() { { "golpe", "corte" }, { "salto", "tesoura" } };
        string Resolve(string m)
        {
            if (string.IsNullOrEmpty(m)) return m;
            if (Extra.TryGetValue(m, out var e)) m = e;
            return data != null ? data.ResolveAlias(m) : m;
        }

        // ------------------------------------------------------------ easing (protoF E)
        static float Ease(string e, float k)
        {
            switch (e)
            {
                case "step": return 0;
                case "outQuad": return 1 - (1 - k) * (1 - k);
                case "inQuad": return k * k;
                case "inCubic": return k * k * k;
                case "outExpo": return k >= 1 ? 1 : 1 - Mathf.Pow(2, -10 * k);
                case "inOutSine": return -(Mathf.Cos(Mathf.PI * k) - 1) / 2;
                case "inOutQuad": return k < 0.5f ? 2 * k * k : 1 - Mathf.Pow(-2 * k + 2, 2) / 2;
                case "outBack": { const float c1 = 1.70158f, c3 = c1 + 1; return 1 + c3 * Mathf.Pow(k - 1, 3) + c1 * Mathf.Pow(k - 1, 2); }
                default: return k;
            }
        }

        void Eval(DanceDataSO.Move mv, float lt, float[] o)
        {
            var ks = mv.keys; int n = ks.Count;
            if (mv.loop) lt = Mod(lt, mv.len);
            lt = Mathf.Clamp(lt, 0, mv.len);
            int i = 0;
            while (i < n - 1 && ks[i + 1].t <= lt) i++;
            var a = ks[i]; float bt; string bp;
            if (mv.loop && i == n - 1) { bt = mv.len; bp = ks[0].p; }
            else if (i + 1 < n) { bt = ks[i + 1].t; bp = ks[i + 1].p; }
            else { bt = a.t; bp = a.p; }
            float span = bt - a.t, k = span > 1e-6f ? (lt - a.t) / span : 0;
            float e = Ease(a.e, Mathf.Clamp01(k));
            var pa = data.PoseValues(a.p); var pb = data.PoseValues(bp);
            int m = Mathf.Min(N, Mathf.Min(pa.Length, pb.Length));
            for (int j = 0; j < m; j++) o[j] = pa[j] + (pb[j] - pa[j]) * e;
            for (int j = m; j < N; j++) o[j] = 0;
            if (kSpin >= 0 && mv.spin.Count > 0) { float s = 0; foreach (var sp in mv.spin) if (lt >= sp.x) s = sp.y; o[kSpin] += s * Mathf.PI * 2; }
            if (mv.hasTremble && kFx >= 0 && lt > mv.tremble.x && lt < mv.tremble.y) o[kFx] += (Mathf.FloorToInt(lt * 24) % 2 != 0) ? 0.02f : -0.02f;
        }

        static int MoveExpr(DanceDataSO.Move mv, float lt) { int ex = -1; foreach (var e in mv.expr) if (lt >= e.x) ex = (int)e.y; return ex; }

        // espelha o lado do corpo (flipSide do protoF = legsMirror + bracos + tronco)
        void Swap(float[] p, int a, int b, bool neg) { if (a < 0 || b < 0) return; float va = tmp[a], vb = tmp[b]; p[a] = neg ? -vb : vb; p[b] = neg ? -va : va; }
        void Neg(float[] p, int a) { if (a >= 0) p[a] = -tmp[a]; }
        void Flip(float[] p)
        {
            Array.Copy(p, tmp, N);
            Swap(p, kLLx, kLRx, false); Swap(p, kKL, kKR, false); Swap(p, kFL, kFR, false); Swap(p, kLLz, kLRz, true);
            Neg(p, kHz); Neg(p, kHY);
            Neg(p, kCY); Neg(p, kCz); Neg(p, kDY); Neg(p, kDz); Neg(p, kSpin); Neg(p, kFx); Neg(p, kHatZ);
            Swap(p, kALx, kARx, false); Swap(p, kEL, kER, false); Swap(p, kALz, kARz, true); Swap(p, kALy, kARy, true);
        }

        float V(int i) => i >= 0 ? gA[i] : 0;

        // ------------------------------------------------------------ personagem (ACT.pose + applyChar)
        bool PosePerson(double sb, string idle, float speed01, string move, double t0, double hit, float lenB, int alt)
        {
            if (data == null || N == 0) return false;
            double qb = Step12(sb + phase);
            string idleM = Resolve(idle);
            bool running = idleM == "corrida";
            float travel = running ? Mathf.Clamp01(speed01) : 0;
            var mvP = data.GetMove("pisada"); var mvC = data.GetMove("corrida");
            if (mvP != null) Eval(mvP, (float)qb, gA); else Array.Copy(data.neutral, gA, Mathf.Min(N, data.neutral.Length));
            if (travel > 0 && mvC != null) { Eval(mvC, (float)qb, gB); for (int i = 0; i < N; i++) gA[i] += (gB[i] - gA[i]) * travel; }
            float amp = running && speed01 < 0.05f ? 0.6f : 1f;
            if (amp != 1f) for (int i = 0; i < N && i < data.neutral.Length; i++) gA[i] = data.neutral[i] + (gA[i] - data.neutral[i]) * amp;

            float contactPhase = (float)(qb % 1.0); int ex = -1;
            bool alive = false; DanceDataSO.Move mv = null; string mode = null; float lt = 0, fade = 1;
            if (move != null)
            {
                mode = Resolve(move);
                if (mode == "corte" && alt == 1) mode = "corteB";
                mv = data.GetMove(mode);
                if (mv == null || mode == "pisada" || mode == "corrida") { alive = sb < t0 + lenB; mv = null; }
                else if (mv.loop)
                {
                    lt = (float)(qb - t0); double end = t0 + Math.Max(0.25, lenB);
                    alive = sb < end + 0.25; fade = Mathf.Clamp01((float)((end + 0.25 - sb) / 0.25));
                }
                else
                {
                    // re-temporizacao (Hi-Fi Rush): o trecho ate o contato estica para cair exatamente em hit
                    if (mv.contact > 0 && sb < hit) { double pre = Math.Max(1e-3, hit - t0); lt = (float)(mv.contact * Math.Max(0, Step12(sb) - t0) / pre); }
                    else if (mv.contact > 0) lt = (float)(mv.contact + (Step12(sb) - hit));
                    else lt = (float)(Step12(sb) - t0);
                    if (mv.hold)
                    {
                        lt = Mathf.Min(lt, mv.len); double end = t0 + Math.Max(lenB, mv.len);
                        alive = sb < end + 0.25; fade = Mathf.Clamp01((float)((end + 0.25 - sb) / 0.25));
                    }
                    else { alive = lt <= mv.len + 0.25f; fade = Mathf.Clamp01((mv.len + 0.25f - lt) / 0.25f); }
                }
                if (!alive) mv = null;
            }
            if (mv == null && idleM != "pisada" && idleM != "corrida")
            {
                // idle especial (ex.: "giro" do mascarado que entrou na roda): repete o passo
                var im = data.GetMove(idleM);
                if (im != null) { mv = im; mode = idleM; lt = Mod((float)qb, im.len); fade = 1; alt = 0; }
            }
            if (mv != null)
            {
                Eval(mv, lt, gB);
                ex = MoveExpr(mv, mv.loop ? Mod(lt, mv.len) : lt);
                if (!mv.loop) contactPhase = lt - mv.contact;
                if (alt == 1 && (mode == "giro" || mode == "toureio" || mode == "tropeco" || mode == "ginga" || mode == "tesoura")) Flip(gB);
                float wl = mv.legs * fade, wa = fade;
                for (int i = 0; i < N; i++) gA[i] += (gB[i] - gA[i]) * (legMask[i] ? wl : wa);
            }

            ApplyChar();

            // squash & stretch no contato: 1 quadro amassado, volta em 2
            float cp = Mod(contactPhase, 1);
            float sq = cp < 1f / 6 ? 1 : cp < 2f / 6 ? 0.45f : 0;
            float sy = 1 - 0.1f * sq, sxz = 1 / Mathf.Sqrt(sy);
            body?.Scl(new Vector3(sxz, sy, sxz));

            // rosto: expressao do passo > base > piscar
            int fe = ex >= 0 ? ex : exprBase;
            float ts = Time.time;
            if (ts > blinkAt) { if (ts > blinkAt + 0.083f) blinkAt = ts + 3 + UnityEngine.Random.value * 2; else if (fe == 0 || fe == 1) fe = 3; }
            SetFace(fe);
            return alive;
        }

        void ApplyChar()
        {
            float A = legA, B = legB, hy = V(kHy);
            // IK simples de joelho: o quadril desce, os joelhos dobram e os pes ficam no chao
            float D = Mathf.Max(0.2f, A + B + Mathf.Min(0, hy));
            float cosT = Mathf.Clamp((D * D - A * A - B * B) / (2 * A * B), -1, 1), th = Mathf.Acos(cosT), phi = th * B / (A + B);
            hips?.Off(new Vector3(0, hy, 0)); hips?.Rot(V(kHx), V(kHY), V(kHz));
            chest?.Rot(V(kCx), V(kCY), V(kCz)); head?.Rot(V(kDx), V(kDY), V(kDz));
            uArmL?.Rot(V(kALx), V(kALy), V(kALz)); fArmL?.Rot(V(kEL), 0, 0);
            uArmR?.Rot(V(kARx), V(kARy), V(kARz)); fArmR?.Rot(V(kER), 0, 0);
            thighL?.Rot(V(kLLx) - phi, 0, V(kLLz)); shinL?.Rot(V(kKL) + th, 0, 0); footL?.Rot(V(kFL) - (th - phi) * 0.6f, 0, 0);
            thighR?.Rot(V(kLRx) - phi, 0, V(kLRz)); shinR?.Rot(V(kKR) + th, 0, 0); footR?.Rot(V(kFR) - (th - phi) * 0.6f, 0, 0);
            itemPivot?.Rot(V(kSw), 0, 0);   // o -1,1 do Tonho ja vem no repouso do .glb
            body?.Off(P(V(kFx), V(kLift), V(kFz))); body?.Rot(0, V(kSpin), 0);
            hatPivot?.Rot(V(kHatX), 0, V(kHatZ));
        }

        void SetFace(int e)
        {
            e = ((e % 4) + 4) % 4;
            if (e == faceFrame || faces.Count == 0) return;
            faceFrame = e;
            mpb ??= new MaterialPropertyBlock();
            foreach (var f in faces)
            {
                if (!f.r) continue;
                mpb.Clear(); f.r.GetPropertyBlock(mpb, f.index);
                mpb.SetVector("_BaseMap_ST", new Vector4(f.st.x, f.st.y, f.st.z + e * 0.25f, f.st.w));
                f.r.SetPropertyBlock(mpb, f.index);
            }
        }

        // ------------------------------------------------------------ Boi (poseBoi do protoF; +X = frente no espaco do .glb)
        static readonly Dictionary<string, string> BAlias = new()
        {
            { "B0", "bambole" }, { "B1", "raspada" }, { "B2", "investida" }, { "B3", "chifrada" }, { "B4", "coice" }, { "B5", "rodopio" }, { "B6", "mesura" }, { "B7", "correPovo" }, { "B8", "toada" },
            { "dance", "bambole" }, { "scrape", "raspada" }, { "warnHorn", "raspada" }, { "attack", "investida" }, { "kick", "coice" }, { "kickWarn", "coiceAviso" }, { "spin", "rodopio" },
            { "spinWarn", "rodopioAviso" }, { "run", "correPovo" }, { "sing", "toada" }, { "bow", "mesura" }, { "open", "mesura" }, { "idle", "bambole" }, { "pisada", "bambole" }, { "morre", "cai" },
            { "dizzy", "tonto" }, { "hit", "apanha" }, { "fall", "cai" }, { "down", "caido" }, { "rise", "levanta" }, { "wait", "espera" }
        };
        static string BoiMode(string m) => string.IsNullOrEmpty(m) ? "bambole" : BAlias.TryGetValue(m, out var a) ? a : m;
        static float InCubic(float k) => k * k * k;
        static float OutQuad(float k) => 1 - (1 - k) * (1 - k);
        static float OutBack(float k) => Ease("outBack", k);

        bool PoseBoi(double sb, string idle, float speed01, string move, double t0, double hit, float lenB, int alt)
        {
            double b = Step12(sb), bl = Step12(sb - 1.0 / 6);   // o corpo segue o brincante com 1 quadro de atraso
            string mode = null; float lt = 0; bool alive = false;
            if (move != null)
            {
                mode = BoiMode(move);
                if (mode == "chifrada" || mode == "investida")
                {
                    // o golpe (lt 0,5) cai em hit
                    lt = sb < hit ? (float)(0.5 * Math.Max(0, b - t0) / Math.Max(1e-3, hit - t0)) : (float)(0.5 + (b - hit));
                    alive = sb < Math.Max(t0 + lenB, hit + 0.6);
                }
                else { lt = (float)(b - t0); alive = sb < t0 + Math.Max(0.25, lenB); }
            }
            if (!alive)
            {
                move = null;
                mode = BoiMode(idle);
                if (mode == "correPovo" && speed01 < 0.3f) mode = "bambole";   // parado: dancando no lugar
                lt = (float)(b % 1.0);
            }
            float k = Mathf.Clamp01(move != null && lenB > 1 ? lt / lenB : lt);
            float side = alt == 1 ? -1 : 1;

            Vector3 rp = Vector3.zero, rr = Vector3.zero, rs = Vector3.one;
            float nkX = 0, nkZ = 0, nk2Z = 0, hdX = 0, hdY = 0, tailZ = 0.5f;
            float open = 0, mouth = 0, step = 1, stepRate = 1, kneel = 0; string eye = "open";
            float ph = (float)(bl % 1.0), sway = Mathf.Sin((float)bl * Mathf.PI), bob = ph < 1f / 6 ? -0.1f : ph < 2f / 6 ? -0.04f : 0.02f;
            float bf = (float)b;
            switch (mode)
            {
                case "bambole": rr.x = sway * 0.07f; rp.y = bob + 0.04f; nkZ = Mathf.Sin((bf - 0.5f) * Mathf.PI) * 0.14f; hdX = Mathf.Sin(bf * Mathf.PI) * 0.12f; break;
                case "raspada": nkZ = -0.5f; nk2Z = -0.25f; rs.y = 0.9f; rp.x = -0.12f; rr.z = -0.06f; eye = "wide"; mouth = 0.2f; stepRate = 2; break;
                case "investida":
                    if (lt < 0.5f) { float a = InCubic(Mathf.Min(1, lt / 0.5f)); rp.x = -0.3f * a; rs = new Vector3(0.95f, 0.88f, 1); nkZ = -0.4f; eye = "wide"; }
                    else { float a = OutQuad(Mathf.Min(1, (lt - 0.5f) / 0.5f)); rp.x = -0.3f + 1.3f * a; rs = new Vector3(1.14f, 0.94f, 0.97f); nkZ = -0.55f; nk2Z = -0.2f; stepRate = 3; }
                    break;
                case "chifrada":
                    if (lt < 0.5f) { float a = InCubic(Mathf.Min(1, lt / 0.5f)); nkZ = 0.3f * a; hdY = -0.45f * a * side; eye = "wide"; }
                    else { float a = OutBack(Mathf.Min(1, (lt - 0.5f) / 0.35f)); nkZ = 0.3f - 1.0f * a; nk2Z = -0.35f * a; hdY = (-0.45f + 1.05f * a) * side; rr.z = -0.3f * a; rp.y = 0.12f * a; rr.y = 0.15f * a * side; mouth = 0.4f; }
                    break;
                case "oferta": rr.y = 0.9f * side; rr.x = -0.12f + sway * 0.04f; open = 0.45f; nkZ = 0.15f; hdY = -0.6f * side; eye = "half"; rp.y = bob * 0.5f; break;
                case "rodada": open = 1; rr.y = -(float)Step12(sb * 2) * Mathf.PI / 2; rp.y = 0.2f + 0.05f * k; nkZ = 0.2f; stepRate = 2; break;
                case "coiceAviso": tailZ = 1.6f; rr.z = -0.08f; open = 0.15f; eye = "wide"; break;
                case "coice": tailZ = 2.3f; rr.z = -0.28f; rp.y = 0.18f; open = 0.35f; nkZ = -0.3f; break;
                case "rodopioAviso": open = k; rp.y = 0.15f * open; eye = "wide"; break;
                case "rodopio": { open = 1; float st = Mathf.Floor(lt), f = lt - st; rr.y = (st + OutBack(Mathf.Min(1, f / 0.4f))) * Mathf.PI / 2; rp.y = 0.16f + bob * 0.5f; break; }
                case "mesura": rr.z = -0.32f; nkZ = -0.55f; nk2Z = -0.3f; rp.y = -0.08f; eye = "half"; kneel = 1; break;
                case "correPovo": rp.y = Mathf.Abs(Mathf.Sin(bf * Mathf.PI * 2)) * 0.2f; rr.z = -0.1f; nkZ = Mathf.Sin(bf * Mathf.PI * 2) * 0.15f; hdX = Mathf.Sin(bf * Mathf.PI) * 0.2f; stepRate = 2; break;
                case "toada": nkZ = 0.42f + Mathf.Abs(Mathf.Sin(bf * Mathf.PI)) * 0.12f; nk2Z = 0.2f; hdX = Mathf.Sin(bf * Mathf.PI) * 0.18f; mouth = (bf * 2) % 1 < 0.5f ? 0.7f : 0.25f; rp.y = bob * 0.6f; break;
                case "tonto": { float s3 = Mathf.Sin((float)sb * Mathf.PI * 3); rr.x = s3 * 0.12f; hdX = s3 * 0.3f; nkZ = -0.25f; eye = "dizzy"; step = 0.5f; break; }
                case "apanha": rs = new Vector3(1.12f, 0.88f, 1.12f); nkZ = 0.2f; mouth = 0.6f; eye = "closed"; break;
                case "espera": rp.y = bob * 0.3f; hdX = 0.1f; step = 0.4f; break;
                case "cai": { float e = k; rr.x = e * 1.35f; rp.y = Mathf.Sin(e * Mathf.PI) * 0.5f; rr.y = e * 1.2f; open = e * 0.6f; eye = e > 0.6f ? "closed" : "half"; step = 0; break; }
                case "caido": rr.x = 1.35f; rr.y = 1.2f; open = 0.6f; eye = "closed"; step = 0; break;
                case "levanta": { float e = k; rr.x = 1.35f * (1 - e); rr.y = 1.2f * (1 - e); rp.y = Mathf.Sin(e * Mathf.PI) * 0.8f; open = 0.6f * (1 - e); eye = e < 0.25f ? "closed" : e < 0.5f ? "half" : "open"; step = e; break; }
                default: rr.x = sway * 0.07f; rp.y = bob + 0.04f; break;
            }

            rig?.Off(P(rp.x, rp.y, rp.z)); rig?.Rot(rr.x, rr.y, rr.z); rig?.Scl(rs);
            bBody?.Rot(0, 0, 0);
            neck?.Rot(nkX, 0, nkZ); neck2?.Rot(0, 0, nk2Z); bHead?.Rot(hdX, hdY, 0); jaw?.Rot(0, 0, -0.5f * mouth);
            tail?.Rot(0, 0, tailZ - 0.5f);   // o repouso do .glb ja tem z = 0,5

            // brincante: pes pisam no tempo, um pe por batida
            float sbr = bf * stepRate, sph = Mod(sbr, 1), legUp = sph < 1f / 6 ? 0 : Mathf.Sin((sph - 1f / 6) / (5f / 6) * Mathf.PI);
            int which = Mathf.FloorToInt(sbr) % 2;
            for (int s = 0; s < 2; s++)
            {
                bool mine = (s == 0) == (which == 0);
                float lift = mine ? legUp * 0.7f * step : 0;
                Piv th = s == 0 ? dthL : dthR, sh = s == 0 ? dshL : dshR, ft = s == 0 ? dftL : dftR;
                th?.Rot(0, 0, lift * 0.9f + kneel * 0.6f); sh?.Rot(0, 0, -lift * 1.4f - kneel * 1.1f); ft?.Rot(0, 0, lift * 0.3f + kneel * 0.5f);
                th?.Off(new Vector3(0, mode == "mesura" ? -0.05f : 0, 0));
            }
            // orelhas abanam na batida
            float flap = Mod(bf, 1) < 1f / 6 ? 0.5f : 0.15f; earL?.Rot(flap, 0, 0); earR?.Rot(-flap, 0, 0);
            // olhos: palpebra por estado, piscar
            float lidS = eye == "half" ? 0.55f : eye == "wide" ? 0.02f : eye == "closed" ? 1f : eye == "dizzy" ? 0.5f : 0.08f;
            if (eye == "open" && Mathf.FloorToInt(Time.time * 1000f / 83f) % 48 == 0) lidS = 1;
            if (lidL != null) lidL.t.localScale = new Vector3(lidL.RestScale.x, lidS, lidL.RestScale.z);
            if (lidR != null) lidR.t.localScale = new Vector3(lidR.RestScale.x, lidS, lidR.RestScale.z);
            float es = eye == "wide" ? 1.15f : 1f; eyeL?.Scl(Vector3.one * es); eyeR?.Scl(Vector3.one * es);
            // saia: o shader do protoF (uOpen) nao veio no .glb; aproxima abrindo o sino
            if (skirtG != null)
            {
                float wob = 1 + 0.03f * Mathf.Sin((float)sb * Mathf.PI * 2);
                skirtG.Scl(new Vector3((1 + 0.45f * open) * wob, 1 - 0.25f * open, (1 + 0.45f * open) * wob));
                skirtG.Off(new Vector3(0, 0.08f * open, 0));
            }
            return alive;
        }

        // ------------------------------------------------------------ povo (palmas no tempo)
        bool PoseCrowd(double sb, bool req, double t0, float lenB)
        {
            double qb = Step12(sb + phase);
            float ph = (float)(qb % 1.0);
            float close = ph < 1f / 6 ? 1 : ph < 0.5f ? 1 - (ph - 1f / 6) / (1f / 3) : 0;   // as maos batem na batida
            cBody?.Off(new Vector3(0, ph < 1f / 6 ? -0.03f : 0.015f, 0));
            cBody?.Rot(0, 0, Mathf.Sin((float)qb * Mathf.PI) * 0.05f);
            armL?.Rot(-1.25f, 0, 0.15f + 0.45f * close);
            armR?.Rot(-1.25f, 0, -0.15f - 0.45f * close);
            return req && sb < t0 + lenB;
        }
    }

    /// <summary>
    /// Fitas baratas: cada ancora ribbon_NN / tailRibbon vira uma tira de 4 nos (verlet curto, chute na batida),
    /// todas numa malha so por personagem. Cores e medidas vem dos extras do .glb (DanceDataSO.ribbons).
    /// </summary>
    public sealed class RibbonStrips
    {
        const int Nodes = 4;
        sealed class Rb
        {
            public Transform anchor; public float len, width, stiff; public Vector3 dir; public Color[] cols; public int index; public bool on = true, init; public Vector3 lastA;
            public readonly Vector3[] p = new Vector3[Nodes], q = new Vector3[Nodes];
        }

        readonly List<Rb> list = new();
        readonly Transform owner;
        readonly Mesh mesh;
        readonly List<Vector3> vs = new(), ns = new();
        int lastBeat = int.MinValue;
        bool topology;

        // BOI-ARTE: colisor da saia (cone eliptico no espaco local da malha da saia, segue escala/giro animados do skirtG),
        // chao e reinicio no teleporte. Sem isso as 24 fitas da vida penduravam por dentro da saia e piscavam.
        Transform skirt; float sY0, sY1, sX0, sX1, sZ0, sZ1;
        /// <summary>Cone eliptico da saia em espaco local de t: topo (y0, raios x0/z0) ate a barra (y1, raios x1/z1). As fitas ficam por fora.</summary>
        public void SetSkirt(Transform t, float y0, float x0, float z0, float y1, float x1, float z1) { skirt = t; sY0 = y0; sX0 = x0; sZ0 = z0; sY1 = y1; sX1 = x1; sZ1 = z1; }

        Vector3 Collide(Vector3 p, float floorY)
        {
            if (skirt && skirt.gameObject.activeInHierarchy)
            {
                var l = skirt.InverseTransformPoint(p);
                if (l.y < sY0 && l.y > sY1 - 0.15f)
                {
                    float t = Mathf.Clamp01((sY0 - l.y) / Mathf.Max(1e-3f, sY0 - sY1));
                    float rx = Mathf.Lerp(sX0, sX1, t), rz = Mathf.Lerp(sZ0, sZ1, t);
                    float e = l.x * l.x / (rx * rx) + l.z * l.z / (rz * rz);
                    if (e < 1f)
                    {
                        if (e < 1e-6f) l.x = rx; else { float k = 1f / Mathf.Sqrt(e); l.x *= k; l.z *= k; }
                        p = skirt.TransformPoint(l);
                    }
                }
            }
            if (p.y < floorY) p.y = floorY;
            return p;
        }

        public int Count => list.Count;

        public RibbonStrips(Transform owner, Material mat)
        {
            this.owner = owner;
            var go = new GameObject("Fitas", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(owner, false);
            mesh = new Mesh { name = "fitas" }; mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }

        /// <summary>dir em espaco local da ancora, convencao three.js (como nos extras).</summary>
        public void Add(Transform anchor, int index, float len, float width, float stiff, Vector3 dirThree, Color[] cols)
        {
            if (!anchor) return;
            if (cols == null || cols.Length == 0) cols = new[] { Color.white };
            var lin = new Color[cols.Length]; for (int i = 0; i < cols.Length; i++) lin[i] = cols[i].linear; cols = lin;   // hex sRGB -> cor de vertice linear (BOI-ARTE: saiam pastel)
            list.Add(new Rb { anchor = anchor, index = index, len = Mathf.Max(0.05f, len), width = Mathf.Max(0.01f, width), stiff = Mathf.Clamp01(stiff), dir = new Vector3(-dirThree.x, dirThree.y, dirThree.z), cols = cols });
            topology = false;
        }

        /// <summary>Liga/desliga as fitas cujo indice e menor que n (fitas da vida do Boi).</summary>
        public void SetOnBelow(int n, int maxIndex)
        {
            foreach (var r in list) if (r.index >= 0 && r.index < maxIndex) { bool on = r.index < n; if (on && !r.on) r.init = false; r.on = on; }
        }

        void BuildTopology()
        {
            topology = true;
            var cs = new List<Color>(); var tris = new List<int>();
            for (int k = 0; k < list.Count; k++)
            {
                var r = list[k]; int v0 = k * Nodes * 2;
                for (int i = 0; i < Nodes; i++) { var c = r.cols[Mathf.Min(i, r.cols.Length - 1)]; cs.Add(c); cs.Add(c); }
                for (int i = 0; i < Nodes - 1; i++)
                {
                    int a = v0 + i * 2;
                    tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
                }
            }
            vs.Clear(); ns.Clear();
            for (int i = 0; i < list.Count * Nodes * 2; i++) { vs.Add(Vector3.zero); ns.Add(Vector3.up); }
            mesh.Clear();
            mesh.SetVertices(vs); mesh.SetNormals(ns); mesh.SetColors(cs); mesh.SetTriangles(tris, 0);
        }

        public void Update(double sb, float dt)
        {
            if (list.Count == 0) return;
            if (!topology) BuildTopology();
            dt = Mathf.Clamp(dt, 0.001f, 1f / 30);
            int beat = (int)Math.Floor(sb); bool kick = beat != lastBeat; lastBeat = beat;
            Vector3 g = Vector3.down * (5f * dt * dt);
            float floorY = owner.position.y + 0.02f;
            for (int k = 0; k < list.Count; k++)
            {
                var r = list[k];
                int v0 = k * Nodes * 2;
                if (!r.anchor) continue;
                Vector3 a = r.anchor.position;
                if (r.init && (a - r.lastA).sqrMagnitude > 2.25f) r.init = false;   // teleporte (entrada de secao, rebobinar): sem chicote
                r.lastA = a;
                if (!r.on)
                {
                    var la = owner.InverseTransformPoint(a);
                    for (int i = 0; i < Nodes * 2; i++) vs[v0 + i] = la;
                    continue;
                }
                Vector3 d = r.anchor.TransformDirection(r.dir); if (d.sqrMagnitude < 1e-6f) d = Vector3.down; d.Normalize();
                // eixo da largura: tangente ao redor do pai (aba do chapeu, corpo do Boi)
                Vector3 w = Vector3.zero;
                if (r.anchor.parent) { var rad = a - r.anchor.parent.position; rad.y = 0; if (rad.sqrMagnitude > 0.0025f) w = Vector3.Cross(Vector3.up, rad).normalized; }
                if (w.sqrMagnitude < 0.5f) w = r.anchor.right;
                float seg = r.len / (Nodes - 1);
                if (!r.init) { for (int i = 0; i < Nodes; i++) r.p[i] = r.q[i] = a + d * (seg * i); r.init = true; }
                r.p[0] = r.q[0] = a;
                float pull = 0.04f + r.stiff * 0.5f;
                for (int i = 1; i < Nodes; i++)
                {
                    Vector3 v = (r.p[i] - r.q[i]) * 0.9f; r.q[i] = r.p[i];
                    Vector3 rest = a + d * (seg * i);
                    r.p[i] += v + g + (rest - r.p[i]) * pull;
                    if (kick) r.p[i] += w * ((((beat + r.index) & 1) == 0 ? 1 : -1) * 0.025f * i) + Vector3.up * (0.01f * i);
                }
                for (int it = 0; it < 2; it++)
                    for (int i = 1; i < Nodes; i++)
                    {
                        Vector3 s = r.p[i] - r.p[i - 1]; float m = s.magnitude;
                        r.p[i] = r.p[i - 1] + (m > 1e-5f ? s / m : d) * seg;
                        r.p[i] = Collide(r.p[i], floorY);
                    }
                for (int i = 0; i < Nodes; i++)
                {
                    float hw = r.width * 0.5f * (1 - 0.35f * i / (Nodes - 1));
                    Vector3 t = r.p[Mathf.Min(i + 1, Nodes - 1)] - r.p[Mathf.Max(i - 1, 0)];
                    Vector3 n = Vector3.Cross(t, w); n = n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.forward;
                    vs[v0 + i * 2] = owner.InverseTransformPoint(r.p[i] - w * hw);
                    vs[v0 + i * 2 + 1] = owner.InverseTransformPoint(r.p[i] + w * hw);
                    var ln = owner.InverseTransformDirection(n);
                    ns[v0 + i * 2] = ln; ns[v0 + i * 2 + 1] = ln;
                }
            }
            mesh.SetVertices(vs); mesh.SetNormals(ns);
            mesh.RecalculateBounds();
        }
    }
}
