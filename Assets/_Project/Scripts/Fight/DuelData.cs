using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Fight
{
    /// <summary>
    /// A briga como duelo de danca (js/data/fight.js, B1 §2-3): movimentos do Boi, poses de fim de frase e frases por
    /// fase. Cada frase = 16 batidas: ENTRADA [0,4), CHAMA [4,8), RESPONDE [8,12), FLOREIA [12,14), POSE [14,16).
    /// </summary>
    [CreateAssetMenu(menuName = "LevantaBoi/Briga/Dados do Duelo", fileName = "SO_Duelo")]
    public sealed class DuelDataSO : ScriptableObject
    {
        public List<MoveDef> moves = new();
        public List<PoseDef> poses = new();
        public List<PhaseDef> phases = new();

        public MoveDef Move(string id) => moves.Find(m => m.id == id);
        public PhaseDef Phase(string id) => phases.Find(p => p.id == id);

        public void LoadJson(string json)
        {
            var r = MiniJson.Parse(json).AsObj();
            moves.Clear(); poses.Clear(); phases.Clear();
            foreach (var kv in r.Get("MOVES").AsObj()) { var d = kv.Value.AsObj(); moves.Add(new MoveDef { id = kv.Key, act = d.Str("act"), hold = d.Bool("hold"), wide = d.Bool("wide"), hurt = d.Bool("hurt"), color = LBMath.Hex(d.Str("col", "#FFFFFF")), tonho = d.Str("tonho"), boiCall = d.Str("boiCall") }); }
            foreach (var o in r.Get("POSES").AsList()) { var d = o.AsObj(); poses.Add(new PoseDef { idx = (int)d.Num("idx"), name = d.Str("name"), color = LBMath.Hex(d.Str("col", "#FFFFFF")) }); }
            foreach (var kv in r.Get("PHASES").AsObj())
            {
                var d = kv.Value.AsObj(); var ph = new PhaseDef { id = kv.Key };
                foreach (var p in d.Get("phrases").AsList()) ph.phrases.Add(Phrase(p.AsObj()));
                if (d.Has("focusPhrase")) ph.focusPhrase = Phrase(d.Get("focusPhrase").AsObj());
                phases.Add(ph);
            }
        }

        static PhraseDef Phrase(Dictionary<string, object> d)
        {
            var p = new PhraseDef { name = d.Str("name"), focus = d.Str("focus"), swap = d.Bool("swap") };
            foreach (var c in d.Get("call").AsList()) { var a = c.AsList(); p.call.Add(new CallDef { o = a[0].ToNum(), move = a[1] as string, hold = a.Count > 2 ? (float)a[2].ToNum() : 0, side = a.Count > 3 ? a[3] as string : null }); }
            return p;
        }
    }

    [Serializable] public sealed class MoveDef { public string id, act, tonho, boiCall; public bool hold, wide, hurt; public Color color; }
    [Serializable] public sealed class PoseDef { public int idx; public string name; public Color color; }
    [Serializable] public sealed class CallDef { public double o; public string move, side; public float hold; }
    [Serializable] public sealed class PhraseDef { public string name, focus; public bool swap; public List<CallDef> call = new(); }
    [Serializable] public sealed class PhaseDef { public string id; public List<PhraseDef> phrases = new(); public PhraseDef focusPhrase; }
}
