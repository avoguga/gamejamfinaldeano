using System;
using UnityEngine;

namespace LevantaBoi.Core
{
    /// <summary>
    /// Opcoes do jogador que varios modulos leem (GM.OPT do protoF): filtro PSX, reduzir flashes, reduzir tremida, mostrar pontos.
    /// Ficam no PlayerPrefs. Modo Brincante e atraso do audio moram no LatencySettings do maestro (Rhythm), que ja salva.
    /// </summary>
    public static class GameOptions
    {
        const string KAssist = "lb.opt.assist", KPsx = "lb.opt.psx", KFlash = "lb.opt.reduceFlash", KShake = "lb.opt.reduceShake", KScore = "lb.opt.showScore";

        public static bool Psx = true, ReduceFlash, ReduceShake, ShowScore = true;
        /// <summary>AJUDA AUTOMATICA (protoF GM.OPT.assist): escada de assistencia e passe automatico depois de 5 falhas.</summary>
        public static bool Assist = true;
        /// <summary>
        /// PLAYTEST_1 P7: DIFICULDADE FACIL = o MODO BRINCANTE (um so ajuste). A fonte e LatencySettings.brincante do maestro
        /// (salvo la); o SongConductor espelha aqui ao carregar/salvar. So leitura para HUD/UI; quem muda e o menu (cond.Latency).
        /// FACIL: janelas x2, aviso das teclas 3 batidas antes, 4 de folego, 1a frase de cada secao afinada, "deixa passar" na 1a falha.
        /// </summary>
        public static bool Facil;
        static bool loaded;

        /// <summary>Disparado depois de qualquer mudanca (quem aplica: PSXOptionBridge, Hud, CameraRig).</summary>
        public static event Action Changed;

        public static void Load()
        {
            if (loaded) return; loaded = true;
            Psx = PlayerPrefs.GetInt(KPsx, 1) == 1; ReduceFlash = PlayerPrefs.GetInt(KFlash, 0) == 1;
            ReduceShake = PlayerPrefs.GetInt(KShake, 0) == 1; ShowScore = PlayerPrefs.GetInt(KScore, 1) == 1; Assist = PlayerPrefs.GetInt(KAssist, 1) == 1;
        }

        public static void Save()
        {
            PlayerPrefs.SetInt(KPsx, Psx ? 1 : 0); PlayerPrefs.SetInt(KFlash, ReduceFlash ? 1 : 0);
            PlayerPrefs.SetInt(KShake, ReduceShake ? 1 : 0); PlayerPrefs.SetInt(KScore, ShowScore ? 1 : 0); PlayerPrefs.SetInt(KAssist, Assist ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Changed = null; loaded = false; }
    }

    /// <summary>
    /// Estado dos menus (titulo e pausa), escrito pelo GameDirector e desenhado pelo Hud. Layout do protoF (REV_UX 10):
    /// titulo = JOGAR / COMO JOGAR / OPCOES; pausa = CONTINUAR / RECOMECAR TRECHO / OPCOES / SAIR PARA O TITULO.
    /// </summary>
    public sealed class MenuState
    {
        public enum Page { None, Main, Como, Opc, Pause, Calib }
        public struct Item { public string key, label, value, hint; public bool on, slider; }

        public Page page = Page.None;
        public int sel;
        /// <summary>De onde as OPCOES foram abertas (Main ou Pause), para o VOLTAR.</summary>
        public Page optFrom = Page.Main;
        public Item[] items = Array.Empty<Item>();
        public CalibState calib = new();
        /// <summary>UI-UX: a tela de boot (aviso de luzes piscantes) esta na frente; o menu ignora a entrada enquanto for true.</summary>
        public bool bootUp;
        /// <summary>UI-UX: o resultado ainda esta revelando (ESPACO pula a revelacao); o gameplay nao reinicia enquanto for true.</summary>
        public bool resultsHold;
        public bool Paused => page == Page.Pause || (page == Page.Opc && optFrom == Page.Pause);
        public bool Open => page != Page.None;
    }

    /// <summary>CALIBRAR (protoF startCalib): passo 1 bate junto com 8 bumbos (entrada); passo 2 acerta o piscar no bumbo (olho).</summary>
    public sealed class CalibState
    {
        public int step, taps, inputMs, olhoMs;
        public bool blink;
    }
}
