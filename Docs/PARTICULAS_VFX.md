# Partículas e VFX

## 1. Decisão: Shuriken (Particle System), não VFX Graph

O pacote VFX Graph **não está instalado**. Usamos o Particle System embutido (Shuriken).

| Critério | Shuriken | VFX Graph |
|---|---|---|
| Quantidade de partículas deste jogo | centenas, no máximo alguns milhares (confete do Levanta) | feito para centenas de milhares |
| Plataforma | roda em tudo, incluindo WebGL | exige compute shader: **não roda em WebGL** e falha em placas fracas |
| Controle por código no relógio da música | `Emit()`, `simulationSpeed`, `Simulate(t)` diretos e determinísticos | dirigido por eventos e atributos; mais indireto |
| Pixel-art (pontos, quads duros, poucas cores) | simples | sobra recurso |
| Custo para o time aprender na jam | baixo | alto |
| Colisão com o mundo | física de verdade (barata em pouca quantidade) | depth buffer |

**Quando reconsiderar:** só se um efeito precisar de dezenas de milhares de partículas e o alvo for só PC. O Editor 6000.3.21f1 traz `com.unity.visualeffectgraph` 17.3.0 disponível.

## 2. Partículas presas ao pixel

Elas são desenhadas no buffer de 480×270, então já saem em blocos. As regras para não "borrar":

- **Textura Point, sem mip, pequena** (4×4 a 16×16), desenhada à mão com 2 ou 3 cores da paleta. Sem gradiente suave e sem "soft particle".
- **Alpha clip / cutout, não blend suave.** Transparência parcial vira cor intermediária que a paleta transforma em ruído. Se precisar de transparência, use dither de 2 níveis no shader.
- **Tamanho em múltiplos de texel do mundo** no plano em que aparece: 1, 2 ou 3 pixels lógicos. Partícula de 1,4 px cintila.
- **Animação em degraus:** *Texture Sheet Animation* com 3 a 4 quadros a 12 fps (como os personagens), não rotação contínua suave.
- **Material com ID FX** (Rendering Layer `FX`) quando a cor tem que ficar exata (faísca de acerto, telegrafia). As outras entram na quantização normal.
- **Tempo:** a simulação anda pelo relógio do mundo. Dentro de um foco, `main.simulationSpeed = timeScale` (0,2). **Exceção:** o confete de acerto do jogador fica em velocidade normal, para a resposta ser imediata (B2 §4.2).
- **Disparo no relógio ouvido:** o efeito dispara quando o canal de evento chega (o evento já vem com o `dspTime` do grid). Nunca com `Invoke` ou atraso em segundos.
- **Pool:** todo efeito frequente é um prefab num pool (sem `Instantiate`/`Destroy` no meio da música).

## 3. Lista de efeitos

| Efeito | Prefab | Técnica | Quando | Fonte |
|---|---|---|---|---|
| **Confete de acerto** | `FX_Confete_Acerto` | Shuriken, burst de 12–20 quads de 1–2 px nas cores do figurino (encarnado, ouro, azul-rei, verde, rosa) | coleta de fita, acerto de prompt | B2 §6.3 `run:collect`, `focus:judge` |
| **Confete do Levanta / festa** | `FX_Confete_Festa` | Shuriken, emissão contínua de cima, gravidade baixa, ruído; até ~2.000 | Levanta e festa | A3 §2.8–2.9 |
| **Fitas** (as do chapéu, da espada e as 24 "vidas" do Boi) | parte dos prefabs dos personagens | **não é partícula**: Line Renderer com 4–8 pontos movidos por Verlet (código, A2 §4.3); largura em pixels inteiros | sempre | A2 §4.3 |
| **Rastro de fita na corrida** | `FX_Rastro_Fita` | Trail Renderer curto, *Min Vertex Distance* alto (poucos segmentos), cor chapada | raspão, balanço | `run:graze`, `run:swoop` |
| **Poeira** | `FX_Poeira_Raspada`, `FX_Poeira_Pisada` | Shuriken, 4–8 puffs de 2–3 px, 3 quadros, cor do chão da seção (taipa/areia) | raspada do Boi (aviso da investida), pisadas fortes, pouso de herói | A3 §3.3 B1 |
| **Puff de chita** (erro) | `FX_Puff_Chita` | Shuriken, flores de chita em sprite de 3 quadros | dano, erro de prompt | B2 §4.2 |
| **Faísca de espelho/espada** | `FX_Faisca_Espelho` | 1–3 pixels brancos `#FFFFFF` em cruz, 2 quadros, ID FX, emissão > 1 (bloom) | acerto ESPELHO, contra | A1 §2d |
| **Impact frame** | Renderer Feature + `FX_Impacto` | 1 frame de tela cheia em branco pleno/invertido (pós, módulo Rendering) + hit-stop de 50–100 ms (só visual) + shake curto | PERFEITO, pose final, finalizações | A2 §3, B2 §4.2 |
| **Smears** (quadros de borrão) | dentro da animação | **mesh de smear** (lâmina esticada) mostrado em 1 quadro do passo, ou Particle System *Stretched Billboard* de 1 partícula alinhada ao golpe | corte de embaixada, giro, estocada | A2 §3.4 |
| **Vinheta de foco** | `VP_Foco` + UI | Volume (peso guiado pela batida) + letterbox de 18 px na UI + dessaturação de fundo pelo passe de paleta | Momentos de Foco | A3 §4.2, B2 §4.2 |
| **Anel do prompt** | UI | anel que fecha sobre o alvo (estilo Ouendan), formas e cores reservadas | foco | B2 §4.2 |
| **Rewind VHS** | Renderer Feature | linhas e deslocamento horizontal, confete tocado ao contrário (`Simulate` com tempo decrescente) | "deu errado" | B2 §4.4 |
| **Fogos** | `FX_Fogos` | Shuriken com sub-emitters, 3 cores da chita | Levanta, festa | A1 §3.5 |
| **Cone do Levanta** | `PF_Cone_Levanta` | mesh + Spot (ver `ILUMINACAO.md` §5) | Levanta | A1 §3.5 |
| **Bandeirinhas ao vento** | parte do cenário | vertex shader simples (balanço no contratempo), não partícula | sempre | A3 §5.5.5 |

## 4. Organização

- Prefabs em `Prefabs/VFX/`, materiais em `Art/Materials/FX/`, texturas em `Art/VFX/Texturas/`, sistemas-base em `Art/VFX/Particulas/`.
- Um prefab por efeito, com *Play On Awake* desligado. Quem dispara é um ouvinte de canal de evento (ex.: `FxOnEvent` que escuta `EVT_Run_Collect` e pega um `FX_Confete_Acerto` do pool).
- *Simulation Space* = World para o que fica no chão (poeira); Local para o que acompanha o personagem.
- Desligue *Cast Shadows* e *Receive Shadows* em todas as partículas.
