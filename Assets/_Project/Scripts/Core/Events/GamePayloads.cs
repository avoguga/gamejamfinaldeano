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

    public struct NoteEvent { public double sb, dsp; public int midi; public float vel; public bool gold; public Vector3 pos; public int line; }

    public struct HitEvent { public double sb, dsp; public Vector3 pos; public int folego; public string kind; }

    public struct ActionEvent { public double sb, dsp; public Vector3 pos; public string target; public bool ok; }

    public struct ObstacleWarnEvent { public double sb, dsp, hitSb; public string kind; public int side; public Vector3 pos; public bool press; }

    public struct JudgeEvent { public string source, id, act; public int index; public Judgement j; public double sb, dsp; public int midi; public Vector3 pos; }

    public struct FocusEvent { public string id, title, target, where; public double sb, dsp; public int bars; public float timeScale; public bool ok; }

    public struct PromptEvent { public string id, act; public int index; public double sb, dsp, promptSb; public float hold; }

    public struct CheckpointEvent { public string id, reason; public double sb, dsp, targetSb; public bool offerSkip; }

    public struct ClipEvent { public string id, title, mec, pal; public double sb, dsp; public int bars; }

    public struct FightEvent { public string kind, name, move, from, dir, act, stage; public int index; public double sb, dsp, hitSb; public int midi; public bool perfect; }

    public struct ScoreEvent { public int score, chain, mult, folego, tied; }
}
