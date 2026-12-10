# Dados em ScriptableObjects

O protoF guarda o conteúdo em `js/data/*` (timelines, focos, planos, paletas). Em Unity, cada tipo vira um **ScriptableObject (SO)**: um asset editável no Inspector, versionável, que o código lê e nunca escreve em runtime.

**Nenhum destes tipos existe ainda.** Esta é a lista a implementar, com os campos tirados dos documentos de design. As pastas já existem em `Assets/_Project/ScriptableObjects/`.

Toda posição no tempo é em **batidas da música (`sb`)**, compasso 2/4. Nunca em segundos: o andamento muda por seção, e segundos quebrariam tudo.

---

## 1. Música e tempo (`ScriptableObjects/Musica/`)

### `TempoMapDef` (`Musica/TempoMaps/`)
O mapa de andamento autoral da música (M1 §5).
- `beatsPerBar` = 2 (2/4)
- `segmentos[]`: `{ sbInicio, bpm, rampaAte? }`. Rua 116, perseguição 124, roda 120→128, Levanta acelerando até 144.
- Validação: todo `sbInicio` é linha de compasso (par).
- Em runtime, o Rhythm copia isso para o mapa de tempo vivo, que ganha segmentos novos a cada rewind.

### `SongSectionDef` (`Musica/Secoes/`)
Uma seção da música e do jogo: `apito, rua, boi, ladeira, bossA, bossB, bossC, morre, levanta, festa`.
- `id`, `sbInicio`, `sbFim`
- `cena` (nome da cena aditiva: Rua ou Roda)
- `subEstado` (`run`, `fight`, `cine`)
- `stems`: referência a um `StemSetDef`
- `camadasPorTier[]`: quais stems tocam em cada tier (`{ tier, stems[] }`)
- `paleta`: `PaletteDef`
- `volume`: o Volume Profile da seção (`VP_Rua` etc.)
- `chart`: `ChartDef` (só nas seções de corrida) ou `FightPhaseDef` (nas de briga)
- `checkpoints[]` (ids e `sb`)

### `SongDef`
A música inteira (~4 min): `tempoMap`, `secoes[]` em ordem, `judgeWindows`. Há um só no jogo, `SO_Musica_LevantaBoi`.

### `StemSetDef` e `StemDef`
- `StemDef`: `id` (`zab, bac, gan, caixa, tri, sanf, pand, palma, pife2, pad, coracao, boi`, do M2 §5.3), `clip`, `grupoMixer`, `volumePadrao`.
- `StemSetDef`: `stems[]` de uma seção. Todos com o mesmo comprimento e começando na amostra 0 = batida `sbInicio`.

### `StingerDef` (`Musica/Stingers/`)
M2 §5.2: `id`, `q` (granularidade em batidas), `maxWait`, `duck { db, releaseMs }`, `clips[]`, `fallback` (outro `StingerDef`). Ex.: `STG_FocoOk` (q 2, duck −3 dB/250 ms), `STG_ParouPorQue` (q 0,5).

### `JudgeWindowsDef`
Janelas em ms: `espelho`, `bom`, `raspou`. Mais `calibracaoMaxMs` (±60) e o passo do integrador.

### `ChartDef` (a timeline da corrida)
É o `TL.rua` do B2 §3.6. Uma lista ordenada de entradas, cada uma com `b` (batida) e um tipo. Use `[SerializeReference]` para a lista polimórfica:

| Tipo | Campos |
|---|---|
| `Cam` | `plano` (`ShotDef`) |
| `Turn` | `graus`, `compassos` |
| `Line` | `ate`, `fonte` (`melodia`, `terca`), `douradas[]` |
| `Checkpoint` | `id` |
| `Obstaculo` | `tipo` (`banco`, `cesto`, `muro`), `lado` |
| `Focus` | `FocusMomentDef` |
| `Fork` | `compassos`, ramo L `{ linha, camada }`, ramo R `{ linha, camada }` |

