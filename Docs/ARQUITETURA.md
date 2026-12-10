# Arquitetura

Este documento traduz a engenharia do protótipo HTML (B2 §5 e §6, M2 §5 e §6) para Unity. Nada aqui está implementado ainda. É o contrato que o time segue ao começar a escrever código.

Três ideias mandam em tudo:

1. **Um relógio só: o do áudio** (`AudioSettings.dspTime`). Posição do mundo, julgamento, câmera e dança são funções da batida da música.
2. **O mundo é função de (batida, flags).** Nada importante acumula estado quadro a quadro. Por isso checkpoint e rewind são baratos.
3. **Módulos conversam por canais de evento** (ScriptableObjects), não por referência direta. É o `EV` do protoF, com tipos.

---

## 1. Módulos e assemblies

Cada pasta em `Assets/_Project/Scripts/` é um assembly (`.asmdef`). O `AssemblyInfo.cs` de cada uma só tem metadados (`InternalsVisibleTo` para os testes). Não é código de jogo.

| Assembly | Pasta | Namespace raiz | Responsabilidade | Equivalente no protoF |
|---|---|---|---|---|
| `LevantaBoi.Core` | `Scripts/Core` | `LevantaBoi.Core` | canais de evento, tipos comuns (`BeatTime`, `Judgement`), utilidades, carregador de cenas, serviços | `js/core/ev.js`, `contracts.md` |
| `LevantaBoi.Rhythm` | `Scripts/Rhythm` | `LevantaBoi.Rhythm` | relógio da música, mapa de tempo, `sb`↔`dspTime`, mapa `tb`, agendador, quantização, julgamento, stems, stingers, calibração | `js/audio/*` (parte de tempo), `SONG`, `AUD.*` |
| `LevantaBoi.Rendering` | `Scripts/Rendering` | `LevantaBoi.Rendering` | Renderer Features do URP: contorno, quantização de paleta, rewind/VHS, whip, impact frame | `js/art/render.js` (pós) |
| `LevantaBoi.Gameplay` | `Scripts/Gameplay` | `LevantaBoi.Gameplay` | máquina de estados do jogo, corrida na spline, fitas, obstáculos, bifurcações, **Momentos de Foco**, **checkpoint/rewind**, fôlego, pontos, input | `js/game/*` (corrida, foco, fsm, checkpoint) |
| `LevantaBoi.Camera` | `Scripts/Camera` | `LevantaBoi.CameraSystem` | diretor de planos (A3 §5.3), trilhos por batida, snap de pixel, telegrafia de câmera | `js/game/camera.js`, `shots.js` |
| `LevantaBoi.Fight` | `Scripts/Fight` | `LevantaBoi.Fight` | o duelo do B1: frases de 8 compassos, chamada e resposta, varal de notas, medidor do povo, finalizações | `js/game/fight*.js` |
| `LevantaBoi.UI` | `Scripts/UI` | `LevantaBoi.UI` | HUD (fitinhas de fôlego, prompts), menus, calibração, resultados | HUD no `index.html` |
| `LevantaBoi.Editor` | `Scripts/Editor` | `LevantaBoi.EditorTools` | inspetores, gerador de LUT de paleta, validador de timeline, visualizador de batidas | `tools/*` |
| `LevantaBoi.Tests.EditMode` | `Scripts/Tests/EditMode` | `LevantaBoi.Tests` | testes de C# puro (mapa de tempo, `TB`, quantizador, retrato) | `tools/test.js` |
| `LevantaBoi.Tests.PlayMode` | `Scripts/Tests/PlayMode` | `LevantaBoi.Tests` | agendamento real de áudio, rewind sem perder o grid | `tools/test_audio.js` |

O namespace da câmera é `LevantaBoi.CameraSystem` para não brigar com `UnityEngine.Camera`.

### 1.1 Grafo de dependências

```
                        +-------------------+
                        |  LevantaBoi.Core  |  (sem dependências)
                        +---------+---------+
                                  |
                 +----------------+-----------------+
                 |                                  |
       +---------v---------+              +---------v----------+
       | LevantaBoi.Rhythm |              | LevantaBoi.Rendering| --> URP Runtime, RP Core
       +---------+---------+              +--------------------+
                 |
     +-----------+-------------+------------------+
     |           |             |                  |
+----v-----+ +---v------+ +----v----+       +-----v----+
| Gameplay | |  Camera  | |   UI    |       |  (Tests) |
+----+-----+ +----------+ +---------+       +----------+
     |        Cinemachine,  InputSystem,
     |        Splines,      TextMeshPro
+----v-----+  Timeline
|  Fight   |
+----------+
Gameplay: InputSystem, Splines, Mathematics
Fight:    Gameplay, InputSystem

LevantaBoi.Editor (só Editor) referencia todos.
```

