using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// Pose por osso amostrada de um AnimClipsSO (quadros em degrau), com espelho L/R, mistura por osso e aplicacao nos
    /// transforms: local = inv(Wrest_pai) * D * Wrest_osso; pos = repouso + inv(Wrest_pai) * off; escala = repouso * s.
    /// </summary>
    public sealed class BakedPose
    {
        public readonly AnimClipsSO.Rig rig;
        public readonly int Count;
        public readonly Quaternion[] q; public readonly Vector3[] p, s;
        public bool hasScale;
        public BakedPose(AnimClipsSO.Rig rig) { this.rig = rig; Count = rig.bones.Length; q = new Quaternion[Count]; p = new Vector3[Count]; s = new Vector3[Count]; Clear(); }

        public void Clear()
        {
            for (int i = 0; i < Count; i++) { q[i] = Quaternion.identity; p[i] = Vector3.zero; s[i] = Vector3.one; }
            hasScale = false;
        }

        public static int Frame(AnimClipsSO.Clip c, float lt)
        {
            int f = Mathf.FloorToInt(lt * c.fpb + 1e-4f);
            if (c.loop) { f %= Mathf.Max(1, c.n); if (f < 0) f += c.n; }
            return Mathf.Clamp(f, 0, c.n - 1);
        }

        public void Sample(AnimClipsSO.Clip c, float lt)
        {
            Clear();
            if (c == null) return;
            int f = Frame(c, lt);
            foreach (var t in c.tracks)
            {
                if (t.bone < 0 || t.bone >= Count) continue;
                if (t.r.Length >= (f + 1) * 4) q[t.bone] = new Quaternion(t.r[f * 4], t.r[f * 4 + 1], t.r[f * 4 + 2], t.r[f * 4 + 3]);
                if (t.p.Length >= (f + 1) * 3) p[t.bone] = new Vector3(t.p[f * 3], t.p[f * 3 + 1], t.p[f * 3 + 2]);
                if (t.s.Length >= (f + 1) * 3) { s[t.bone] = new Vector3(t.s[f * 3], t.s[f * 3 + 1], t.s[f * 3 + 2]); hasScale = true; }
            }
        }

        public void CopyFrom(BakedPose o)
        {
            Array.Copy(o.q, q, Count); Array.Copy(o.p, p, Count); Array.Copy(o.s, s, Count); hasScale = o.hasScale;
        }

        /// <summary>this = lerp(this, o, w) com w por osso (pesos de perna/braco do protoF).</summary>
        public void Blend(BakedPose o, float wAll, float wLegs, bool[] legMask)
        {
            for (int i = 0; i < Count; i++)
            {
                float w = legMask != null && legMask[i] ? wLegs : wAll;
                if (w <= 0) continue;
                if (w >= 1) { q[i] = o.q[i]; p[i] = o.p[i]; s[i] = o.s[i]; continue; }
                q[i] = Quaternion.Slerp(q[i], o.q[i], w); p[i] = Vector3.Lerp(p[i], o.p[i], w); s[i] = Vector3.Lerp(s[i], o.s[i], w);
            }
            hasScale |= o.hasScale;
        }

        /// <summary>Puxa a pose para o repouso (amp 0..1).</summary>
        public void Scale(float amp)
        {
            for (int i = 0; i < Count; i++) { q[i] = Quaternion.SlerpUnclamped(Quaternion.identity, q[i], amp); p[i] *= amp; s[i] = Vector3.LerpUnclamped(Vector3.one, s[i], amp); }   // amp > 1 exagera
        }

        int[] mirrorIx;
        /// <summary>Espelho do lado (alt = 1): troca ossos *L/*R e reflete no plano lateral do modelo.</summary>
        public void Mirror()
        {
            if (mirrorIx == null)
            {
                mirrorIx = new int[Count];
                var ix = new Dictionary<string, int>(); for (int i = 0; i < Count; i++) ix[rig.bones[i]] = i;
                for (int i = 0; i < Count; i++)
                {
                    string n = rig.bones[i], m = n.EndsWith("L") ? n.Substring(0, n.Length - 1) + "R" : n.EndsWith("R") ? n.Substring(0, n.Length - 1) + "L" : n;
                    mirrorIx[i] = ix.TryGetValue(m, out int j) ? j : i;
                }
            }
            var tq = (Quaternion[])q.Clone(); var tp = (Vector3[])p.Clone(); var ts = (Vector3[])s.Clone();
            bool z = rig.mirror == "z";
            for (int i = 0; i < Count; i++)
            {
                int j = mirrorIx[i]; var a = tq[j]; var b = tp[j];
                q[i] = z ? new Quaternion(-a.x, -a.y, a.z, a.w) : new Quaternion(a.x, -a.y, -a.z, a.w);
                p[i] = z ? new Vector3(b.x, b.y, -b.z) : new Vector3(-b.x, b.y, b.z);
                s[i] = ts[j];
            }
        }
    }

    /// <summary>Ossos do rig ligados aos transforms, com as rotacoes de repouso para a conjugacao.</summary>
    public sealed class BakedBinding
    {
        sealed class Bone { public Transform t; public Quaternion ip, wb, rl; public Vector3 rp, rs; }
        readonly Bone[] bones;
        public readonly AnimClipsSO.Rig rig;
        public readonly bool[] legMask;

        public BakedBinding(AnimClipsSO.Rig rig, Dictionary<string, Transform> nodes, ICollection<string> legBones)
        {
            this.rig = rig;
            bones = new Bone[rig.bones.Length]; legMask = new bool[rig.bones.Length];
            nodes.TryGetValue("Modelo", out var model);
            for (int i = 0; i < bones.Length; i++)
            {
                legMask[i] = legBones != null && legBones.Contains(rig.bones[i]);
                if (!nodes.TryGetValue(rig.bones[i], out var t) || !t) continue;
                var top = model ? model : Top(t);
                Quaternion inv = Quaternion.Inverse(top.rotation);
                var wb = inv * t.rotation; var wp = t.parent ? inv * t.parent.rotation : Quaternion.identity;
                bones[i] = new Bone { t = t, wb = wb, ip = Quaternion.Inverse(wp), rl = t.localRotation, rp = t.localPosition, rs = t.localScale };
            }
        }
        static Transform Top(Transform t) { while (t.parent && t.parent.parent) t = t.parent; return t; }

        public bool Has(string name) { for (int i = 0; i < bones.Length; i++) if (rig.bones[i] == name && bones[i] != null) return true; return false; }
        public Transform T(string name) { for (int i = 0; i < bones.Length; i++) if (rig.bones[i] == name) return bones[i]?.t; return null; }

        public void Apply(BakedPose pose, bool scale = true)
        {
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i]; if (b == null) continue;
                b.t.localRotation = b.ip * pose.q[i] * b.wb;
                b.t.localPosition = b.rp + b.ip * pose.p[i];
                if (scale) b.t.localScale = Vector3.Scale(b.rs, pose.s[i]);
            }
        }
    }

    public sealed partial class DancePlayer
    {
        // ------------------------------------------------------------ passos assados (AnimClipsSO)
        AnimClipsSO clips;
        BakedBinding bind;
        BakedPose bA, bB;
        static readonly string[] PersonLegs = { "body", "hips", "thighL", "shinL", "footL", "thighR", "shinR", "footR" };
        static readonly HashSet<string> FlipMoves = new() { "giro", "toureio", "tropeco", "ginga", "tesoura" };

        void InitBaked(AnimClipsSO c, Dictionary<string, Transform> pivots)
        {
            if (c == null) return;
            string rigId = type == RigType.Person ? "person" : type == RigType.Boi ? "boi" : "povo";
            var r = c.GetRig(rigId); if (r == null) return;
            // o assado so assume se a base existir (idle do rig)
            string baseId = type == RigType.Person ? "pisada" : type == RigType.Boi ? "bambole" : "palmas";
            if (c.Get(rigId, baseId) == null) return;
            clips = c;
            bind = new BakedBinding(r, pivots, type == RigType.Person ? PersonLegs : null);
            bA = new BakedPose(r); bB = new BakedPose(r);
        }

        public bool UsesBaked => bind != null;

        bool PosePersonBaked(double sb, string idle, float speed01, string move, double t0, double hit, float lenB, int alt)
        {
            double qb = Step12(sb + phase);
            string idleM = Resolve(idle);
            bool running = idleM == "corrida";
            float travel = running ? Mathf.Clamp01(speed01) : 0;
            var cP = clips.Get("person", "pisada"); var cC = clips.Get("person", "corrida");
            bA.Sample(cP, (float)qb);
            if (travel > 0 && cC != null) { bB.Sample(cC, (float)qb); bA.Blend(bB, travel, travel, null); }
            if (running && speed01 < 0.05f) bA.Scale(0.6f);

            float contactPhase = (float)(qb % 1.0); int ex = -1;
            bool alive = false; AnimClipsSO.Clip mv = null; string mode = null; float lt = 0, fade = 1;
            if (move != null)
            {
                mode = Resolve(move);
                if (mode == "corte" && alt == 1) mode = "corteB";
                mv = clips.Get("person", mode);
                if (mv == null || mode == "pisada" || mode == "corrida") { alive = sb < t0 + lenB; mv = null; }
                else if (mv.loop)
                {
                    lt = (float)(qb - t0); double end = t0 + Math.Max(0.25, lenB);
                    alive = sb < end + 0.25; fade = Mathf.Clamp01((float)((end + 0.25 - sb) / 0.25));
                }
                else
                {
                    // re-temporizacao: o trecho ate o contato estica para cair exatamente em hit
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
                var im = clips.Get("person", idleM);
                if (im != null) { mv = im; mode = idleM; lt = Mod((float)qb, im.len); fade = 1; alt = 0; }
            }
            if (mv != null)
            {
                bB.Sample(mv, lt);
                ex = MoveExprBaked(mv, mv.loop ? Mod(lt, mv.len) : lt);
                if (!mv.loop) contactPhase = lt - mv.contact;
                if (alt == 1 && (FlipMoves.Contains(mode) || mode == "corteForte")) bB.Mirror();
                bA.Blend(bB, fade, mv.legs * fade, bind.legMask);
            }

            ApplyPosture(bA);
            bind.Apply(bA, true);
            if (!bA.hasScale)
            {
                // squash no contato (clipes sem escala propria): 1 quadro amassado, volta em 2
                float cp = Mod(contactPhase, 1);
                float sq = cp < 1f / 6 ? 1 : cp < 2f / 6 ? 0.45f : 0;
                float sy = 1 - 0.1f * sq, sxz = 1 / Mathf.Sqrt(sy);
                body?.Scl(new Vector3(sxz, sy, sxz));
            }

            int fe = ex >= 0 ? ex : exprBase;
            float ts = Time.time;
            if (ts > blinkAt) { if (ts > blinkAt + 0.083f) blinkAt = ts + 3 + UnityEngine.Random.value * 2; else if (fe == 0 || fe == 1) fe = 3; }
            SetFace(fe);
            return alive;
        }

        // ------------------------------------------------------------ Boi assado
        static readonly HashSet<string> BoiSide = new() { "chifrada", "oferta" };
        bool PoseBoiBaked(double sb, string idle, float speed01, string move, double t0, double hit, float lenB, int alt)
        {
            double b = Step12(sb);
            AnimClipsSO.Clip c = null; string mode = null; float lt = 0; bool alive = false;
            if (move != null)
            {
                mode = BoiMode(move); c = clips.Get("boi", mode);
                if (c == null) return PoseBoi(sb, idle, speed01, move, t0, hit, lenB, alt);
                if (c.contact > 0)
                {   // o golpe (contato) cai em hit
                    lt = sb < hit ? (float)(c.contact * Math.Max(0, b - t0) / Math.Max(1e-3, hit - t0)) : (float)(c.contact + (b - hit));
                    alive = sb < Math.Max(t0 + lenB, hit + (c.len - c.contact));
                }
                else
                {
                    lt = (float)(b - t0); if (c.hold) lt = Mathf.Min(lt, c.len);
                    alive = sb < t0 + Math.Max(0.25, lenB);
                }
            }
            if (!alive)
            {
                mode = BoiMode(idle);
                if (mode == "correPovo" && speed01 < 0.3f) mode = "bambole";
                c = clips.Get("boi", mode);
                if (c == null) return PoseBoi(sb, idle, speed01, null, t0, hit, lenB, alt);
                lt = Mod((float)b, c.len); alt = 0;
            }
            bA.Sample(c, lt);
            if (alt == 1 && BoiSide.Contains(mode)) bA.Mirror();
            XFade(mode + (alt == 1 ? "/L" : ""), sb);
            bind.Apply(bA, true);

            // olhos (expr do clipe: 0 aberto, 1 meio, 2 arregalado, 3 fechado, 4 tonto) e piscar
            int ev = MoveExprBaked(c, c.loop ? Mod(lt, c.len) : lt);
            float lidS = ev == 1 ? 0.55f : ev == 2 ? 0.02f : ev == 3 ? 1f : ev == 4 ? 0.5f : 0.08f;
            if (ev <= 0 && Mathf.FloorToInt(Time.time * 1000f / 83f) % 48 == 0) lidS = 1;
            if (lidL != null) lidL.t.localScale = new Vector3(lidL.RestScale.x, lidS, lidL.RestScale.z);
            if (lidR != null) lidR.t.localScale = new Vector3(lidR.RestScale.x, lidS, lidR.RestScale.z);
            float es = ev == 2 ? 1.15f : 1f; eyeL?.Scl(Vector3.one * es); eyeR?.Scl(Vector3.one * es);
            return alive;
        }

        // ------------------------------------------------------------ Povo assado: loop por pessoa (variacao pela fase), pulinho quando pedem
        /// <summary>0..1 estavel por ator (povo): escolhe o loop e a amplitude.</summary>
        public float variant;
        static readonly int HypeId = Shader.PropertyToID("_PSX_Hype");
        static readonly string[] CrowdIdle = { "palmas", "balanco", "acena", "palmas" };
        bool PoseCrowdBaked(double sb, bool req, double t0, float lenB)
        {
            double qb = Step12(sb + phase);
            float h = variant;                                                            // sorteio estavel por pessoa (ActorRig)
            bool alive = req && sb < t0 + lenB;
            // empolgacao global do JUICE (0..1): amplitude cresce com ela; acima de 0,7 uma parte crescente do povo pula
            float hype = Mathf.Clamp01(Shader.GetGlobalFloat(HypeId));
            bool cheer = alive || (hype > 0.7f && ((h * 3.7f) % 1f) < (hype - 0.7f) / 0.3f * 0.8f);
            var c = cheer ? clips.Get("povo", "pulinho") : null;
            if (c == null) c = clips.Get("povo", CrowdIdle[(int)(h * CrowdIdle.Length) % CrowdIdle.Length]) ?? clips.Get("povo", "palmas");
            bA.Sample(c, Mod((float)qb, c.len));
            float amp = (0.8f + 0.4f * ((h * 7.13f) % 1f)) * Mathf.Lerp(0.85f, 1.2f, hype); // +-20% por pessoa, x0,85..1,2 pela empolgacao
            if (cheer) amp = Mathf.Min(amp, 1f);   // o pulinho ja tem os bracos no alto: nao passa da vertical
            bA.Scale(amp);
            bind.Apply(bA, true);
            return alive;
        }

        // ------------------------------------------------------------ crossfade curto entre clipes assados (Boi)
        // Quando o clipe muda, os 2 quadros seguintes (12 fps) misturam a ultima pose mostrada com a nova (50%, 85%),
        // e no 3o quadro a nova assume inteira. Nao mexe no tempo dos clipes (contato continua em hit).
        BakedPose bLast, bFrom; string xKey; double xStart = double.NaN;
        static readonly float[] XFadeW = { 0.5f, 0.85f };
        void XFade(string key, double sb)
        {
            if (bLast == null) { bLast = new BakedPose(bind.rig); bFrom = new BakedPose(bind.rig); xKey = key; bLast.CopyFrom(bA); return; }
            if (key != xKey) { bFrom.CopyFrom(bLast); xKey = key; xStart = sb; }
            int f = double.IsNaN(xStart) ? 99 : (int)Math.Floor((sb - xStart) * 6 + 1e-4);
            if (f >= 0 && f < XFadeW.Length)
            {
                bFrom.Blend(bA, XFadeW[f], XFadeW[f], null);   // bFrom <- lerp(bFrom, bA, w)
                bA.CopyFrom(bFrom);
                bFrom.CopyFrom(bLast);                          // a origem fica fixa durante a mistura
            }
            else
            {
                if (f < 0) xStart = double.NaN;                 // o tempo voltou (seek/captura): sem mistura
                bLast.CopyFrom(bA);                             // durante a mistura bLast guarda a origem
            }
        }

        // ------------------------------------------------------------ postura do personagem (por cima de todos os clipes)
        // O bind pose dos modelos e ereto; quem tem corpo proprio (Dede: corcunda de ~20 graus, ref-personagens) recebe aqui
        // uma curva fixa somada a qualquer passo. As rotacoes do assado sao absolutas no espaco do modelo: curvar o peito leva
        // ombros e cabeca junto; a cabeca mantem a orientacao (olha para a frente) e os bracos curvam so metade.
        /// <summary>Nome do modelo (ActorRig): escolhe a postura. null = ereto.</summary>
        public string posture;
        int[] postureIx;
        void ApplyPosture(BakedPose pose)
        {
            if (posture != "dede") return;
            if (postureIx == null)
            {
                var names = new[] { "hips", "chest", "head", "uArmL", "uArmR" };
                postureIx = new int[names.Length];
                for (int i = 0; i < names.Length; i++) postureIx[i] = System.Array.IndexOf(bind.rig.bones, names[i]);
            }
            float[] deg = { 5f, 20f, 6f, 10f, 10f };   // quadril, peito (a corcunda), cabeca (so um pouco para baixo), bracos
            for (int i = 0; i < postureIx.Length; i++)
            {
                int k = postureIx[i]; if (k < 0) continue;
                pose.q[k] = Quaternion.AngleAxis(deg[i], Vector3.right) * pose.q[k];   // +X do modelo = curva para a frente (+Z)
            }
        }

        static int MoveExprBaked(AnimClipsSO.Clip c, float lt) { int ex = -1; foreach (var e in c.expr) if (lt >= e.x) ex = (int)e.y; return ex; }
    }
}
