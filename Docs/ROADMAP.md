# Roadmap: portar o protótipo HTML para Unity

O protoF (`AbreARoda/protoF/`) é a **referência jogável**: quando houver dúvida de sensação, abra o HTML e compare. O contrato entre módulos de lá está em `js/core/contracts.md`. A ordem abaixo prioriza o que, se der errado, derruba todo o resto: o relógio.

Cada etapa termina numa cena de teste em `Scenes/Testes/` e, onde der, em testes EditMode.

## Etapa 0: fundação (feita)
Projeto Unity 6.3 LTS, URP com pixel-art por Render Scale, pacotes, asmdefs, pastas, cenas Bootstrap/Title/Rua/Roda, Volume Profiles, mixer, input actions, Git + LFS, documentação.

## Etapa 1: Core
- Canais de evento (`VoidEventChannelSO` e os tipados), SOs de estado com reset.
- `SectionLoader` (aditivo, ativação agendada na linha de compasso).
- Bootstrap com campos `secaoInicial` / `checkpointInicial` (o `?secao=` / `?cp=` do protoF).
- **Portar de:** `js/core/ev.js`, `js/core/contracts.md` (a tabela de eventos vira a lista de canais).
- **Pronto quando:** um evento emitido num módulo chega no outro sem referência direta; trocar de seção não trava.

## Etapa 2: núcleo rítmico (a mais importante)
- `TempoMap` e `TrackBeatMap` (`sb`/`tb`) em C# puro, com testes EditMode.
- `SongConductor`: relógio ouvido suavizado sobre `dspTime`, `sb` e `tb` por frame.
- `AudioScheduler`: lookahead, pool de fontes, `PlayScheduled`.
- Quantizador, julgamento (`JudgeWindowsDef`), conversão do timestamp do Input System para `sb`.
- Calibração (tecla C).
- Cena `Teste_Relogio`: metrônomo em 2/4 com mudança 116 → 124 na linha de compasso, um cubo pulando no tempo, input julgado na tela.
- **Portar de:** `js/audio/audio.js` (relógio, segmentos, `heard`, scheduler), `js/audio/song.js` (`SECTIONS`, `PLAN`, `pitchAt`).
- **Pronto quando:** o cubo e o clique ficam alinhados por minutos (±20 ms), a troca de andamento não tropeça, e o julgamento bate com o do protoF.

## Etapa 3: música e dados
- Renderizar os stems de cada seção a partir do arranjo do protoF/REAPER (48 kHz, começando na amostra 0) e os samples de nota da mão.
- `StemSetDef`, camadas por tier, stingers, ducking.
- Ferramenta de Editor que importa `js/data/tl.js`, `shots.js` e `fight.js` para ScriptableObjects (`ChartDef`, `ShotDef`, `DuelPhraseDef`), para ninguém redigitar batidas.
- **Portar de:** `js/audio/arrange.js`, `js/audio/sfx.js`, `js/data/*`.
- **Pronto quando:** a música inteira toca em Unity com as camadas entrando no compasso.

## Etapa 4: corrida
- Pista em Spline gerada pela timeline (curva em S, ápice no tempo 1 de cada compasso).
- Direção livre (←/→, A/D) com trilhos de fita magnéticos, pulo (F/Espaço), golpe (J).
- Fitas que tocam a melodia, obstáculos nas batidas, bifurcações com troca de camada.
- Compilador e validador da timeline.
- **Portar de:** `js/game/track.js`, `run.js`, `props.js`, `timeline.js`, `input.js`, `score.js`.
- **Pronto quando:** dá para correr a Rua inteira em cubos cinza, coletando fitas que soam no grid.

## Etapa 5: câmera
- `ShotDirector`, câmeras Cinemachine por tipo de plano, trilhos por batida, `chase` com `look = path(sb + 1,5)`.
- Timeline em batidas (Update Method Manual) para a Rua.
- Snap de pixel como `CinemachineExtension`.
- **Portar de:** `js/game/camera.js`, `js/data/shots.js`.
- **Pronto quando:** a lista de planos da Rua (A3 §2.2) corta no tempo, sem cintilar.

## Etapa 6: Momentos de Foco e checkpoint
- `FocusMomentDef`, fases na grade, `tb` a 0,2, snapshot Foco, `VP_Foco`, prompts com anel.
- Retrato, `cpMeta`, rewind com decks A/B, ponte em fase, contagem, "PULAR ESTE TRECHO".
- Máquina de estados completa.
- **Portar de:** `js/game/focus.js`, `checkpoint.js`, `fsm.js`.
- **Pronto quando:** errar um foco volta ao checkpoint em ~2 s sem o pulso tropeçar (teste PlayMode: erro do grid < 1 ms depois do rewind).

## Etapa 7: render e arte
- Shader Graph toon (rampa de 3 degraus, rim, hemisfério), sombra de contato.
- Renderer Features: ID, contorno, paleta OKLab com LUT (e a ferramenta que gera as LUTs a partir de `PaletteDef`), vinheta por degrau, VHS, whip, impact.
- Opção B de resolução (RT 480×270 + escala inteira).
- Modelos: Tonho e Mateus ~900 tris, Boi ~1.500 (A2 §1).
- **Portar de:** `js/art/render.js`, `models.js`, `textures.js`, `world.js`, `fx.js`.
- **Pronto quando:** os prints de Unity e do protoF lado a lado batem em paleta e leitura.

## Etapa 8: dança
- `PoseDef`, `DanceMoveDef`, avaliador com warp, camadas e degraus de 12 fps; T0/T1 sempre ligados; os 12 passos.
- Boi com B0–B8; molas e Verlet para fitas e saia.
- **Portar de:** `js/art/actors.js` (`ACT.pose`, modos).
- **Pronto quando:** Tonho parado já parece dançar, e o corte cai no tempo mesmo com input adiantado.

## Etapa 9: briga
- Frases de 8 compassos (entrada, chama, responde, floreia, pose), varal de notas, povo como medidor, fôlego.
- Fases A, B e C; focos Embaixada, Rodopio e Pancada final; câmera `twoShot` com telegrafia.
- **Portar de:** `js/game/fight.js`, `js/data/fight.js`.
- **Pronto quando:** a Roda A inteira é jogável e lê como duelo de dança.

## Etapa 10: Morre, Levanta, festa, título e resultados
- Volumes e luz do Morre/Levanta (cone), confete e fogos, Estandarte/medalhas, tela de título, HUD final, pausa.
- **Portar de:** `js/game/hud.js`, `stage.js`, `main.js`.

## Etapa 11: acabamento
- Modo Brincante (5 fôlegos, pular após 1 falha), acessibilidade, opções de volume.
- Adivinhas do Mestre (opcional).
- Build Windows; avaliar Web (e só então `ADDRESSABLES.md`).
- Painel de revisão como no protoF (ritmo, arte, cinema/dança, UX, engenharia), tudo abaixo de 90 volta.

## Dependências entre etapas

```
1 Core -> 2 Ritmo -> 3 Música/Dados -> 4 Corrida -> 6 Foco/Checkpoint -> 9 Briga -> 10 Final -> 11
                                      \-> 5 Câmera ------^                 ^
                     7 Render (paralelo a partir da 2) ---------------------|
                     8 Dança  (paralelo a partir da 2) ---------------------/
```

Render (7) e dança (8) podem começar em paralelo assim que o relógio (2) existir, com um artista técnico em cada.
