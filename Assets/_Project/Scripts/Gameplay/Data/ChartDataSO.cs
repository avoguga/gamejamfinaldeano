using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using LevantaBoi.Rhythm;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// A timeline autoral da corrida (js/data/tl.js) + os Momentos de Foco (window.FOCUS), em batidas da musica.
    /// Gerado pelo importador; o RunChart compila isto em fitas/obstaculos/checkpoints.
    /// </summary>
    [CreateAssetMenu(menuName = "LevantaBoi/Corrida/Timeline da Corrida", fileName = "SO_Timeline")]
    public sealed class ChartDataSO : ScriptableObject
    {
        public List<SpeedKey> speed = new();
        public List<CurveDef> curves = new();
        public List<TurnDef> turns = new();
        public List<HeightKey> height = new();
        public JumpDef jump = new();
        public List<LineDef> lines = new();
        public List<ObstacleDef> obst = new();
        public List<SetPieceDef> setPieces = new();
        public List<CpDef> cps = new();
        public List<FocusDef> focus = new();

        public FocusDef FocusById(string id) => focus.Find(f => f.id == id);

        /// <summary>Janelas de camera lenta (focos da corrida) para o TrackBeatMap.</summary>
        public List<SlowWindow> RunSlowWindows()
        {
            var l = new List<SlowWindow>();
            foreach (var f in focus) if (f.where == "run") l.Add(new SlowWindow(f.bar, f.bars, f.timeScale));
            return l;
        }

        public TrackBeatMap BuildBeatMap() => new(speed, RunSlowWindows());

        // ------------------------------------------------------------ importacao
        public void LoadJson(string tlJson, string focusJson)
        {
            var t = MiniJson.Parse(tlJson).AsObj() ?? throw new FormatException("tl.json invalido");
            speed.Clear(); foreach (var o in t.Get("speed").AsList()) { var d = o.AsObj(); speed.Add(new SpeedKey(d.Num("b"), d.Num("v"), d.Num("ramp", 0))); }
            curves.Clear(); foreach (var o in t.Get("curves").AsList()) { var d = o.AsObj(); curves.Add(new CurveDef { b0 = d.Num("b0"), b1 = d.Num("b1"), amp = (float)d.Num("amp"), period = (float)d.Num("period", 8) }); }
            turns.Clear(); foreach (var o in t.Get("turns").AsList()) { var d = o.AsObj(); turns.Add(new TurnDef { b = d.Num("b"), deg = (float)d.Num("deg"), bars = (float)d.Num("bars", 2) }); }
            height.Clear(); foreach (var o in t.Get("height").AsList()) { var d = o.AsObj(); height.Add(new HeightKey { b = d.Num("b"), h = (float)d.Num("h") }); }
            if (height.Count == 0) height.Add(new HeightKey());
            var j = t.Get("jump").AsObj();
            jump = j != null ? new JumpDef { b0 = j.Num("b0", 1e5), b1 = j.Num("b1", 1e5 + 1), arc = (float)j.Num("arc") } : new JumpDef { b0 = 1e5, b1 = 1e5 + 1 };
            lines.Clear();
            foreach (var o in t.Get("lines").AsList())
            {
                var d = o.AsObj();
                var L = new LineDef { b0 = d.Num("b0"), b1 = d.Num("b1"), src = d.Str("src", "melodia"), flat = (float)d.Num("flat", 1), every = (float)d.Num("every", 0), branch = d.Str("branch") };
                foreach (var g in d.Get("gold").AsList()) L.gold.Add(g.ToNum());
                foreach (var s in d.Get("skip").AsList()) { var r = s.AsList(); if (r.Count >= 2) L.skip.Add(new Vector2((float)r[0].ToNum(), (float)r[1].ToNum())); }
                lines.Add(L);
            }
            obst.Clear(); foreach (var o in t.Get("obst").AsList()) { var d = o.AsObj(); obst.Add(new ObstacleDef { b = d.Num("b"), kind = d.Str("kind"), side = (int)d.Num("side"), w = (float)d.Num("w", 0) }); }
            setPieces.Clear(); foreach (var o in t.Get("setPieces").AsList()) { var d = o.AsObj(); setPieces.Add(new SetPieceDef { id = d.Str("id"), b0 = d.Num("b0"), b1 = d.Num("b1") }); }
            cps.Clear(); foreach (var o in t.Get("cps").AsList()) { var d = o.AsObj(); cps.Add(new CpDef { id = d.Str("id"), b = d.Num("b"), kind = "run" }); }

            focus.Clear();
            var f = string.IsNullOrEmpty(focusJson) ? t.Get("focus").AsObj() : MiniJson.Parse(focusJson).AsObj();
            if (f != null)
                foreach (var kv in f)
                {
                    var d = kv.Value.AsObj();
                    var fd = new FocusDef
                    {
                        id = kv.Key, where = d.Str("where", "run"), bar = d.Num("bar", 0), cp = d.Str("cp"), bars = (float)d.Num("bars", 2),
                        timeScale = (float)d.Num("timeScale", 0.1), music = d.Str("music", "foco"), camera = d.Str("camera"), target = d.Str("target"),
                        title = d.Str("title"), tolerance = (int)d.Num("tolerance", 1), damage = (int)d.Num("damage", 1), onSuccess = d.Str("onSuccess"),
                        phase = d.Str("phase"), barRel = d.Num("barRel", 0),
                    };
                    foreach (var p in d.Get("prompts").AsList()) { var q = p.AsObj(); fd.prompts.Add(new PromptDef { b = q.Num("b"), act = q.Str("act", "golpe"), hold = (float)q.Num("hold", 0) }); }
                    foreach (var p in d.Get("rel").AsList()) { var q = p.AsObj(); fd.rel.Add(new PromptDef { b = q.Num("o"), act = q.Str("act", "golpe"), hold = (float)q.Num("hold", 0) }); }
                    foreach (var m in d.Get("tonho").AsList()) fd.tonho.Add(m as string);
                    focus.Add(fd);
                }
        }
    }

    [Serializable] public sealed class CurveDef { public double b0, b1; public float amp, period = 8; }
    [Serializable] public sealed class TurnDef { public double b; public float deg, bars = 2; }
    [Serializable] public struct HeightKey { public double b; public float h; }
    [Serializable] public sealed class JumpDef { public double b0 = 1e5, b1 = 1e5 + 1; public float arc; }
    [Serializable] public sealed class LineDef { public double b0, b1; public string src = "melodia", branch; public float flat = 1, every; public List<double> gold = new(); public List<Vector2> skip = new(); }
    [Serializable] public sealed class ObstacleDef { public double b; public string kind, id; public int side; public float w; public bool low; }
    [Serializable] public sealed class SetPieceDef { public string id; public double b0, b1; }
    [Serializable] public sealed class CpDef { public string id, kind = "run"; public double b; }
    [Serializable] public sealed class PromptDef { public double b; public string act = "golpe"; public float hold; }

    [Serializable]
    public sealed class FocusDef
    {
        public string id, where = "run", cp, music, camera, target, title, onSuccess, phase;
        public double bar, barRel;
        public float bars = 2, timeScale = 0.1f;
        public int tolerance = 1, damage = 1;
        public List<PromptDef> prompts = new();
        public List<PromptDef> rel = new();
        public List<string> tonho = new();
        public double End => bar + bars * 2;
    }
}
