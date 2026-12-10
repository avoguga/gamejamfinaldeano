# Áudio

Base: M1 (composição), M2 (música adaptativa), B2 §5.3–5.4 (relógio no rewind). No protoF o som é Web Audio sintetizado + samples CC0. Em Unity, a música vira **stems renderizados** (do REAPER ou do próprio protoF) e as notas do jogador viram **samples por nota**, tudo agendado no relógio do áudio.

## 1. Recomendação: áudio nativo do Unity (sem FMOD/Wwise)

| | Unity nativo | FMOD Studio | Wwise |
|---|---|---|---|
| Sincronia de amostra | `PlayScheduled(dspTime)` é exato na amostra; stems começam juntos | exato; quantização de transição pronta | exato |
| Música adaptativa (camadas, troca no compasso) | feita por nós em C# (é pouco código: camadas por volume, decks A/B) | pronta (marcadores, quantização, parâmetros) | pronta, mais poderosa |
| Rewind com ponte em fase (B2 §4.4) | controle total do agendamento | possível, mas brigando com a timeline do evento | idem |
| Integração e build | zero | plugin, banks, mais um app, mais um passo de build | plugin pesado |
| Licença | incluída | gratuita para orçamento pequeno; conferir os termos | gratuita para orçamento pequeno; conferir os termos |
| Curva para a jam | já conhecida | média | alta |

**Escolha: nativo.** O núcleo do jogo é um agendador próprio no relógio de áudio (como no protoF), e o nativo dá exatamente isso sem camada extra. **Reavaliar FMOD** se a parte horizontal (troca de trechos, variações) crescer a ponto de virar um sistema grande, ou se entrar um sound designer que já trabalha em FMOD.

## 2. AudioMixer

O mixer já existe: `Audio/Mixers/LevantaBoi_Mixer.mixer` (criado por script de setup).

```
Master
  Musica
    Stems      <- todos os stems da tomada atual (decks A e B)
    Foco       <- pad + zabumba-coração do Momento de Foco (fora do duck)
    Ponte      <- zabumba + ganzá do rewind e a contagem
    Stingers   <- "Ê!", prato, apito, sucesso do foco
  SFX
    Jogador    <- notas da mão (pife/sanfona), espada, pisada
    Boi        <- mugido, raspada, cascos
    Povo       <- "ÊÊ!", "ooo", palmas
    UI         <- menu, calibração
```

Snapshots: **Normal**, **Foco**, **Ponte**, **Pausa**.

| Snapshot | Stems | Foco | Ponte | Outros |
|---|---|---|---|---|
| Normal | 0 dB | −80 dB | −80 dB | — |
| Foco | −80 dB **ou** lowpass 900 Hz (M2 §5.5) | 0 dB | −80 dB | reverb +6 dB no Foco |
| Ponte | −80 dB | −80 dB | 0 dB | lowpass na tomada antiga (ver §4) |
| Pausa | lowpass 500 Hz em Master | — | — | (o jogo também chama `AudioListener.pause`) |

### Passo manual (o script não consegue fazer)
Abra o mixer (*Window > Audio > Audio Mixer*) e:
1. Ponha um efeito **Lowpass Simple** no grupo `Stems` e outro no `Master`.
2. Ponha um **SFX Reverb** no grupo `Foco` (ou um send para um grupo de reverb).
3. Ajuste os volumes de cada snapshot pela tabela acima (selecione o snapshot e mexa nos faders).
4. **Exponha** os parâmetros (botão direito no parâmetro, *Expose*) e renomeie em *Exposed Parameters*: `Vol_Master`, `Vol_Musica`, `Vol_SFX` (opções do jogador), `Duck_Musica` (volume do grupo Musica, para o ducking), `LP_Stems` (cutoff).

## 3. Agendamento por `dspTime`

- **Tudo musical é agendado:** `AudioSource.PlayScheduled(t)`, `SetScheduledStartTime(t)`, `SetScheduledEndTime(t)`, com `t` em `AudioSettings.dspTime`. Nunca `Play()` para coisa que tem que cair no tempo.
- **Lookahead de 120 a 200 ms:** o agendador (no `Update`) agenda tudo o que cai antes de `dspTime + lookahead`. Margem mínima de 6 ms (`MIN_LEAD`).
- **Buffer DSP = 256** (já configurado em *Project Settings > Audio*). Latência menor; se der estalo em máquina fraca, suba para 512.
- **Pool de `AudioSource`s** para one-shots (notas do jogador, prompts, stingers): uns 24, roteados para o grupo certo. `PlayScheduled` numa fonte já ocupada corta o som anterior, então o pool escolhe a fonte livre.
- **Notas do jogador quantizadas:** a nota do golpe/fita soa na próxima linha de grid que ainda dá para tocar (`ARQUITETURA.md` §4.4). A altura vem da toada naquela batida (`pitchAt(sb)`). Samples por nota (melhor) ou um sample com `pitch` (aceitável em intervalos curtos).
- **Snapshots e `TransitionTo` NÃO são agendáveis no `dspTime`** (rodam em tempo real, a partir do frame em que são chamados). Para mudanças que têm que cair **exatamente** no compasso (corte da banda na entrada do foco, entrada da ponte), use agendamento nas fontes (`SetScheduledEndTime` / `PlayScheduled`) ou volume por fonte. Use snapshot para o que tolera ±1 frame (varredura de filtro, reverb, pausa).
- **Ducking:** automação, não compressor (M2 §5.5). O parâmetro exposto `Duck_Musica` é baixado no evento (−4 dB no pouso, −3 dB no contra, −3 dB no sucesso do foco) e recupera em 120–250 ms. Regra do M2: o foco mexe no lowpass e nos stems; o duck mexe só no `Duck_Musica`. Nunca dois donos no mesmo parâmetro.

