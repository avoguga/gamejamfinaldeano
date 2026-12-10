# Animação e cinema

Base: A3 (planos e coreografia), A2 §3 (animação), B1 §7 (câmera da briga), B2 §3.7 (câmera da corrida). Pacotes: **Timeline 1.8.12**, **Cinemachine 3.1.2** (namespace `Unity.Cinemachine`), **Splines 2.9.0**.

A regra que atravessa tudo: **câmera e dança andam pelo relógio da música**, não pelo relógio do Unity. Nada de `PlayableDirector.Play()` correndo solto nem Animator avançando por `deltaTime`.

---

## 1. Timeline em batidas

O problema: a Timeline conta segundos e avança pelo relógio do jogo; a música muda de andamento por seção e o rewind volta no tempo. Uma Timeline "tocando" sozinha escorrega da música em poucos compassos.

A solução:
- Todo `PlayableDirector` fica com **Update Method = Manual** e *Play On Awake* desligado.
- A cada frame, o diretor de planos faz `director.time = sb − sbInicioDaTimeline` e `director.Evaluate()`. **Uma unidade da Timeline = uma batida da música**, não um segundo.
- Configure a Timeline com **frame rate 4** (*Timeline > Settings > Frame Rate*): a grade da Timeline passa a ser a semicolcheia (1/4 de batida). Compasso 2/4 = 8 "frames". Os autores alinham clipes e cortes direto na grade musical.
- Rewind é de graça: `director.time` simplesmente volta.
- Trilha de áudio na Timeline **não** é usada. Todo som vem do núcleo rítmico (`AUDIO.md`).
- Uma Timeline por trecho (`Timelines/TL_Rua_Apito`, `TL_Rua_Ladeira`, `TL_Roda_A`, `TL_Roda_Levanta`...), cada uma com seu `sbInicio`. As Timelines ficam na pasta `Timelines/` e o `PlayableDirector` na cena da seção, sob `--- Timeline ---`.

O que vai numa Timeline:
- **Cinemachine Track:** os planos (qual câmera virtual está ativa); corte = clipes encostados sem blend.
- **Animation Track:** luzes, cor de luz, pesos de Volume (via um objeto proxy), objetos de cenário (o povo abrindo caminho).
- **Activation Track:** ligar e desligar coisas (o cone do Levanta).
- **Signal Track:** eventos pontuais em batidas (`beats[]` do A3: `reverse`, `crash`), recebidos por `SignalReceiver` e repassados como canal de evento.

## 2. Cinemachine para os planos

- Uma `CinemachineCamera` por plano ou por tipo de plano, na cena da seção, sob `--- Cameras (Cinemachine) ---`. O `CinemachineBrain` está na Main Camera do Bootstrap.
- O Brain escolhe a câmera pela Timeline (Cinemachine Track) ou pela prioridade que o diretor de planos define. **Só um dono escreve prioridade:** o `ShotDirector` (módulo Camera). Ninguém mais mexe em câmera.
- Blends: `Cut` como padrão (A3: corte na batida). Blend só quando o plano pede (dolly, swing), com duração em batidas.
- O snap de pixel entra como uma `CinemachineExtension` em todas as câmeras (`RENDER_POSTPROCESSING.md` §3).

### 2.1 Os tipos de plano do A3 §5.3 em Cinemachine

| Tipo (A3) | Montagem em Cinemachine 3 | Observação |
|---|---|---|
| `rail` | `CinemachineCamera` + **`CinemachineSplineDolly`** (posição num `SplineContainer`) + `CinemachineRotationComposer` ou `HardLookAt` no alvo | a posição no trilho **não** é automática: o diretor escreve `CameraPosition` a partir de `sb` e das chaves do trilho (ver §3) |
| `orbit` | `CinemachineOrbitalFollow` com o eixo horizontal dirigido pela batida (`yaw` em degraus de `step` batidas) | em degraus, não contínuo |
| `side` / `top` | lente **ortográfica**, `CinemachineFollow` com offset fixo | `orthoSize` só em degraus "redondos" (4,5 / 6 / 7,5) |
| `hero` | câmera baixa fixa, `HardLookAt` | |
| `chase` | `CinemachineFollow` (ou `ThirdPersonFollow`) atrás de Tonho na tangente da pista; `look = path(sb + 1,5)` | só o **lado** tem mola; o alvo nunca é suavizado (A3 §5.2) |
| `front` | `CinemachineFollow` com offset à frente, olhando para trás | |
| `twoShot` | `CinemachineTargetGroup` (Tonho + Boi, peso `bias`) + `CinemachineGroupFraming` | a câmera da briga (B1 §7) |

