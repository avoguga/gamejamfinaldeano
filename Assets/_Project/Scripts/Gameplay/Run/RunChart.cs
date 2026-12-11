using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using LevantaBoi.Rhythm;

namespace LevantaBoi.Gameplay
{
    public enum ItemState { None, Got, Miss, Other, Skip, Ok, Hit, Pass, Contra }

    public sealed class Fita
    {
        public int i, line, m;
        public double b;
        public float x;
        public bool gold, sched;
        public ItemState state;
    }

    public sealed class Obstacle
    {
        public int i;
        public double b, kick = double.NaN;
        public string kind, id;
        public float x, w = 0.85f;
        public bool hasX = true, jumpable = true, golpe, low, struck, jumped;
        /// <summary>PLAYTEST_1 P7: no FACIL, 1 a cada 2 obstaculos de tecla na 1a frase de cada secao sai (fica de cenario).</summary>
        public bool easy;
        /// <summary>Playtest do usuario: pular corda/varal nao faz sentido como tecla. auto = o Tonho pula sozinho (so animacao): sem marca, sem julgamento, sem erro.</summary>
        public bool auto;
        /// <summary>Rodada 5: momento de tensao (tecla 3D, tarjas, camera lenta). tensionOn = a contagem ja comecou nesta tentativa.</summary>
        public bool tension, tensionOn;
        public ItemState state;
    }

    /// <summary>
    /// Compilador da corrida (porte de TLC.compileChart em js/game/timeline.js): fitas a partir da melodia,
    /// obstaculos (TL + eventos dos clipes), checkpoints e focos. Valida as regras do B2 §7 (lista Errors).
    /// </summary>
    public sealed class RunChart
    {
        public const float HW = 3.4f;
        public readonly List<Fita> fitas = new();
        public readonly List<Obstacle> obst = new();
        public readonly List<CpDef> cps = new();
        public readonly List<FocusDef> focus = new();
        public readonly List<SetPieceDef> setPieces = new();
        public readonly Dictionary<int, int> lineCount = new();
        public readonly List<string> Errors = new();

        public static RunChart Compile(ChartDataSO tl, SongDataSO song, ClipSetSO clips)
        {
            var ch = new RunChart();
            ch.setPieces.AddRange(tl.setPieces);
            var src = new List<ObstacleDef>(tl.obst);
            if (clips != null)
                foreach (var c in clips.clips)
                    foreach (var e in c.eventos)
                    {
                        if (e.tipo == "varal") src.Add(new ObstacleDef { b = e.b, kind = "varal", low = true });
                        else if (e.tipo == "masc") src.Add(new ObstacleDef { b = e.b, kind = "masc", id = e.id });
                        else if (e.tipo == "banco" || e.tipo == "carroca" || e.tipo == "cesto") src.Add(new ObstacleDef { b = e.b, kind = e.tipo, side = e.side });
                    }
            src.Sort((a, b) => a.b.CompareTo(b.b));
            foreach (var c in tl.cps) ch.cps.Add(new CpDef { id = c.id, b = c.b, kind = "run" });
            for (int i = 0; i < src.Count; i++)
            {
                var o = src[i];
                var d = new Obstacle { i = i, b = o.b, kind = o.kind, id = string.IsNullOrEmpty(o.id) ? o.kind + "@" + o.b : o.id,   // JsonUtility deixa "" (nao null): todos os do tl dividiam a chave ""
                     x = o.side * 1.9f, w = o.w > 0 ? o.w : 0.85f };
                switch (o.kind)
                {
                    case "carroca": d.w = o.w > 0 ? o.w : 1.25f; d.jumpable = false; break;
                    case "varal": if (o.low) { d.w = 4.4f; d.low = true; d.jumpable = false; d.auto = true; } else { d.w = 1.3f; d.jumpable = false; } break;
                    case "platibanda": d.w = 4.4f; d.low = true; break;
                    case "masc": d.w = 0.75f; d.jumpable = false; d.golpe = true; break;
                    case "cesto": d.kick = o.b - 4; d.w = 0.6f; d.hasX = false; break;
                }
                ch.obst.Add(d);
            }
            bool NearObst(double b) { foreach (var o in ch.obst) if (Math.Abs(o.b - b) < 1.01) return true; return false; }

            int fi = 0; var notes = new List<SongNote>();
            for (int li = 0; li < tl.lines.Count; li++)
            {
                var L = tl.lines[li];
                song.NotesIn(L.b0, L.b1, notes);
                var keep = new List<SongNote>();
                foreach (var n in notes)
                {
                    double fr = ((n.b % 1) + 1) % 1;
                    bool ok = fr == 0 || (fr == 0.5 && L.every != 1 && (L.every == 0.5f || n.b >= 32));
                    if (!ok) continue;
                    bool skip = false; foreach (var r in L.skip) if (n.b >= r.x && n.b < r.y) { skip = true; break; }
                    if (skip || NearObst(n.b)) continue;
                    keep.Add(n);
                }
                if (keep.Count == 0) continue;
                double c = 0; foreach (var n in keep) c += n.m; c /= keep.Count;
                Fita prev = null;
                foreach (var n in keep)
                {
                    float x = (float)LBMath.Clamp((n.m - c) / 6.0, -0.85, 0.85) * HW * L.flat;
                    if (prev != null) { float lim = HW * 0.5f * (float)Math.Max(1, (n.b - prev.b) * 2); x = LBMath.Clamp(x, prev.x - lim, prev.x + lim); }
                    var f = new Fita { i = fi++, b = n.b, m = n.m, x = x, line = li };
                    ch.fitas.Add(f); prev = f;
                }
                foreach (var gb in L.gold) { int side = ((int)Math.Floor(gb)) % 2 == 1 ? 1 : -1; ch.fitas.Add(new Fita { i = fi++, b = gb, m = 88, x = side * HW * 0.92f, line = -1, gold = true }); }
            }
            ch.fitas.Sort((a, b) => a.b.CompareTo(b.b));
            foreach (var f in ch.fitas) if (f.line >= 0) ch.lineCount[f.line] = ch.lineCount.TryGetValue(f.line, out var k) ? k + 1 : 1;
            foreach (var f in tl.focus) if (f.where == "run") ch.focus.Add(f);
            ch.ApplyTensionPlan();
            ch.Validate();
            return ch;
        }