## 4. Stems e camadas

### 4.1 Vertical (camadas)
- Os stems do M2 §5.3: `zab, bac, gan, caixa, tri, sanf, pand, palma, pife2, pad, coracao, boi`.
- Cada stem é um `AudioSource` próprio, todos agendados com **o mesmo `PlayScheduled(t0)`** no começo da seção. Ficam sempre tocando; o que muda é o volume.
- A camada entra e sai **na linha de compasso** com rampa curta (30 ms), decidida pelo tier e pelo estado (`SO_Estado_Musica`).
- A "melodia sempre audível" (PLANO_V2 §7): a sanfona-guia abaixa quando a mão toca.

### 4.2 Horizontal (seções e rewind)
- Uma seção = um conjunto de stems do mesmo comprimento (`StemSetDef`). A troca de seção é agendada na linha de compasso: o conjunto novo com `PlayScheduled(G)` e o antigo com `SetScheduledEndTime(G)` + fade.
- **Decks A/B:** dois conjuntos de fontes. No rewind (B2 §4.4, M2 §5.4):
  1. Falha: a tomada atual (deck ativo) recebe fade de 0,3 s + lowpass ("fita parando"). As fontes param por ganho e por `SetScheduledEndTime`, nunca `Stop()` seco.
  2. A ponte (zabumba + ganzá, grupo `Ponte`) entra na próxima semicolcheia livre, no grid antigo.
  3. No deck livre, cada stem recebe `timeSamples` = posição de `cp.sb − 2` e `PlayScheduled(G)`.
  4. Compasso de contagem (apito, "UM, DOIS"), depois banda inteira em `cp.sb`.
- O relógio nunca para nem volta: `dspTime` só anda; quem ganha um segmento novo é o mapa de tempo.

### 4.3 Momento de Foco (M2 §3)
Na linha de compasso do `bar`: stems abaixam (ou lowpass 1,8 kHz → 900 Hz), entra a camada **Foco** (zabumba-coração no 1, acorde sustentado da sanfona, coro "o", reverb +6 dB). Os prompts tocam a próxima frase da toada como notas. Sucesso: `STG_FocoOk`. Falha: "Parou por quê?", tape-stop e rewind.

## 5. Import settings

| Tipo | Load Type | Formato | Outros |
|---|---|---|---|
| Stems de música (1–2 min por seção) | **Compressed In Memory** | Vorbis, qualidade 70–80% | *Preload Audio Data* ligado; 48 kHz; todos com o mesmo comprimento. (Streaming economiza memória, mas tem atraso de início; só use se a memória apertar e agende com folga de pelo menos 0,5 s) |
| Stingers, notas do jogador, percussão curta | **Decompress On Load** | PCM ou ADPCM | Preload ligado; sem silêncio no começo do arquivo (corte no transiente) |
| Povo, ambiência longa | Compressed In Memory | Vorbis | |
| SFX 3D | qualquer acima | | *Force To Mono* ligado |

- **Sem silêncio no começo dos stems.** Amostra 0 = batida de início da seção. O protoF não tem esse problema porque sintetiza; aqui um silêncio de 20 ms desalinha tudo.
- Nome: `MUS_<Secao>_<BPM>_<Instrumento>.wav` (fonte em WAV 48 kHz/24 bits pelo LFS; o Unity comprime na importação).
- Créditos: samples CC0 (FreePats, VCSL, ver `ideias/v2/samples_candidatos/`) com linha em `CREDITOS.txt`.

## 6. Latência e calibração

- Latência de saída inicial: `bufferSize / sampleRate` (de `AudioSettings.GetDSPBufferSize`) mais uma margem; refinada pela calibração.
- **Calibração** (tecla C, mapa `Sistema/Calibrar`): bater no tempo de um clique por 8 a 16 batidas, mediana do erro = offset.
- **Autocalibração leve** (M2 §6.1): integrador com teto de ±60 ms, ignorando julgamentos de dentro de foco e de compassos com hit-stop.
- **Troca de saída** (fone Bluetooth no meio do jogo): `AudioSettings.OnAudioConfigurationChanged` → reancorar o relógio e sugerir recalibrar. Com latência alta, o som do jogador sempre vai para a próxima linha de grid.
- Metas do M2 §6.2: aperto → corpo reage em 1 frame; aperto → som do jogador em até 1/16 + latência; erro som × imagem até ±20 ms.
