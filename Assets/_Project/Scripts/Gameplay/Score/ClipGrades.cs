using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// Regua unica do folguedo por clipe (porte de js/game/clip.js + score.js, V4 REV_UX 7 / REV_GAMEPLAY C5).
    /// Acerto/chance por clipe a partir dos eventos; fita vale meio. ESTRELA >= 97%, MESTRE >= 90%, CONTRAMESTRE >= 75%,
    /// EMBAIXADOR >= 40%, abaixo disso sem selo. Carregado pelo povo (5 falhas no cp) = no maximo EMBAIXADOR.
    /// O selo sai (ClipGrade) quando o clipe seguinte comeca; Final() fecha o ultimo.
    /// </summary>
    public sealed class ClipGrades
    {
        public static (string name, string hex)[] Grades => FolguedoGrades.All;
        public const int Embaixador = 1;

        public sealed class Stat { public int ok, n, p, miss; public float w, wok; public bool carried; }

        readonly GameContext g;
        public readonly Dictionary<string, Stat> stats = new();
        public readonly Dictionary<string, int> medals = new();   // -1 = sem selo
        readonly List<string> order = new();
        /// <summary>Pontos por clipe (ScoreGain) e o rank estilo Sayonara contra o maximo do piloto perfeito (Resources/score_max.json).</summary>
        public readonly Dictionary<string, int> score = new();
        public readonly Dictionary<string, string> ranks = new();
        readonly List<(string id, double sb, int pts)> gains = new();
        int ScoreOf(string id) { int t = 0; foreach (var x in gains) if (x.id == id) t += x.pts; return t; }
        [System.Serializable] public sealed class MaxTable { public List<string> ids = new(); public List<int> max = new(); }
        static Dictionary<string, int> maxById;
        public static int MaxOf(string id)
        {
            if (maxById == null)
            {
                maxById = new();
                var ta = Resources.Load<TextAsset>("score_max");
                if (ta != null) { var t = JsonUtility.FromJson<MaxTable>(ta.text); for (int i = 0; i < t.ids.Count && i < t.max.Count; i++) maxById[t.ids[i]] = t.max[i]; }
            }
            return maxById.TryGetValue(id, out var m) ? m : 0;
        }
        /// <summary>Indice 0..3 na ScoreRanks (-1 = abaixo do BRONZE ou sem regua).</summary>
        public static int RankIndex(int pts, int max) { if (max <= 0) return -1; int r = -1; for (int i = 0; i < 4; i++) if (pts >= ScoreRanks.Pct[i] * max) r = i; return r; }
        public static string RankOf(int pts, int max) { int r = RankIndex(pts, max); return r < 0 ? "" : ScoreRanks.Names[r]; }
        public static int[] Thresholds(int max) => max <= 0 ? null : new[] { Mathf.CeilToInt(ScoreRanks.Pct[0] * max), Mathf.CeilToInt(ScoreRanks.Pct[1] * max), Mathf.CeilToInt(ScoreRanks.Pct[2] * max), Mathf.CeilToInt(ScoreRanks.Pct[3] * max) };
        /// <summary>Pontos que faltam para o proximo rank (0 no PLATINA ou sem regua).</summary>
        public static int Falta(int pts, int max) { var t = Thresholds(max); if (t == null) return 0; foreach (var x in t) if (pts < x) return x - pts; return 0; }
        string liveClip;
        void PublishLive(string id)
        {
            if (id != liveClip) { liveClip = id; g.stage.clipRanks = id != null ? Thresholds(MaxOf(id)) : null; }
            g.stage.clipScore = id != null ? ScoreOf(id) : 0;
        }

        public ClipGrades(GameContext ctx)
        {
            g = ctx;
            var e = g.events;
            e.RunCollect += n => Hit(n.sb, true, false, 0.5f);
            e.RunMiss += n => Hit(n.sb, false, false, 0.5f);
            e.RunGolpe += a => { if (a.ok && !string.IsNullOrEmpty(a.target)) Hit(a.sb, true, true, 1); };
            e.RunHit += h => Hit(h.sb, false, false, 1);
            e.RunJump += a => { if (a.ok && a.target != "vazio") Hit(a.sb, true, false, 1); };   // ok=false = aviso de erro do obstaculo (o RunHit ja conta)
            e.FightJudge += j => Hit(j.sb, j.j != Judgement.Miss, j.j == Judgement.Espelho, 1);
            e.FocusJudge += j => Hit(j.sb, j.j != Judgement.Miss, j.j == Judgement.Espelho, 1);
            e.ClipEnter += OnClipEnter;
            e.ScoreGain += s => { if (!string.IsNullOrEmpty(s.clipId)) { gains.Add((s.clipId, s.sb, s.pts)); PublishLive(s.clipId); } };
            e.CpRewind += c => { gains.RemoveAll(x => x.sb >= c.targetSb - 1e-6); PublishLive(liveClip); };   // a tentativa refeita nao soma duas vezes
        }

        ClipDef ClipAt(double sb) => g.clips ? g.clips.At(sb) : null;

        Stat StatOf(double sb)
        {
            var c = ClipAt(sb); if (c == null) return null;
            if (!stats.TryGetValue(c.id, out var s)) { s = new Stat(); stats[c.id] = s; order.Add(c.id); }
            return s;
        }

        void Hit(double sb, bool ok, bool perfect, float wt)
        {
            var m = g.Mode; if (m != GamePhase.Run && m != GamePhase.Focus && m != GamePhase.Fight) return;
            var s = StatOf(sb); if (s == null) return;
            s.n++; s.w += wt; if (ok) { s.ok++; s.wok += wt; } else s.miss++;
            if (perfect) s.p++;
        }

        public void MarkCarried(double sb) { var s = StatOf(sb); if (s != null) s.carried = true; }

        /// <summary>Selo de 0..4 (Grades) ou -1 sem selo / poucas chances.</summary>
        public static int MedalOf(Stat s, out float pct)
        {
            pct = 0; if (s == null || s.n < 3) return -1;
            pct = s.w > 0 ? s.wok / s.w : (float)s.ok / s.n;
            int m = pct >= 0.97f ? 4 : pct >= 0.9f ? 3 : pct >= 0.75f ? 2 : pct >= 0.4f ? 1 : -1;
            if (m > Embaixador && s.carried) m = Embaixador;
            return m;
        }

        public int MedalOf(string id, out float pct) { stats.TryGetValue(id, out var s); return MedalOf(s, out pct); }

        void OnClipEnter(ClipEvent e)
        {
            if (!g.clips) return;
            int i = g.clips.clips.FindIndex(c => c.id == e.id);
            var prev = i > 0 ? g.clips.clips[i - 1] : null;
            if (prev != null) Close(prev, e.sb);
            PublishLive(e.id);
        }

        void Close(ClipDef c, double sb)
        {
            if (medals.ContainsKey(c.id) || !stats.ContainsKey(c.id)) return;
            int m = MedalOf(c.id, out float pct); medals[c.id] = m; score[c.id] = ScoreOf(c.id);
            int pts = ScoreOf(c.id), mx = MaxOf(c.id), ri = RankIndex(pts, mx);
            if (ri > 0 && stats[c.id].carried) ri = 0;   // carregado pelo povo: no maximo BRONZE
            string rk = ri < 0 ? "" : ScoreRanks.Names[ri]; ranks[c.id] = rk;
            // decisao do lider: a regua unica e a do placar; grade = indice do rank (0..3, -1 sem)
            g.events.RaiseClipGrade(new GradeEvent { clipId = c.id, title = c.title, grade = ri, pct = pct, carried = stats[c.id].carried, sb = sb, score = pts, max = mx, rank = rk });
        }

        /// <summary>Fecha o clipe em andamento (fim da partida).</summary>
        public void Final(double sb) { var c = ClipAt(sb - 0.01); if (c != null) Close(c, sb); }

        /// <summary>Linhas para a tela final: um clipe por linha, com selo.</summary>
        public IEnumerable<string> Lines()
        {
            foreach (var id in order)
            {
                var c = g.clips ? g.clips.clips.Find(x => x.id == id) : null;
                int pts = score.TryGetValue(id, out var sv) ? sv : ScoreOf(id), mx = MaxOf(id);
                string rk = ranks.TryGetValue(id, out var r) ? r : RankOf(pts, mx);
                yield return $"{(c != null && !string.IsNullOrEmpty(c.title) ? c.title : id.ToUpperInvariant())}  {(string.IsNullOrEmpty(rk) ? "-" : rk)}  {pts}  {Falta(pts, mx)}";
            }
        }

        /// <summary>Nota geral para o carimbo: soma dos pontos das secoes contra a soma dos maximos.</summary>
        public string Overall() { int p = 0, mx = 0; foreach (var id in order) { p += ScoreOf(id); mx += MaxOf(id); } var r = RankOf(p, mx); return string.IsNullOrEmpty(r) ? "-" : r; }

        public void ResetAll() { stats.Clear(); medals.Clear(); order.Clear(); score.Clear(); ranks.Clear(); gains.Clear(); }
    }
}