Transições (`in`/`out`):

| Transição | Como |
|---|---|
| `cut` | troca de câmera sem blend, no tempo 1 |
| `smash` | corte + flash/troca de paleta de 1 batida |
| `match` | corte entre duas câmeras com enquadramento casado |
| `whip` | giro rápido da câmera atual em 1/2 batida + efeito de whip no pós (sem motion blur) |
| `crash` | FOV ×0,85 em degrau (Animation Track ou código) |
| `dolly` | blend com o dolly zoom: largura do sujeito constante, `d(t) = w / (2·tan(fov(t)/2))`, `fov` em degraus por batida |
| `swing` | blend curto com curva *EaseInOut* |

`focus` (letterbox, bgSat, vinheta) não é câmera: vira peso do `VP_Foco` e UI. `telegraph` (crash em −2, congela em −1 antes de cada ataque do Boi) é **código** no módulo Camera, lendo os ataques agendados da briga.

### 2.2 Timeline ou `ShotDef`?

- **Timeline** para o que é **autoral e fixo** (a corrida inteira, o apito, a ladeira, o Levanta, a festa): o diretor de cinema vê e arrasta os cortes.
- **`ShotDef` (SO)** para o que é **gerado pelo jogo** (a briga, cujos planos dependem das frases e dos ataques; os Momentos de Foco). O `ShotDirector` lê o `ShotDef` e monta a câmera em runtime.
- Os dois passam pelo mesmo `ShotDirector`. A lista de planos do A3 §2 (APITO b0–16, RUA b16–96, BOI b96–128, LADEIRA b128–192, RODA A/B/C, LEVANTA, FESTA) é a referência para montar as Timelines.

## 3. Trilhos de câmera em Splines

- Cada trilho é um `SplineContainer` na cena (`--- Pista (Splines) ---` ou junto das câmeras), com nome igual ao id do A3 (`rua_s1`, `rua_baixo`).
- **Pista do jogador** também é Spline: a rua em S com ápice de curva no tempo 1 de cada compasso (A3 §5.2, B2 §3.2), gerada por código a partir da timeline da corrida (`ChartDef`) ou desenhada à mão e conferida. O cenário (casas, postes, bandeirinhas) é posicionado ao longo dela com `EvaluatePosition`/`EvaluateTangent`.
- **Posição por batida:** um trilho tem `keys[] { b, u, ease }`. O código acha o par de chaves em volta de `sb`, aplica o easing e escreve `u` (normalizado) no `CinemachineSplineDolly`. Use `PositionUnits = Normalized` e tabela de comprimento de arco (velocidade constante; o `getPointAt` do three.js).
- Splines são editadas na Scene view com as ferramentas do pacote (*Tools > Spline*). Mantenha poucos nós e tangentes automáticas.

## 4. Animação travada na batida

### 4.1 Recomendação: sistema de poses procedural + clipes amostrados à mão

O A3 §5.4 descreve exatamente o que precisamos: poses-chave em batidas, antecipação e overshoot, contato caindo **no tempo**, retemporização (*beat warp*) quando o input chega, camadas groove + ação com máscara por parte, e degraus de 12 fps.

| | Animator (state machine) | Poses procedurais / Playables manual |
|---|---|---|
| Relógio | avança por `deltaTime`; difícil prender no `dspTime` e no rewind | você dá o tempo: `t = f(sb)` |
| Beat warp (contato no tempo) | não existe; exige hacks de `speed` | escala o trecho `[0, contato]` por `(hitBeat − sbIn) / contato` |
| Blends | suaviza tudo (mata as poses seguras) | controle total, degrau de 12 fps |
| Ferramenta do artista | ótima | poses no Editor ou clipes do Blender |
| Rewind | estado interno difícil de restaurar | pose = função de `(sb, passo ativo)`: volta de graça |