O **compilador** (C# puro) ordena e valida: todo foco começa numa linha de compasso e tem checkpoint 1 compasso antes; um checkpoint a cada 8 a 16 batidas; nenhuma linha de fita atravessa uma bifurcação sem chave de ramo. Erro de validação aparece no Inspector (via `OnValidate`) e num teste EditMode.

---

## 2. Momentos de Foco (`ScriptableObjects/Foco/`)

### `FocusMomentDef`
Direto do B2 §4.1:

| Campo | Exemplo | Nota |
|---|---|---|
| `id` | `masc1` | |
| `bar` | 60 | `sb` de entrada, sempre linha de compasso |
| `checkpoint` | `rua2` | o compilador exige `cp.sb <= bar − 2` |
| `bars` | 2 | duração musical |
| `timeScale` | 0,2 | velocidade do mundo (`tb`) dentro do foco |
| `musica` | `foco` | modo da música (snapshot Foco) |
| `camera` | `ShotDef` close | |
| `alvo` | `masc1` | id do ator focado (âncora do prompt) |
| `prompts[]` | `{ b: 62.0, acao: Golpe }`, `{ b: 63.5, acao: Golpe, segurar: 0.5 }` | sempre no grid de colcheia |
| `tolerancia` | 1 | erros antes de "deu errado" |
| `dano` | 1 | fôlego perdido por erro |
| `onSucesso` / `onFalha` | `desmascara` / `tropeco` | ids de reação |

Focos previstos: **corrida** `masc1`, `masc2`, `boiChifrada`, `muro`, `cestoGrande` (o PLANO_V2 fixa 2: salto da ladeira e povo abrindo caminho); **briga** `embaixada`, `rodopio`, `pancadaFinal`.

### `DifficultyDef`
`folego` (3; Brincante 5), `falhasParaPular` (3; Brincante 1), multiplicadores de janela.

---

## 3. Dança (`ScriptableObjects/Danca/`)

### `PoseDef`
Uma pose-chave: mapa `parte → rotação (x, y, z)` mais `pelveY`. As partes do rig de Tonho (14) e do Boi (`rig, corpo, pescoco, cabeca, rabo, saia`). Feita a partir de uma pose do rig no Editor (botão "capturar pose", ferramenta futura no módulo Editor).

### `DanceMoveDef` (`Danca/Tonho/`)
Um passo do A3 §3.2 e §5.4. Os 12 passos de Tonho: T0 Pisada, T1 Corrida-pisada, T2 Ginga lateral, T3 Corte de embaixada, T4 Trupé, T5 Giro, T6 Estocada pesada, T7 Tesoura, T8 Cruzado de espelho, T9 Toureio, T10 Mesura, T11 Palma-pisada, T12 Pouso de herói. Mais o "Tropeço-rodado" (dano dançado).
- `id`, `nome`, `len` (batidas), `loop`
- `contato` (batida relativa onde o golpe cai no tempo)
- `chaves[]`: `{ t, pose (PoseDef), ease }`. Easings: `outBack(1.7)`, `inCubic`, `outExpo`, `inOutSine`, `inOutQuad`
- `mascara`: peso por parte (o corte usa peito, braços e espada a 100% e pernas a 30%)
- `gatilho`: ação de input ou automático
- Opcional: `clip` (AnimationClip) se o passo vier do Blender em vez de poses (ver `ANIMACAO_CINEMA.md`)

### `BoiMoveDef` (`Danca/Boi/`)
Os passos do Boi (A3 §3.3) com o significado de duelo do B1 §2.1:
- `id` (B0 Bambolê ... B8 Toada), `len`, `chaves[]`, como no `DanceMoveDef`
- **Telegrafia** (a regra de ouro do B1: uma forma, uma cor, um som e uma pose): `formaAviso` (losango, círculo...), `corAviso` (só as reservadas do A1: sonar `#4BF0C8`, lima `#C8FF3C`), `somChamada` (`StingerDef` ou clip), `poseChamada`
- **Resposta esperada**: `Ginga`, `Golpe`, `SegurarGolpe` (com soltura no acento), `GingaLarga`
- `resultado`: contra, +1 fita, +2 fitas, só desvio
- `respostaTonho`: `DanceMoveDef` que Tonho executa no acerto (Passo de Estrela, Laço, Laço Comprido, Capa)

---

## 4. Briga (`ScriptableObjects/Briga/`)

### `DuelPhraseDef` (`Briga/Frases/`)
A frase de 8 compassos do B1 §2.2:
- `entrada` (compassos 1-2): giro de 1/8 da roda, cumprimento
- `chama` (3-4): `golpes[]` `{ b, BoiMoveDef }`, em batidas relativas à frase
- `responde` (5-6): normalmente repete a chamada; pode trazer variação
- `floreia` (7): janela livre, quantização (colcheia), figuras com bônus (Pisada, Balanço, Troca de Cordão)
- `pose` (8): `PoseDef` combinada de Tonho e do Boi, `ShotDef` do corte

### `FightPhaseDef`
Fases A, B e C (~94 s): `frases[]`, `tempoMap` local (roda 120→128, C a 132), `focos[]` (Embaixada, Rodopio, Pancada final), `camadasDeDominio` (M2 §4.3).

### `CrowdMeterDef`
O povo como medidor (B1 §6.3): limiares e reações (3 reações da multidão, A3 §3.4).

---

## 5. Cinema (`ScriptableObjects/Cinema/`)

### `ShotDef` (`Cinema/Planos/`)
O formato do A3 §5.3:
- `id` (`S06`, `FM1`, `RA`...), `b0`, `b1`
- `tipo`: `rail | orbit | side | top | hero | chase | front | twoShot`
- `fov` ou `orthoSize`
- `trilho`: id de uma `SplineContainer` na cena (a cena registra os trilhos por id)
- `seguir`, `leadBeats`, `sway { yaw, periodBars, phase }`
- `entrada` / `saida`: `cut | whip | swing | dolly | crash | smash | match` com parâmetros (`at`, `yaw`, `pal`)
- `batidas[]`: eventos dentro do plano `{ b, acao, k }`
- `foco`: `{ letterbox, bgSat, vinheta }`
- `telegrafia`: `{ crashAt: −2, freezeAt: −1 }`

Ver em `ANIMACAO_CINEMA.md` quando um plano vira `ShotDef` e quando vira um clipe na Timeline.

---

## 6. Arte (`ScriptableObjects/Arte/Paletas/`)

### `PaletteDef`
Uma por seção (A1 §3): `rua`, `corrida`, `roda`, `morre`, `levanta`, `creditos`.
- `env[16]` e `char[16]` (cores)
- `sol { cor, intensidade, direcao }`, `ambiente { ceu, horizonte, chao }`, `nevoa { cor, inicio, fim }`, `rim { cor }`
- `ceuGradiente[]`
- `lutEnv`, `lutChar`: as LUTs geradas (botão "Gerar LUT OKLab" no Inspector, ferramenta do módulo Editor)
As listas de cores de cada seção estão em `RENDER_POSTPROCESSING.md` §6.

### `PromptStyleDef`
Ação → forma, cor (reservadas do A1), ícone da tecla, som de aviso.

### `MedalThresholdsDef`
Bronze/prata/ouro por seção (40/70/90% do placar perfeito do modo automático).

---

## 7. Eventos e estado (`ScriptableObjects/Eventos/`)

Os canais `EVT_*` e os SOs de estado de runtime (`SO_Estado_Musica`, `SO_Estado_Folego`). Ver `ARQUITETURA.md` §3. Estes são os únicos SOs que mudam em runtime, e por isso são zerados no começo da partida.

---

## 8. Como o designer edita

1. **Criar:** botão direito na pasta certa, *Create > LevantaBoi > <Área> > <Tipo>*. Nome com o prefixo `SO_` (ver `CONVENCOES.md`).
2. **Editar:** pelo Inspector. As listas de batidas mostram a batida e o compasso (`b 62 = c31 t1`). Erros de validação aparecem em vermelho no Inspector (`OnValidate`) e o teste EditMode do compilador quebra se algo estiver fora do grid.
3. **Ajustar ao vivo:** dá para mexer num SO de dado com o jogo rodando e ver na hora (ótimo para afinar janelas e poses). **Cuidado:** mudança em play mode **fica salva** no asset. Para experimentar sem salvar, duplique o asset antes.
4. **Pular para um trecho:** um campo `secaoInicial` / `checkpointInicial` no Bootstrap (equivalente a `?secao=` e `?cp=` do protoF) começa o jogo naquele ponto.
5. **Revisar:** SO é YAML de texto. O diff no Git mostra exatamente o que mudou (`bar: 60` → `bar: 62`). Dois designers no mesmo SO ao mesmo tempo dá conflito: combine quem mexe.
6. **Portar do protoF:** os arquivos `js/data/*.js` são JSON quase puro. Uma ferramenta de Editor (ROADMAP, etapa 3) importa `tl_*.js`, `focus.js` e `shots.js` direto para SOs, para ninguém redigitar batida por batida.
