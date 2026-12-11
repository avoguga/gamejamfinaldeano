using System;
using System.Collections.Generic;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// Estado da partida (GM.st). O checkpoint guarda um recorte disto (Snapshot) e o restaura no rewind.
    /// </summary>
    [Serializable]
    public sealed class GameState
    {
        public int score, chain, maxChain, mult = 1, folego = 3, folegoMax = 3, povo, cortejo, contras, fails, rewinds, skipped;
        /// <summary>Fitas amarradas no Boi (0..24, a "vida" que enche de cor) e pedacos para a proxima (4 = 1 fita).</summary>
        public int tied, pieces;
        /// <summary>Boi caido (PANCADA / Morre) e levantado (Levantada).</summary>
        public bool boiDown, boiUp, ringIn; public double boiDownSb = double.NaN;
        /// <summary>V4: FEVER "BAQUE VIRADO" ligado (placar x2).</summary>
        public bool fever;
        public float x, v;
        public double startSb, lastStrikeSb = -99;
        public double jumpT0 = double.NaN; public float jumpLen = 0.9f;
        public Dictionary<string, bool> focusDone = new();
        public Dictionary<string, string> mascs = new();
        public string curSec;

        public static int MultOf(int c) => c >= 32 ? 4 : c >= 16 ? 3 : c >= 8 ? 2 : 1;

        public GameState Clone()
        {
            var s = (GameState)MemberwiseClone();
            s.focusDone = new Dictionary<string, bool>(focusDone);
            s.mascs = new Dictionary<string, string>(mascs);
            return s;
        }
    }
}
