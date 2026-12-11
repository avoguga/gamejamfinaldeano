using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using LevantaBoi.Rhythm;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// O fim da musica, sem falha (protoF estados "cine": fight.js cinePress/cineAuto + stage.js morre/ride/levantada):
    ///   LEVANTA (LV = 352): LV2-15 MORRE, as setas guiam uma fita-vagalume, cada nota da toada lenta que ela toca acende uma
    ///   vela na roda; LV15-32 PALMAS no tempo (o povo junto); LV30 a LEVANTADA (o Boi levanta, 1 batida de silhueta);
    ///   LV32-64 GARUPA, o Tonho monta o Boi que galopa em volta da roda e as setas levam para o cordao de dentro/fora para
    ///   pegar as fitas que faltaram. FESTA (416-448): danca livre, foco MESURA (cine, sem castigo). FIM (448): resultado.
    /// Medidas do protoF x1,33 (a roda da Unity e maior: espacamento 3,2 contra 2,4).
    /// </summary>
    public sealed class FinaleSystem
    {
        public const double LV0 = 352, Festa = 416, Fim = 448;
        const float K = 1.33f;
        static double LV(double o) => LV0 + o;

        readonly GameContext g; readonly Transform root; readonly Action<Vector3, int> burst;
        Vector3 C, ax, side;

        public FinaleSystem(GameContext ctx, Transform parent, Action<Vector3, int> burst)
        {
            g = ctx; this.burst = burst;
            root = new GameObject("Finale").transform; root.SetParent(parent, false);
        }

        public void Build(Vector3 center, Vector3 axis)
        {
            C = center; ax = new Vector3(axis.x, 0, axis.z).normalized; side = new Vector3(ax.z, 0, -ax.x);
        }

        public static bool Owns(double sb) => sb >= LV0 - 1e-6;

        // ------------------------------------------------------------ estado
        sealed class MNote { public double b; public int m; public float x; public string state; }
        sealed class RFita { public double b; public float r; public string state; public Transform t; }
        readonly List<MNote> notes = new();
        readonly List<RFita> fitas = new();
        readonly List<Transform> velas = new();
        bool morreBuilt, rideBuilt, levantou;
        float fx, rideR = 4.8f; double lastSb = double.NaN, lastStrike = -99, autoC = -99;
        Transform fly, tgt;
        public int Velas { get; private set; }
        public int RideOk { get; private set; }
        public int Palmas { get; private set; }

        /// <summary>Recomeco (checkpoint / largada no meio): tudo a partir de sb volta a valer.</summary>
        public void ResetFrom(double sb)
        {
            if (sb < LV(2)) { morreBuilt = false; foreach (var v in velas) if (v) v.gameObject.SetActive(false); Velas = 0; }
            if (sb < LV(31)) { rideBuilt = false; foreach (var f in fitas) if (f.t) f.t.gameObject.SetActive(false); fitas.Clear(); RideOk = 0; rideR = 4.8f; }
            levantou = sb >= LV(31);   // largada depois da Levantada: ela ja aconteceu
            lastSb = double.NaN; lastStrike = -99; autoC = -99;
            hintNext = 0; while (hintNext < HintAt.Length && HintAt[hintNext].b < sb - 0.5) hintNext++;
        }

        // ------------------------------------------------------------ por quadro
        public void Update(float dt, double sb)
        {
            float dsb = double.IsNaN(lastSb) ? 0 : (float)Math.Max(0, sb - lastSb); lastSb = sb;
            float dts = Mathf.Min(0.1f, dsb * (float)g.Spb(sb));
            if (sb >= LV(30) && !levantou) Levantada(sb);
            Hints(sb);
            Cue(sb);
            Morre(sb, dts);
            Ride(sb, dts);
            Stage(sb);
            if (g.auto) Auto(sb);
        }

        void Stage(double sb)
        {
            var tonP = C - ax * (2.4f * K); var boiP = C + ax * (1.6f * K);
            var tonF = ax; var boiF = -ax;
            string tIdle = "pisada", bIdle = "bambole";
            bool ride = sb >= LV(32) && sb < Festa;
            if (sb < LV(30)) { bIdle = "caido"; tIdle = sb >= LV(16) ? "palma" : sb >= LV(2) ? "triste" : "pisada"; }
            else if (sb < LV(32)) { bIdle = "levanta"; tIdle = "vibra"; }
            else if (ride)
            {
                var (p, f) = RideAt(sb);
                boiP = p; boiF = f; var seat = (g.boi as ActorRig)?.Seat; tonP = seat != null ? seat.position : p + Vector3.up * (1.45f * Sizes.Boi);   // BoiScale: o assento do modelo tonF = f; tIdle = "sentado"; bIdle = "correPovo";
            }
            else
            {   // festa: trupe / ginga / giro / pisada alternando por 4 batidas (protoF stage.js groove festa)
                int ph = (int)Math.Floor(sb / 4) % 4; tIdle = ph == 0 ? "trupe" : ph == 1 ? "ginga" : ph == 2 ? "giro" : "pisada"; bIdle = "bambole";
            }
            g.stage.tonPos = tonP; g.stage.boiPos = boiP; g.stage.fightCenter = C; g.stage.fightAxis = ax;
            g.stage.rideOn = ride; if (ride) { g.stage.ridePos = boiP; g.stage.rideFwd = boiF; }
            if (g.tonho != null) { g.tonho.DanceIdle = tIdle; g.tonho.SetPose(tonP, tonF, 0, 0, 0); }
            if (g.boi != null) { g.boi.DanceIdle = bIdle; g.boi.SetPose(boiP, boiF, 0, 0, 0); }
        }

        // dicas (protoF hud.js levanta/festa): uma vez por trecho, so quando o trecho comeca de verdade
        // as dicas de tecla de Morre/palmas/garupa sao desenhadas pelo HUD (stage.finaleCue); aqui so o letreiro da festa
        static readonly (double b, double end, string text)[] HintAt =
        {
            (Festa, Festa + 20, "FESTA! DANCE COM ESPAÇO E SETAS"),
        };
        int hintNext;
        // dica do HUD: inteira nos 2 primeiros ciclos (8 batidas) do trecho, depois some em 1 batida
        void Cue(double sb)
        {
            string c = null; double b0 = 0, b1 = 0;
            if (sb >= LV(2) && sb < LV(15)) { c = "morre"; b0 = LV(2); b1 = LV(15); }
            else if (sb >= LV(15) && sb < LV(30)) { c = "palmas"; b0 = LV(16); b1 = LV(30); }
            else if (sb >= LV(32) && sb < LV(64)) { c = "garupa"; b0 = LV(32); b1 = LV(64); }
            g.stage.finaleCue = c;
            if (c == null) { g.stage.finaleCueA = 0; return; }
            double t = sb - b0;
            g.stage.finaleCueA = t < 8 ? 1f : Mathf.Clamp01((float)(9 - t));
            if (c == "palmas") g.stage.finaleCueA = t < 8 ? 1f : 0.35f;   // as contas do compasso ficam fracas ate o fim (o tempo e o jogo)
            g.stage.finaleFlyOn = fly && fly.gameObject.activeSelf; if (fly) g.stage.finaleFly = fly.position;
        }
        void Hints(double sb)
        {
            while (hintNext < HintAt.Length && sb >= HintAt[hintNext].b)
            {
                var h = HintAt[hintNext++]; if (sb < h.end) g.Caption(h.text);
            }
        }

        // ------------------------------------------------------------ LV30: a Levantada
        void Levantada(double sb)
        {
            levantou = true; g.st.boiUp = true; g.st.boiDown = false;
            double b = Math.Max(sb, LV(30)); double dsp = g.cond.DspOfSb(b);
            g.At(dsp, () =>
            {
                g.boi?.SetMove("levanta", b, 2);
                g.events.RaiseTitleCard("LEVANTA!", 0.6f);
                g.events.RaiseCutFlash(0.3f);
                g.stage.Kick(8);
                burst?.Invoke(g.stage.boiPos + Vector3.up * 2.2f, 140);
            });
            g.events.RaiseFinale(new FightEvent { kind = "levantada", sb = b, dsp = dsp, index = g.st.tied });
        }

        // ------------------------------------------------------------ LV2-15: o Morre (vagalume e velas)
        void MorreBuild()
        {
            morreBuilt = true; fx = 0; notes.Clear();
            var ns = new List<SongNote>(); g.song.NotesIn(LV(3), LV(14), ns);
            ns.RemoveAll(n => Math.Abs(n.b - Math.Round(n.b)) > 0.01);
            if (ns.Count == 0) return;
            double c = 0; foreach (var n in ns) c += n.m; c /= ns.Count;
            double lastB = -9;
            foreach (var n in ns) { if (n.b - lastB < 1.5) continue; lastB = n.b; notes.Add(new MNote { b = n.b, m = n.m, x = Mathf.Clamp((float)((n.m - c) / 5), -1, 1) * 2.6f * K }); }
        }

        void Morre(double sb, float dt)
        {
            bool live = sb >= LV(2) && sb < LV(15), keep = sb >= LV(2) && sb < LV(30);
            if (!keep)
            {
                if (fly) fly.gameObject.SetActive(false); if (tgt) tgt.gameObject.SetActive(false);
                if (!(sb >= LV(2) && sb < Festa)) foreach (var v in velas) if (v) v.gameObject.SetActive(false);
                return;
            }
            if (!morreBuilt) MorreBuild();
            var cam = Camera.main; Vector3 camR = cam ? cam.transform.right : side; camR.y = 0; camR = camR.sqrMagnitude > 1e-4f ? camR.normalized : side;
            MNote nx = null; foreach (var n in notes) if (n.state == null && n.b > sb - 0.1) { nx = n; break; }
            if (g.auto) fx += ((nx != null ? nx.x : 0) - fx) * Mathf.Min(1, dt * 8);
            else fx = Mathf.Clamp(fx + (g.input ? g.input.Steer : 0) * 6 * K * dt, -3 * K, 3 * K);
            float k = Mathf.Clamp01((float)((sb - LV(2)) / 13)), y = 0.8f + k * 4.2f;
            fly ??= Gem("Vagalume", "#FFE08A", new Vector3(0.55f, 0.9f, 0.55f));
            fly.gameObject.SetActive(live);
            fly.position = C + camR * fx + Vector3.up * (y + Mathf.Sin((float)sb * Mathf.PI) * 0.12f); fly.rotation = Quaternion.Euler(0, (float)sb * 170, 0);
            tgt ??= Gem("Alvo", "#F2A65A", new Vector3(0.45f, 0.45f, 0.45f));
            tgt.gameObject.SetActive(live && nx != null && nx.b - sb < 2);
            if (nx != null) { float ky = 0.8f + Mathf.Clamp01((float)((nx.b - LV(2)) / 13)) * 4.2f; tgt.position = C + camR * nx.x + Vector3.up * ky; tgt.rotation = Quaternion.Euler(0, -(float)sb * 115, 0); }
            for (int i = 0; i < notes.Count; i++)
            {
                var n = notes[i];
                if (n.state == null && live && sb >= n.b)
                {
                    if (Mathf.Abs(fx - n.x) < 0.9f * K)
                    {
                        n.state = "ok"; g.AddScore(50); Velas++;
                        var s = g.SchedAt(Math.Ceiling(sb * 4 - 1e-6) / 4); g.PlayNote(n.b, s.dsp, 0.7f, n.m);
                        g.events.RaiseFinale(new FightEvent { kind = "vela", index = i, sb = n.b, dsp = s.dsp, midi = n.m });
                    }
                    else n.state = "x";
                }
                while (velas.Count <= i) velas.Add(null);
                if (n.state == "ok" && !velas[i]) velas[i] = Vela(i);
                if (velas[i])
                {
                    velas[i].gameObject.SetActive(n.state == "ok");
                    float a = Mathf.PI * 0.5f + i * (Mathf.PI * 2 / Mathf.Max(8, notes.Count));
                    velas[i].position = C + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (3.6f * K);
                }
            }
        }

        // ------------------------------------------------------------ LV32-64: a garupa
        const float RideIn = 2.4f * K * Sizes.Boi, RideOut = 4.8f * K, RideMid = 3.6f * K;
        (Vector3 pos, Vector3 fwd) RideAt(double sb)
        {
            float a = Mathf.PI + (float)(sb - LV(32)) * Mathf.PI * 2 / 16;
            float r = Mathf.Lerp(1.8f * K * Sizes.Boi, rideR, LBMath.Smooth((float)((sb - LV(32)) / 4)));
            var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            return (C + o * r, new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)));
        }

        void Ride(double sb, float dt)
        {
            bool live = sb >= LV(32) && sb < LV(64);
            if (live && !rideBuilt) RideBuild();
            if (sb >= LV(32) && sb < Festa)
            {
                float want;
                if (g.auto) { RFita nx = null; foreach (var f in fitas) if (f.state == null && f.b > sb - 0.1) { nx = f; break; } want = nx != null && nx.b - sb < 1.2 ? nx.r : RideMid; }
                else { float st = g.input ? g.input.Steer : 0; want = Mathf.Lerp(RideMid, st > 0 ? RideOut : RideIn, Mathf.Abs(st)); }   // na Unity a direita da garupa e o lado de fora: -> FORA, <- DENTRO
                rideR += (want - rideR) * (1 - Mathf.Exp(-dt * 9));
            }
            for (int k = 0; k < fitas.Count; k++)
            {
                var f = fitas[k];
                bool vis = live && (f.state == null ? f.b - sb < 6 : f.state == "x" && sb - f.b < 0.6);
                if (f.t) f.t.gameObject.SetActive(vis);
                if (!vis) continue;
                float a = Mathf.PI + (float)(f.b - LV(32)) * Mathf.PI * 2 / 16;
                f.t.position = C + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * f.r + Vector3.up * (3.0f + Mathf.Sin((float)sb * Mathf.PI + k) * 0.15f - (f.state == "x" ? (float)(sb - f.b) * 2.5f : 0));
                f.t.rotation = Quaternion.Euler(0, (float)sb * 115, 0);
                if (f.state == null && sb >= f.b)
                {
                    if (Mathf.Abs(rideR - f.r) < 0.9f * K)
                    {
                        f.state = "ok"; f.t.gameObject.SetActive(false); RideOk++;
                        if (g.st.tied < 24) { g.st.tied++; g.PublishScore(); }
                        g.AddScore(200);
                        var s = g.SchedAt(Math.Ceiling(sb * 4 - 1e-6) / 4); g.PlayNote(f.b, s.dsp, 0.9f);
                        burst?.Invoke(f.t.position, 12);
                        g.events.RaiseFinale(new FightEvent { kind = "rideCollect", index = k, sb = f.b, dsp = s.dsp });
                    }
                    else { f.state = "x"; g.events.RaiseFinale(new FightEvent { kind = "rideMiss", index = k, sb = f.b }); }
                }
            }
        }

        void RideBuild()
        {
            rideBuilt = true; foreach (var f in fitas) if (f.t) f.t.gameObject.SetActive(false); fitas.Clear();
            int miss = Math.Max(0, 24 - g.st.tied); if (miss == 0) return;
            double b0 = LV(34), span = 26, step = Math.Max(0.5, Math.Floor(span / miss * 2) / 2);
            int[] lanes = { 1, 1, 0, 0, 1, 0, 1, 1 };
            string[] cols = { "#C21E3A", "#F2B822", "#138A4A", "#2F6FD6", "#FF3FA4", "#FF7A1A" };
            for (int i = 0; i < miss; i++)
            {
                double b = b0 + i * step; if (b >= LV(63)) break;
                var t = Gem("FitaGarupa_" + i, cols[i % cols.Length], new Vector3(0.6f, 0.9f, 0.6f));
                fitas.Add(new RFita { b = b, r = lanes[i % 8] == 1 ? RideOut - 0.5f : RideIn + 0.4f, t = t });
            }
        }

        // ------------------------------------------------------------ entrada (palmas, danca livre)
        public void Press(string act, double heard)
        {
            double sb = g.SbOfHeard(heard); var q = g.Quantize(heard); var s = g.SchedAt(q.sb);
            if (sb >= LV(15) && sb < LV(32))
            {   // PALMAS: ritual, sem texto de julgamento; o AUDIO toca a palma (LevantaClap) no grid
                var j = g.Win.Judge(q.err);
                if (j == Judgement.Espelho || j == Judgement.Bom) { g.AddScore(j == Judgement.Espelho ? 100 : 50); Palmas++; }
                if (lastStrike != q.sb) { lastStrike = q.sb; g.events.RaiseLevantaPalma(new JudgeEvent { source = "levanta", act = "palma", j = j, sb = q.sb, dsp = s.dsp, pos = g.stage.tonPos }); }
                g.tonho?.SetMove("palma", q.sb, 1);
                return;
            }
            if (q.sb == lastStrike) return; lastStrike = q.sb;
            if (sb < LV(32)) return;   // Morre / Levantada: as setas guiam, o botao nao faz nada
            if (act == "golpe") { g.PlayNote(q.sb, s.dsp, 0.8f, -1, true); g.Sfx("alfaia", s.dsp, 0.4f); } else { g.Sfx("ganza", s.dsp, 0.8f); g.Sfx("triangulo", s.dsp, 0.3f); }
            g.AddScore(10);
            if (act == "golpe" && Math.Floor(q.sb) % 8 == 7) g.tonho?.SetMove("mesura", q.sb, 1);
            else g.tonho?.SetMove(act == "golpe" ? "trupe" : "ginga", q.sb, 1, act == "L" ? 1 : 0);
            var pp = g.stage.tonPos + Vector3.up * 1.8f; g.At(s.dsp, () => burst?.Invoke(pp, 12));
        }

        // piloto automatico: palmas LV16-30 em cada batida; danca da garupa ate o fim (protoF FT.cineAuto)
        void Auto(double sb)
        {
            double heard = g.Heard;
            double? want = sb >= LV(16) && sb < LV(30) ? Math.Floor(sb + 0.005) : sb >= LV(34) && sb < Fim - 2 ? Math.Floor(sb + 0.005) : (double?)null;
            if (want == null || autoC == want.Value || heard < g.HeardOf(want.Value) - 0.005) return;
            autoC = want.Value; if (g.BotSkip(want.Value)) return; Press(want.Value % 4 == 2 ? "ginga" : "golpe", g.HeardOf(want.Value) + g.BotErr());
        }

        // ------------------------------------------------------------ pecas
        Transform Gem(string name, string hex, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            var child = go.transform; child.localScale = scale;
            var r = go.GetComponent<MeshRenderer>(); var m = new Material(PsxMaterials.Lit(LBMath.Hex(hex), 1)); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // losango: o cubo de pe numa ponta
            var pivot = new GameObject(name + "_Pivo").transform; pivot.SetParent(root, false);
            go.transform.SetParent(pivot, false); go.transform.localRotation = Quaternion.Euler(45, 0, 45);
            return pivot;
        }

        Transform Vela(int i)
        {
            var pivot = new GameObject("Vela_" + i).transform; pivot.SetParent(root, false);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder); UnityEngine.Object.Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(pivot, false); body.transform.localScale = new Vector3(0.26f, 0.4f, 0.26f); body.transform.localPosition = new Vector3(0, 0.4f, 0);
            body.GetComponent<MeshRenderer>().sharedMaterial = new Material(PsxMaterials.Lit(LBMath.Hex("#F2E2C4"), 1));
            var flame = Gem("Chama_" + i, "#FFC233", new Vector3(0.22f, 0.36f, 0.22f)); flame.SetParent(pivot, false); flame.localPosition = new Vector3(0, 1.05f, 0);
            return pivot;
        }
    }
}