Em Mermaid (renderiza no GitHub/GitLab):

```mermaid
graph TD
  Core[LevantaBoi.Core]
  Rhythm[LevantaBoi.Rhythm] --> Core
  Rendering[LevantaBoi.Rendering] --> Core
  Gameplay[LevantaBoi.Gameplay] --> Core
  Gameplay --> Rhythm
  Camera[LevantaBoi.Camera] --> Core
  Camera --> Rhythm
  Fight[LevantaBoi.Fight] --> Gameplay
  Fight --> Rhythm
  Fight --> Core
  UI[LevantaBoi.UI] --> Core
  UI --> Rhythm
  Editor[LevantaBoi.Editor] --> Gameplay
  Editor --> Fight
  Editor --> Camera
  Editor --> UI
  Editor --> Rendering
```

### 1.2 Regras de dependência

- **Core não conhece ninguém.** Se algo do Core precisa de Gameplay, o tipo está no lugar errado.
- **Rhythm não conhece gameplay.** Ele dá o tempo, agenda som e julga uma batida contra o grid. Não sabe o que é uma fita ou um Boi.
- **UI só escuta.** Ela referencia Core e Rhythm, nunca Gameplay ou Fight. Tudo o que o HUD mostra chega por canal de evento ou por um ScriptableObject de estado (ex.: `SO_Estado_Folego`). Assim, dá para trocar o HUD inteiro sem tocar no jogo.
- **Camera não conhece Gameplay nem Fight.** Ela lê `ShotDef`s e alvos (`Transform`s registrados por id) e escuta eventos (`focus:enter`, `fight:telegraph`).
- **Fight depende de Gameplay** porque reaproveita o `FocusMoment`, o checkpoint, o fôlego e o input. Gameplay nunca depende de Fight. A seção da briga é só mais um sub-estado (`play.fight`) que o Fight registra na máquina de estados.
- **Rendering é independente do jogo.** As Renderer Features leem parâmetros por Volume ou por propriedade global de shader (`_LB_FocusK`, `_LB_RewindK`). Quem escreve esses valores é o Gameplay, por um canal.
- Referências cíclicas o Unity nem compila. Se aparecer vontade de criar uma, a solução é um canal de evento no Core ou uma interface no Core.

---

## 2. Cenas e composição

- `Bootstrap` (índice 0 no Build) fica **sempre carregada**. Tem a câmera única (com `CinemachineBrain`), o `AudioListener`, o `EventSystem` e, quando existirem, os sistemas persistentes: relógio da música, agendador de áudio, carregador de seções, diretor de planos.
- `Title`, `Rua` e `Roda` entram e saem como **cenas aditivas**. Cada seção é dona do seu cenário, das suas luzes, dos seus Volumes, das suas splines e das suas câmeras virtuais (`CinemachineCamera`). A seção carregada vira a cena ativa, para que a iluminação e o ambiente dela valham.
- A troca de seção é agendada numa **linha de compasso**: o carregador começa o `LoadSceneAsync` alguns compassos antes, segura `allowSceneActivation` e ativa no compasso certo. O áudio nunca espera a cena.
- `Rua` cobre APITO, RUA, O BOI e LADEIRA (b0 a b192). `Roda` cobre RODA A/B/C, MORRE, LEVANTA e FESTA (b192 a b448). Se a Rua ficar pesada demais, a Ladeira vira uma terceira cena.

---

## 3. Canais de evento em ScriptableObject

É o `EV.on / EV.emit` do protoF, com tipos e visível no Inspector.

### 3.1 O padrão

- Um canal é um asset (`ScriptableObject`) com um evento C#: `VoidEventChannelSO`, `IntEventChannelSO`, `BeatEventChannelSO`, `JudgeEventChannelSO`, `FocusEventChannelSO` etc.
- Quem **emite** recebe o asset por referência serializada e chama `Raise(payload)`.
- Quem **escuta** assina em `OnEnable` e cancela em `OnDisable`. Sem isso, um objeto destruído continua recebendo evento.
- O canal **não tem lógica**. No Editor, ele guarda um histórico curto das últimas emissões para depuração.
- Os assets ficam em `ScriptableObjects/Eventos/`, com nome `EVT_<modulo>_<evento>` (ex.: `EVT_Focus_Enter`).
- Payloads que têm som **sempre** trazem `dspTime` (o instante já no grid) e `sb` (a batida da música). É a regra do protoF: "payloads com som sempre trazem t e sb".

