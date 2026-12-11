using UnityEngine;

namespace LevantaBoi.Core
{
    /// <summary>
    /// Estado de cena compartilhado por quadro (escrito pelo Gameplay/Fight, lido pela Camera, UI e VFX).
    /// E o "GM.run / GM.fight / GM.focusCur" do protoF, sem referencia direta entre modulos.
    /// </summary>
    public sealed class StageContext
    {
        public enum Mode { Title, Run, Focus, Fight, Cine, Rewind, CountIn, Results }

        public Mode mode = Mode.Title;
        // corrida
        public Vector3 playerPos, playerFwd = Vector3.right, playerSide = Vector3.back;
        public float playerX, playerV, jumpY, lean;
        public float tb, sb;
        // foco
        public bool focusActive;
        public string focusId, focusWhere;
        public double focusBar;
        // briga
        public bool inFight;
        public bool autoPlay;   // ASSISTIR (AUTOMATICO): o HUD mostra a etiqueta
        public Vector3 fightCenter, fightAxis = Vector3.right, tonPos, boiPos;
        /// <summary>sb da 1a frase do duelo (frases de 16 batidas): a camera fecha o two-shot na CHAMA/RESPONDE.</summary>
        public double fightPhrase0 = double.NaN;
        /// <summary>Ciranda (Roda B): o Tonho corre no anel em volta do Boi.</summary>
        public bool ringRun;
        /// <summary>Garupa do Levanta (LV32-64): o Boi galopa em volta da roda com o Tonho montado.</summary>
        public bool rideOn; public Vector3 ridePos, rideFwd = Vector3.forward;
        /// <summary>Dica do final para o HUD: morre | palmas | garupa | null; finaleCueA = opacidade (1 nos 2 primeiros ciclos, depois some).</summary>
        public string finaleCue; public float finaleCueA; public Vector3 finaleFly; public bool finaleFlyOn;
        // titulo: o largo ao entardecer (TitleSet): camera e lugar do Tonho vindos dos sockets do env_largo_titulo
        public bool titleOn;
        public Vector3 titleCamPos, titleCamLook, titleSpawn, titleFacing = Vector3.back;
        public float titleCamFov = 40;
        // camera -> gameplay
        public float steerSign = 1f;
        public float fovKickRequest;
        /// <summary>Empurrao de camera do JUICE (u de mundo), escrito todo quadro; o CameraRig soma por ultimo (limite 0,35 u, zero com REDUZIR TREMIDA).</summary>
        public Vector3 feelOffset;
        public string clipId, clipTitle;
        /// <summary>Placar por secao (ui-ux): pontos da secao ate agora e os 4 limiares ascendentes BRONZE/PRATA/OURO/MESTRE (null = sem regua).</summary>
        public int clipScore; public int[] clipRanks;
        public double rewindTargetSb = double.NaN;
        // Rodada 5 (momentos de tensao): o Feel (TensionFx) escreve, a Camera e o HUD leem
        /// <summary>0..1: envelope da tensao (tarjas do HUD). 0 = nada.</summary>
        public float tensionK;
        /// <summary>0..1: peso do plano de tensao no CameraRig (0 com REDUZIR MOVIMENTO e nos focos, que tem camera propria).</summary>
        public float tensionCamK;
        /// <summary>0..1: push-in lento ao longo da contagem.</summary>
        public float tensionPush;
        /// <summary>Alvo do plano (obstaculo/mascarado/cesto), lado da camera (+1/-1) e plano: 0 banco, 1 mascarado, 2 platibanda, 3 cesto.</summary>
        public Vector3 tensionTarget; public int tensionSide = 1, tensionShot;
        /// <summary>Legenda da tarja de baixo (ex. "PULA!"); null = sem legenda.</summary>
        public string tensionText;
        /// <summary>Segurar no foco de tensao: 0..1 enchendo, &lt; 0 = sem barra. tensionKeyVp = viewport da tecla 3D (x, y de baixo para cima).</summary>
        public float tensionHold = -1; public Vector2 tensionKeyVp;

        public void Kick(float deg) { if (deg > fovKickRequest) fovKickRequest = deg; }
        public bool Is(Mode m) => mode == m;
    }
}