**Escolha:**
- **Rig rígido de 14 partes** para Tonho (quadril, peito, cabeça, braços, antebraços, mãos/espada, coxas, canelas, pés; A2 §1.2) e as partes do Boi (`rig, corpo, pescoco, cabeca, rabo, saia`). Rig **Generic**, não Humanoid (não precisamos de retarget e o Humanoid mexe nas rotações).
- **Poses como dados** (`PoseDef`) e **passos como dados** (`DanceMoveDef`, `BoiMoveDef`). Um avaliador em C# puro calcula a pose para `(sb, passo, sbInício, hitBeat)`, mistura groove e ação com máscara e **depois** quantiza o tempo para 12 fps (`floor(t·12)/12`). Um `TonhoRig` (MonoBehaviour fino) aplica nos `Transform`s.
- **Clipes do Blender continuam bem-vindos:** um passo pode apontar para um `AnimationClip` (feito com 1 segundo = 1 batida). Ele é tocado por **Playables** com tempo manual (`AnimationClipPlayable.SetTime(tLocal)` + `graph.Evaluate()`), com o mesmo warp e os mesmos degraus. Sem Animator Controller.
- **Animator só para coisas de fundo** que não precisam de sincronia fina (o povo idle, bandeirinhas), e mesmo assim com `speed` ajustado ao BPM.

### 4.2 Os detalhes do A3/A2 que entram no avaliador
- **Easings:** `outBack(1.7)` (overshoot no contato), `inCubic` (antecipação), `outExpo` (queda de peso), `inOutSine` (subida), `inOutQuad` (segurar).
- **Groove sempre ligado:** T0 Pisada (parado/briga) ou T1 Corrida-pisada (corrida), pisada automática em toda batida, mesmo sem input (PLANO_V2 §5).
- **Camadas:** groove + ação com máscara por parte (o corte usa peito, braços e espada a 100% e pernas a 30%); volta ao groove em 1/4 de batida.
- **Squash & stretch** na pelve e no Boi (`scale.y 0,88` na antecipação, `scale.x 1,1` na arrancada).
- **Smear frames:** um quadro com o mesh de smear da espada (ver `PARTICULAS_VFX.md`).
- **Movimento secundário procedural** (molas): fitas do chapéu e da espada, chapéu-catedral, saia do Boi (`uOpen` no shader). Fitas por Verlet (A2 §4.3). Estas **não** são quantizadas a 12 fps (ficam lisas, contraste bom com o corpo em degraus).
- **Dano dançado:** Tropeço-rodado de 2 batidas, nunca uma queda feia.
- **Tamanho na tela:** 40 a 60 px de altura no plano médio, ou a dança não lê.

### 4.3 Onde ficam os arquivos
- Modelos: `Art/Models/Personagens/<Nome>/SK_<Nome>.fbx`.
- Clipes: `Art/Animations/<Nome>/A_<Nome>_<IdPasso>_<Nome>.anim`.
- Poses e passos (SO): `ScriptableObjects/Danca/Tonho/`, `ScriptableObjects/Danca/Boi/`.
- Animações de câmera/luz feitas na Timeline: `Art/Animations/Camera/`.

## 5. Ordem sugerida (do A3 §5.6, adaptada)
1. Câmera única + `ShotDirector` com corte seco por batida, lendo uma lista mínima de planos.
2. Pista em Spline + câmera `chase` com `look = path(sb + 1,5)`.
3. Snap de pixel (extensão do Cinemachine).
4. Avaliador de poses com T0/T1 sempre ligados, depois T3 (corte) com warp.
5. Timeline da Rua em batidas, com cortes e Signals.
6. `twoShot` da briga + telegrafia automática.
7. Foco: plano close, `VP_Foco`, letterbox.