### 3.2 Eventos (vindos do B2 §6.3)

| Canal | Payload | Quem emite | Quem escuta |
|---|---|---|---|
| `EVT_Run_Collect` | `sb, dspTime, nota, vel, mult, gold, pos` | Gameplay | Rhythm (toca a nota), VFX (confete) |
| `EVT_Run_LineFull` | `sb, dspTime` | Gameplay | Rhythm (coro), VFX (brilho no chapéu) |
| `EVT_Run_Graze` / `EVT_Run_Swoop` | `dspTime, pos` | Gameplay | Rhythm, VFX |
| `EVT_Run_Hit` | `dspTime, pos, folego` | Gameplay | Rhythm ("tum", "ooo"), VFX, UI |
| `EVT_Fork_Choose` | `sb, ramo` | Gameplay | Rhythm (`branch` na próxima linha de compasso) |
| `EVT_Focus_Enter` | `id, sb, bars, timeScale, music, target` | Gameplay | Rhythm (camada foco), Camera, Rendering (vinheta), UI |
| `EVT_Focus_Prompt` | `id, i, sb, act` | Gameplay | Rhythm (aviso afinado 1 batida antes), UI |
| `EVT_Focus_Judge` | `id, i, julgamento, dspTime, nota` | Gameplay | Rhythm, VFX (impact), UI |
| `EVT_Focus_Exit` | `id, ok, sb` | Gameplay | todos |
| `EVT_Cp_Reached` | `id, sb` | Gameplay | UI |
| `EVT_Cp_Fail` | `dspTime, sb, cp` | Gameplay | Rhythm (fade da tomada, ponte), Rendering (hit-stop) |
| `EVT_Cp_Rewind` | `fromTb, toTb, t0, t1` | Gameplay | Rendering (VHS), Camera |
| `EVT_Cp_CountIn` | `G, t0, spb, oferecePular` | Gameplay | Rhythm (apito, "UM, DOIS"), UI |
| `EVT_Fight_Call` / `EVT_Fight_Respond` / `EVT_Fight_Pose` | `frase, golpe, sb` | Fight | Camera, Rhythm, UI |
| `EVT_Fx_Shake` / `EVT_Fx_Impact` / `EVT_Fx_Confetti` | parâmetros | qualquer | VFX, Camera |

### 3.3 Estado compartilhado

O `SONG.state` do protoF (`tier, mode, focusId, branch, take`) vira um ScriptableObject de estado em runtime, `SO_Estado_Musica`. O Gameplay escreve e o Rhythm lê **só na linha de compasso**. Regra de ouro dos SOs de estado: eles são zerados no início de cada partida (no Editor, mudanças em play mode ficam salvas no asset, então o reset é obrigatório).

---

## 4. O núcleo rítmico

### 4.1 Um relógio só

| Relógio | Fonte em Unity | Usado para |
|---|---|---|
| **Agendado** | `AudioSettings.dspTime` | agendar som (`AudioSource.PlayScheduled`, `SetScheduledStartTime`, `SetScheduledEndTime`) |
| **Ouvido** | `dspTime − latênciaDeSaída + calibração` | posição do mundo, julgamento, eventos visuais |
| **Apresentado** | ouvido previsto para o próximo frame | o que se desenha agora |

- `dspTime` anda em blocos (o tamanho do buffer). Para o visual, o relógio ouvido é **suavizado**: a cada frame, avança por `Time.unscaledDeltaTime` e corrige devagar a deriva contra `dspTime` (EMA, como o `A.heard()` do protoE). Se a diferença passar de 50 ms, reancora.
- A latência de saída começa com a estimativa do buffer (`AudioSettings.GetDSPBufferSize` / `outputSampleRate`) e é refinada pela **calibração** (tecla C, mapa `Sistema/Calibrar`). O buffer DSP do projeto está em **256 amostras** (*Project Settings > Audio > DSP Buffer Size*) para baixar a latência.
- **Nunca** usar `Time.time`, `WaitForSeconds`, `Invoke` ou corrotina com espera para evento musical. É a mesma regra do protoF ("nenhum `setTimeout` para eventos musicais").
- **`Time.timeScale` fica sempre em 1.** A câmera lenta do foco é feita pelo relógio do mundo (`tb`), não pelo Unity.

### 4.2 Mapa de tempo (`sb` ↔ `dspTime`)

