using UnityEngine;

namespace LevantaBoi.Core
{
    /// <summary>Julgamento de um toque contra o grid. Nomes do protoF: ESPELHO, BOM, RASPOU, XI.</summary>
    public enum Judgement { Miss = 0, Raspou = 1, Bom = 2, Espelho = 3 }

    public static class JudgementText
    {
        public static string Name(Judgement j) => j switch
        {
            Judgement.Espelho => "ESPELHO!",
            Judgement.Bom => "BOM",
            Judgement.Raspou => "RASPOU",
            _ => "XI...",
        };
    }

    /// <summary>Todo payload com som traz sb (batida da musica) e dsp (instante no relogio de audio, ja no grid).</summary>
    public struct BeatSignal { public double sb, dsp; }

    public struct NoteEvent { public double sb, dsp; public int midi; public float vel; public bool gold; public Vector3 pos; public int line; public Judgement j; }

    public struct HitEvent { public double sb, dsp; public Vector3 pos; public int folego; public string kind; }

    public struct ActionEvent { public double sb, dsp; public Vector3 pos; public string target; public bool ok;
        /// <summary>PLAYTEST_1: desvio do toque em segundos (+ = TARDE, - = CEDO); NaN = sem toque. 0 quando nao se aplica.</summary>
        public double err; }

    /// <summary>Aviso de obstaculo da corrida. right/fwd = eixos da pista no obstaculo (o espelho de chao 3D se deita neles); halfW = meia largura do obstaculo.</summary>
    public struct ObstacleWarnEvent { public double sb, dsp, hitSb; public string kind; public int side; public Vector3 pos, right, fwd; public float halfW; public bool press;
        /// <summary>Rodada 5: auto = o Tonho passa sozinho (espelho de chao); tension = momento de tensao (tecla 3D, sem aro/chip).</summary>
        public bool auto, tension; }

    /// <summary>
    /// Rodada 5, momento de tensao (Gameplay -> Feel/UI). kind: start (comeca a contagem: startSb..hitSb), move (o alvo mudou: cesto),
    /// ok (a tecla venceu; dsp = quando soa), miss (bateu), end (passou sem tecla e sem batida). where: run (obstaculo) | focus.
    /// obj = banco | masc | platibanda | cesto | foco; act = ginga | golpe; verb = legenda (PULA!, GOLPE!, REBATE!...).
    /// </summary>
    public struct TensionEvent { public string kind, id, where, obj, act, verb; public double sb, dsp, startSb, hitSb, endSb; public Vector3 pos, right, fwd; }

    public struct JudgeEvent
    {
        public string source, id, act; public int index; public Judgement j; public double sb, dsp; public int midi; public Vector3 pos;
        /// <summary>V4: seta errada = raspou fraco (passo torto); train = 1a frase da roda (erro sem custo); why = motivo do erro.</summary>
        public bool wrong, train; public string why;
        /// <summary>PLAYTEST_1: desvio do toque em segundos (+ = TARDE, - = CEDO); NaN no erro sem toque (passou da janela).</summary>
        public double err;
    }

    /// <summary>pos = pe do Tonho no instante (VFX do estouro do foco).</summary>
    public struct FocusEvent { public string id, title, target, where; public double sb, dsp; public int bars; public float timeScale; public bool ok; public Vector3 pos; }

    public struct PromptEvent { public string id, act; public int index; public double sb, dsp, promptSb; public float hold; }

    public struct CheckpointEvent { public string id, reason, toId; public double sb, dsp, targetSb; public bool offerSkip, carried; public int fails, assist; }

    public struct ClipEvent { public string id, title, mec, pal; public double sb, dsp; public int bars; }

    public struct FightEvent { public string kind, name, move, from, dir, act, stage; public int index; public double sb, dsp, hitSb; public int midi; public bool perfect; }

    public struct ScoreEvent { public int score, chain, mult, folego, tied; public bool fever; }

    /// <summary>FEVER "BAQUE VIRADO" (V4): kind = on | warn | off. dsp = proxima semicolcheia; reason so no off.</summary>
    public struct FeverEvent { public string kind, reason; public double sb, dsp; }

    /// <summary>A regua unica do folguedo (V4): indice 0..4, nome e cor.</summary>
    public static class FolguedoGrades
    {
        public static readonly (string name, string hex)[] All =
        {
            ("BRINCANTE", "#E8879C"), ("EMBAIXADOR", "#4A79E0"), ("CONTRAMESTRE", "#D7263D"), ("MESTRE", "#FFC233"), ("ESTRELA", "#E8F7FF"),
        };
    }

    /// <summary>Selo do folguedo de um clipe que acabou (V4, regua unica). grade -1 = sem selo.</summary>
    public struct GradeEvent { public string clipId, title; public int grade; public float pct; public bool carried; public double sb;
        /// <summary>Placar estilo Sayonara (pedido do usuario): pontos do clipe, maximo (piloto perfeito, Resources/score_max.json; 0 = sem tabela),
        /// rank = "" / BRONZE / PRATA / OURO / PLATINA (>= 40/60/80/95% do maximo).</summary>
        public int score, max; public string rank; }
    /// <summary>Cada ganho de pontos: pts = base x mult (mult = corrente x FEVER), pos = onde aconteceu (para o "+N"), why = o que foi.</summary>
    public struct ScoreGainEvent { public int pts, basePts, mult, total; public Vector3 pos; public bool hasPos; public string why, clipId; public double sb; }
    /// <summary>A regua unica do placar (decisao do lider): por pontos, BRONZE/PRATA/OURO/PLATINA a 40/60/80/95% do maximo da secao.</summary>
    public static class ScoreRanks { public static readonly string[] Names = { "BRONZE", "PRATA", "OURO", "PLATINA" }; public static readonly float[] Pct = { 0.4f, 0.6f, 0.8f, 0.95f }; }
}