        /// <summary>
        /// Rodada 5 (REV_GAMEPLAY_UNITY, momentos de tensao): poucas teclas, grandes. Estes obstaculos de tecla viram TENSAO;
        /// todo outro obstaculo de tecla (banco, platibanda, mascarado, cesto) passa a AUTOMATICO: o Tonho passa sozinho
        /// (pulo so de animacao, espelho de chao, sem julgamento, sem erro, sem pontos). Desvio (carroca, varal alto) nao muda.
        /// </summary>
        public static readonly (string kind, double b)[] TensionPress = { ("banco", 44), ("masc", 60), ("platibanda", 90), ("cesto", 140), ("cesto", 172) };

        public static bool IsKeyObstacle(Obstacle o) => o.jumpable || o.golpe || o.kind == "cesto";

        public void ApplyTensionPlan()
        {
            foreach (var o in obst)
            {
                o.tension = false;
                if (o.auto || !IsKeyObstacle(o)) continue;
                bool press = false;
                foreach (var (k, b) in TensionPress) if (k == o.kind && Math.Abs(b - o.b) < 0.01) press = true;
                if (press) o.tension = true; else o.auto = true;
            }
        }

        void Validate()
        {
            foreach (var f in focus)
            {
                var cp = cps.Find(c => c.id == f.cp);
                if (cp == null || cp.b > f.bar - 2) Errors.Add($"foco {f.id} sem cp 2 batidas antes");
                if (f.bar % 2 != 0) Errors.Add($"foco {f.id} fora da linha de compasso");
            }
            foreach (var c in cps) if (c.b % 2 != 0) Errors.Add($"cp {c.id} fora da linha de compasso");
            foreach (var o in obst) if (o.hasX && !o.jumpable && Math.Abs(o.x) + o.w > HW - 0.6f && Math.Abs(o.x) < 0.01f) Errors.Add($"obstaculo {o.kind}@{o.b} sem passagem");
        }

        public bool LineComplete(int line)
        {
            if (line < 0) return false;
            foreach (var f in fitas) if (f.line == line && f.state != ItemState.Got && f.state != ItemState.Other) return false;
            return true;
        }
    }
}