- A música está em **2/4**: 1 compasso = 2 batidas, 1 frase = 16 batidas.
- O mapa de tempo é uma lista de **segmentos** `{ sb0, dsp0, bpm }`, que só cresce. Cada seção tem seu andamento (M1 §5): rua 116, perseguição 124, roda 120→128, Levanta acelerando até 144. **Toda mudança cai numa linha de compasso.**
- `SongToDsp(sb)` e `DspToSong(t)` são C# puro, testados em EditMode. Mudança de andamento é um segmento novo, nunca uma edição no passado.

### 4.3 Os dois relógios do B2: `sb` e `tb`

- **`sb` (song beat)** é a batida da música. Nunca desacelera. Dança, som, prompts e julgamento usam `sb`.
- **`tb` (track beat)** é a batida do mundo. `tb = TB(sb)`. Fora do foco, `dTB/dsb = 1`. Dentro de um Momento de Foco, `dTB/dsb = timeScale` (0,2), com rampas de entrada (1/4 de batida, `smoothstep`) e de saída (1/2 batida).
- `TB` é **pré-calculado** a partir dos `FocusMomentDef` da seção: linear por partes, com cantos suavizados, monotônico e inversível (`SB(tb)` serve ao HUD). Também é C# puro e testado.
- Quem usa o quê:

| Coisa | Relógio |
|---|---|
| Posição de Tonho e do mundo na spline, obstáculos, fitas | `tb` |
| Poses de dança (groove, passos) | `sb` (a dança segue a música) |
| Deslocamento dentro de um passo (`travel`) | `tb` |
| Partículas e confete | `dt × timeScale`, exceto o confete de acerto do jogador (velocidade normal) |
| Câmera (planos e trilhos) | `sb` para cortes e trilhos; `tb` para seguir o jogador |
| Hit-stop (congelar 50 a 100 ms) | mecanismo separado, só visual |

### 4.4 Agendamento e quantização

- O agendador roda no `Update` com **lookahead de 120 a 200 ms**: tudo o que cai antes de `dspTime + lookahead` é agendado com `PlayScheduled(t)` exato. O lookahead tem que ser maior que o pior frame, senão um frame lento perde notas.
- **Input:** o Input System dá o instante do evento (`InputAction.CallbackContext.time`, na base de `Time.realtimeSinceStartupAsDouble`). O Rhythm mantém um offset entre essa base e o relógio ouvido, atualizado todo frame, e converte o aperto para `sb`. Assim o julgamento não depende do frame em que o evento foi lido.
- **Julgamento:** distância do aperto até a linha de grid alvo, com janelas em ms num `JudgeWindowsDef` (ESPELHO, BOM, RASPOU). Julgamentos de dentro de foco e de compassos com hit-stop **não** entram na autocalibração (M2 §6.1).
- **Som do jogador quantizado:** a nota do golpe soa na próxima linha de grid que o áudio ainda consegue tocar (`t ≥ dspTime + MIN_LEAD`, 6 ms). Com latência de saída alta (Bluetooth), sempre a próxima linha, nunca "agora".
- **Stingers** declaram granularidade e prazo (`q`, `maxWait`) e têm fallback (M2 §5.2).

### 4.5 Momentos de Foco

Sistema genérico em dados (`FocusMomentDef`, ver `DADOS_SCRIPTABLEOBJECTS.md`). As fases, todas na grade:

| Fase | Quando | O que acontece |
|---|---|---|
| `antecipa` | `bar − 2` até `bar` | 1º prompt chegando, rufo de caixa, câmera indo para close |
| `entra` | `bar` | `tb` desacelera para 0,2; snapshot de áudio Foco; Volume `VP_Foco` sobe |
| `prompts` | `bar` até o último prompt | julgamento; cada acerto toca a nota da toada daquela batida |
| `resolve` | último prompt + 1/2 batida | sucesso (`onSuccess`) ou falha (`onFail` e rewind) |
| `sai` | próxima linha de compasso | `tb` volta a 1 em 1/2 batida; banda volta |

"Deu errado" quando o fôlego chega a 0 ou os erros no foco passam de `tolerance`.

### 4.6 Checkpoint e rewind

- O retrato (`Snapshot`) é uma **classe C# serializável pequena** (menos de 2 KB): `cp, sb, score, chain, mult, tier, folego, povo, tied, bitsets de fitas e obstáculos, focusDone, forkChoice, flags, seed, played`. Não entram posições, partículas, câmera ou fila de eventos. Tudo isso é recalculado de `(sb, flags)`.
- É tirado **no instante em que Tonho cruza a linha do checkpoint** (`EVT_Cp_Reached`), com o estado real.
- `cpMeta` (falhas e melhor marca por checkpoint) fica **fora** do retrato, para sobreviver ao restore. Com 3 falhas (Brincante: 1), a contagem oferece "PULAR ESTE TRECHO".
- A sequência (B2 §4.4), sem nunca mexer no passado do `dspTime`:
  1. Falha em `t_f`. Hit-stop de 80 ms. A **tomada** atual (o deck de stems que está tocando) recebe fade e lowpass de 0,3 s ("fita parando"). Os `AudioSource`s dela recebem `SetScheduledEndTime` e param por ganho, nunca com `Stop()` seco.
  2. A **ponte** (zabumba + ganzá) toca num grupo próprio do mixer, no grid antigo.
  3. `G` = próxima linha de compasso global, pelo menos 1 compasso à frente. O mapa de tempo ganha um segmento novo em `G` que corresponde a `cp.sb − 2`.
  4. Visual de rewind: `tb` volta de `tbFalha` para `tb(cp − 2)` em cerca de 1 compasso (efeito VHS).
  5. Compasso de contagem (`cp.sb − 2` até `cp.sb`): apito, "UM, DOIS". O mundo já anda. O jogador volta a controlar em `cp.sb − 1`.
  6. Em `cp.sb`: o deck novo de stems, agendado com `timeSamples` no ponto certo e `PlayScheduled(G + ...)`, entra com a banda inteira.
- **Decks A/B:** dois conjuntos de `AudioSource`s de stems. O rewind sempre agenda no deck livre, para o fade do antigo nunca cortar o novo (M2 §5.4).

### 4.7 Máquina de estados

```
title -> calib -> title
title -> play
play = { run | focus | fight | cine }   (sub-estado vindo da timeline; transição só na linha de compasso)
play -> fail -> rewind -> countin -> play     (countin oferece "pular" com fails >= 3)
play -> results -> title | play
qualquer -> pause -> (mesmo)               (pausa é o único lugar que pausa o áudio: AudioListener.pause)
```

Cada estado tem `Enter`, `Exit`, `Tick(sb, tb)` e `OnInput`. Nada de `if (secao == ...)` espalhado.

---

## 5. MonoBehaviour, C# puro ou ScriptableObject?

| Use | Quando | Exemplos neste jogo |
|---|---|---|
| **C# puro** (classe ou struct comum) | lógica e matemática que não precisa de cena nem de Inspector. É o que mais se testa | `TempoMap`, `TrackBeatMap` (o `TB`), `Quantizer`, `JudgeLogic`, `Snapshot`, `ChartCompiler`, avaliador de poses, curvas de easing, máquina de estados |
| **ScriptableObject (dado)** | conteúdo que o designer edita e que não muda em runtime | `SongSectionDef`, `TempoMapDef`, `FocusMomentDef`, `DanceMoveDef`, `BoiMoveDef`, `ShotDef`, `PaletteDef` |
| **ScriptableObject (canal ou estado)** | ponte entre módulos sem referência direta | `EVT_*`, `SO_Estado_Musica`, `SO_Estado_Folego` |
| **MonoBehaviour** | só o que precisa viver na cena: ligar dados a objetos, receber `Update`, segurar referências de componentes | `SongConductor` (chama o relógio por frame), `AudioScheduler` (dono dos `AudioSource`s), `TonhoRig` (aplica a pose nos ossos), `ShotDirector` (liga/desliga câmeras), `FocusVolumeDriver`, HUD |

Regras práticas:

- MonoBehaviour **fino**: ele chama a classe pura e aplica o resultado. A lógica de verdade fica testável fora da cena.
- `Update` em poucos lugares. Um `SongConductor` calcula `sb`, `tb` e o tempo ouvido uma vez por frame e entrega aos outros, em vez de cada script ler `dspTime`.
- Sem singletons estáticos espalhados. Os serviços nascem no Bootstrap e são achados por referência serializada ou por um registro simples no Core.
- Sem `Find`, `FindObjectOfType` ou `SendMessage` em runtime.
- Estado estático tem que ser zerado com `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`, para funcionar se alguém ligar *Enter Play Mode Options* sem recarregar o domínio.

---

## 6. Testes

- **EditMode** (rápidos, sem cena): mapa de tempo com mudança de andamento na linha de compasso; `TB` monotônico e inversível com focos; quantizador; janelas de julgamento; compilador da timeline (todo foco tem checkpoint 1 compasso antes, checkpoint a cada 8 a 16 batidas); retrato menor que 2 KB; restore idempotente.
- **PlayMode**: depois de um rewind, o erro do grid continua < 1 ms; os segmentos do mapa de tempo nunca têm `dsp0` decrescente (M2 §6.1, item 7).
- Rodar pela CLI: `unity test "<projeto>" --mode EditMode`.
