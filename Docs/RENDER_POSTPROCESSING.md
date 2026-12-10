# Render e pós-processamento (URP para 3D pixel-art)

Base: A1 (paleta), A2 §2 (render), A3 §5.5 (pixels estáveis). O alvo visual é o do protoF, com contorno de 1 px, cel de 3 faixas, paleta quantizada em OKLab e 400×225 a 480×270 pixels lógicos. Em Unity a resolução lógica é **480×270**, porque divide 1080p por 4 e 1440p por 5,33 (ver "Opção B" abaixo para escala inteira).

## 0. Por que URP

- Renderer Features com Render Graph (Unity 6) permitem os passes próprios de que precisamos: contorno por profundidade+normal+ID, quantização de paleta, VHS do rewind, whip.
- *Render Scale* com filtro **Point** dá pixel-art sem uma linha de código (ver §1).
- Shader Graph para o toon com rampa e rim, Volumes para o clima por seção, Decals para a sombra de contato e as poças de lamparina. Forward+ aguenta muitas lanternas na Roda.
- Roda em PC e, se precisar, em Web. HDRP é pesado demais e não tem vantagem para este visual.

## 1. O que já está configurado

| Asset | Onde | Configuração |
|---|---|---|
| `URP_PC` (qualidade PC) | `Settings/URP/` | **Render Scale 0,25** e **Upscaling Filter = Point** (1920×1080 → 480×270), MSAA desligado, HDR ligado, Depth Texture ligada (o contorno precisa), Opaque Texture desligada, sombra dura (soft shadows desligado), distância de sombra 60 |
| `URP_Leve` (qualidade Mobile/Web) | `Settings/URP/` | mesmo ajuste |
| `URP_PC_Renderer` / `URP_Leve_Renderer` | `Settings/URP/` | Forward+, SSAO **desligado** (o A2 troca por sombra de contato) |
| `URP_GlobalSettings` | `Settings/URP/` | padrão do template; Volume padrão = `VP_Default` |
| Volume Profiles | `Settings/Volumes/` | `VP_Rua`, `VP_Corrida`, `VP_Roda`, `VP_Morre`, `VP_Levanta`, `VP_Creditos`, `VP_Foco` (ver §5) |
| `RT_PixelArt_480x270` | `Settings/RenderTextures/` | RenderTexture 480×270, profundidade 24, filtro Point, sem mip e sem AA, para a Opção B |

Nas cenas: a câmera do `Bootstrap` tem pós-processamento ligado, AA = None, FOV 30, near 0,5 e far 200 (A3 §5.1). Cada seção tem um Volume global de peso 1 e Volumes extras de peso 0 que o jogo sobe por código (Corrida, Morre, Levanta, Foco).

## 2. Baixa resolução com ampliação Point

### Opção A (configurada, sem código): Render Scale + Point
- O URP renderiza a câmera a 25% e amplia com vizinho mais próximo. A UI em *Screen Space Overlay* continua em resolução cheia, que é o que queremos para o texto.
- Limite: a resolução lógica acompanha a da tela. Em 1440p fica 640×360, em 4K 960×540. Os pixels ficam do mesmo tamanho físico, mas a "quantidade de mundo" na tela muda e um 1366×768 dá escala não inteira.
- Serve para começar já e para o time ver o estilo desde o primeiro dia.

### Opção B (recomendada para o jogo final, com código): RT fixo + escala inteira
- A câmera do jogo renderiza para um RT fixo de **480×270** (o `RT_PixelArt_480x270`), com Render Scale 1.
- Uma etapa final (Renderer Feature de blit ou uma câmera de apresentação) amplia o RT para a tela com o **maior fator inteiro** que cabe e preenche o resto com o breu `#0E0B1F` (letterbox). O deslocamento de subpixel da câmera (ver §3) é aplicado aqui, no blit.
- Todos os passes de pós (contorno, paleta) rodam a 480×270: barato, e cada pixel lógico é um pixel de verdade.
- A UI continua por cima, em resolução cheia.

## 3. Câmera estável (snap de pixel no estilo t3ssel8r)

O problema: num mundo 3D renderizado em baixa resolução, qualquer movimento de subpixel da câmera faz as bordas "cintilarem".

**Planos ortográficos (SIDE, TOP):**
1. Calcule o tamanho de um texel no mundo: `texel = 2 · orthoSize / alturaRT`.
2. Leve a posição da câmera para o espaço da câmera (eixos direita/cima), arredonde para múltiplos de `texel` e volte. A câmera só anda em passos de 1 pixel lógico.
3. Guarde o resto (a parte fracionária que foi arredondada) e desloque a imagem final por esse resto no blit da Opção B. O movimento fica liso, mas o conteúdo do RT nunca nada.
4. Zoom só em degraus de `orthoSize` com texel "redondo" (A3: 4,5, 6 e 7,5). Nunca interpolar `orthoSize`.

**Planos em perspectiva** (a maioria dos planos do A3):
- **Snap do alvo:** depois do `LookAt`, projete o sujeito principal, meça o erro de subpixel e desloque a câmera no plano da tela para o sujeito cair num pixel inteiro. O personagem não treme; o fundo pode nadar um pouco.
- **Câmera em degraus nos planos lentos** (grua, órbita, dolly): atualize a pose a 12 fps travada na batida, como a animação. Parece stop-motion e combina com o estilo.
- **Movimento lento e contínuo é proibido.** Ou o plano é parado, ou anda em degraus, ou é rápido (chicote, perseguição).
- Em Unity, isso entra como uma **`CinemachineExtension`** no estágio final do pipeline do Cinemachine (módulo Camera). Assim vale para todas as câmeras virtuais sem mexer em cada uma.
- Linhas finas (fios das bandeirinhas) com no mínimo 1,5 px de espessura projetada, ou trocadas por quads.

## 4. Os passes de estilo (Renderer Features, módulo Rendering)

Ordem no frame:

```
Opacos (toon Shader Graph)  ->  ID pass  ->  CONTORNO  ->  Transparentes/partículas
  ->  Pós do URP (bloom, color adjustments, vinheta, LUT)  ->  QUANTIZAÇÃO DE PALETA (OKLab)
  ->  efeitos de tela (rewind VHS, whip, impact frame)  ->  ampliação Point  ->  UI
```

### 4.1 Materiais com ID (ambiente, personagem, FX, povo)
O A1 §6 pede que o pós saiba o que é cenário, personagem, FX e plateia. Em Unity:
- Use **Rendering Layers** do URP. *Passo manual:* em *Project Settings > Tags and Layers > Rendering Layers*, nomeie: 1 `Cenario`, 2 `Personagem`, 3 `FX`, 4 `Povo`. Cada `Renderer` marca a sua.
- Um passe de ID desenha os opacos com um material de override, por camada, num RT `R8` (Cenario 0,0; Povo 0,25; Personagem 0,5; FX 1,0).

### 4.2 Contorno de 1 px
- Entradas: `_CameraDepthTexture`, `_CameraNormalsTexture` (a Feature pede com `ConfigureInput(ScriptableRenderPassInput.Normal)`) e o RT de ID.
- Borda quando: salto de profundidade (em espaço linear), ou ângulo entre normais acima do limiar, ou troca de ID.
- Cor: **breu `#0E0B1F`** em volta de personagem; **anil `#2E2A55`** no ambiente contra o céu (A1 §6.6). Só o pixel de dentro do objeto mais próximo recebe a cor, para a linha ter 1 px.
- Injetado em `AfterRenderingSkybox`/antes dos transparentes, para o bloom e as partículas ficarem por cima.

### 4.3 Toon com rampa e rim (Shader Graph, `Art/Shaders/Toon/`)
- `SG_Toon_Personagem` e `SG_Toon_Cenario`, Unlit Graph com nó *Custom Function* lendo a luz principal (`GetMainLight`, sombra incluída).
- **Rampa de 3 degraus** em `N·L` (A1 §6.5 e A2 §4.1): `step` duro, sem meio-tom contínuo, porque o quantizador "suja" gradiente.
- **Rim fresnel de 1 px** na cor da seção, lida de uma propriedade global (`_LB_RimColor`). Roda: `#6FA8FF` (frio, vindo da plateia). Corrida: `#FFE7A8` (quente, de trás). Levanta: branco.
- **GI falso:** hemisfério céu/chão a partir das cores de ambiente da cena (Trilight, já configurado em cada cena).
- **Sombra de contato:** Decal Projector do URP com um blob, ou um quad, sob cada personagem (A2 §2.3 e §4.2).
- Sub Graphs reaproveitáveis em `Art/Shaders/SubGraphs/` (`SSG_RampaToon`, `SSG_Rim`). Funções HLSL comuns (OKLab, ditherização) em `Art/Shaders/Include/`.

### 4.4 Quantização de paleta em OKLab com LUT
- Por que OKLab: em RGB, laranja, areia e pele colidem e "tudo vira marrom" (A1 §1 e §6.1). A distância usa peso extra em L: `dot(e·e, (2, 1, 1))`.
- **LUT pré-calculada** (A2 §2.7): uma ferramenta de Editor (módulo Editor) lê um `PaletteDef` e gera uma LUT 3D (32³ ou 64³) que leva qualquer cor à cor mais próxima da paleta em OKLab. Uma para `env[16]` e uma para `char[16]`. Em runtime é só uma leitura de textura por pixel.
- O passe escolhe a LUT pelo ID: Cenario/Povo → `LUT_<secao>_Env` (o Povo cai na mini-rampa de 3 tons do A1 §6.8), Personagem → `LUT_<secao>_Char`, **FX → sem quantização** (as cores de telegrafia sonar `#4BF0C8` e lima `#C8FF3C` passam intactas).
- Fica **depois** do pós do URP, para que bloom, vinheta e color adjustments também caiam na paleta.
- **Atalho sem código para testar:** gere a LUT da seção como strip 2D (1024×32) e jogue no override *Color Lookup* do Volume (já está em todos os perfis, com contribuição 0). Isso quantiza a tela inteira numa paleta só (sem separar personagem e cenário). Para isso, deixe *Color Grading Mode* = Low Dynamic Range no URP asset e valide com uma imagem de teste: o Color Lookup do URP trabalha no espaço de grading, então confira as cores com o conta-gotas.
- **Dither** (A1 §6.4): só dentro de rampas (entre os dois vizinhos de L), força 0,03 no ambiente e 0 nos personagens, ancorado no texel do mundo nos planos parados e na tela em movimento. O dither global do protoE sai.
- **Troca de paleta na batida:** a Feature recebe duas LUTs e um `k`; o wipe em dither dura 1 batida (já existe no protoF).

### 4.5 Bloom sem perder o pixel
- O bloom roda em baixa resolução, então já sai em blocos. Mais:
  - **Threshold acima de 1** (HDR): só passam o espelho do chapéu e o brilho da espada (`#FFFFFF`, L2), a lamparina e os fogos. Os materiais desses pontos têm emissão acima de 1.
  - **Scatter baixo** (0,3) e **High Quality Filtering desligado**: halo curto e em blocos.
  - O bloom acontece **antes** da quantização. O halo é levado para as cores da paleta e fica com borda dura, em degraus, como pixel-art desenhada.
- **Tonemapping = None** em todos os perfis: o tonemapper deslocaria as cores antes da paleta.

### 4.6 Color grading, vinheta e foco
- **Color Adjustments** de cada Volume dão o clima da seção. A cor exata vem da LUT.
- **Vinheta do URP** (multiplicativa) é o provisório. O certo para o A1 §6.7 é a vinheta **descer 1 degrau de rampa** (índice mais escuro da mesma rampa). Isso entra como parâmetro do passe de paleta (`_LB_VignetteK`).
- **Momentos de foco:** o `VP_Foco` (prioridade 10) sobe de peso 0 para 1 em 1/4 de batida na entrada do foco e desce em 1/2 batida na saída, guiado pelo relógio da música. Ele traz vinheta forte e fundo dessaturado (−70, que é o `bgSat 0,3` do A3). Para dessaturar **só o fundo** e manter Tonho e o alvo vivos, o passe de paleta usa o ID (personagem fora da dessaturação). O letterbox (18 px) é UI.

## 5. Volume Profiles por seção

Valores de partida já gravados nos assets. Ajuste no Inspector, sempre olhando o jogo rodando.

| Profile | Uso | Exposição | Contraste | Saturação | Filtro de cor | Bloom (int./threshold/tint) | Vinheta (int./cor) |
|---|---|---|---|---|---|---|---|
| `VP_Rua` | rua, fim de tarde | 0 | 5 | 0 | `#FFF3E2` | 0,5 / 1,10 / `#FFD9A0` | 0,15 / `#1D1838` |
| `VP_Corrida` | perseguição na ladeira, hora dourada, contraluz | 0,1 | 15 | 5 | `#FFE9CC` | 0,9 / 0,95 / `#FFB45A` | 0,20 / `#241A44` |
| `VP_Roda` | roda à noite (também no Title) | −0,3 | 10 | −5 | `#E4E2FF` | 1,0 / 1,00 / `#FFC86B` | 0,30 / `#0E0B1F` |
| `VP_Morre` | o Boi cai | −0,5 | 20 | −85 | `#E0E4F0` | 0,3 / 1,20 / `#E0E4F0` | 0,45 / `#0E0B1F` |
| `VP_Levanta` | explosão de chita | 0,2 | 10 | 20 | `#FFF6DE` | 1,2 / 0,90 / `#FFF6DE` | 0,10 / `#2A0A1E` |
| `VP_Creditos` | amanhecer | 0 | 0 | −50 | `#FFE6D2` | 0,6 / 1,00 / `#FFD6B0` | 0,15 / `#1D1838` |
| `VP_Foco` | sobreposição dos Momentos de Foco | 0 | 10 | −70 | branco | 0 | 0,45 / `#0E0B1F` |

Todos têm Tonemapping None e um Color Lookup com contribuição 0 pronto para a LUT. No `VP_Morre`, a saturação −85 mata as fitas vermelhas do Boi, que **devem** ficar vivas (A1 §3.4: "uma única cor viva"). Isso só se resolve com o passe de paleta por ID (as fitas com ID FX ou uma LUT Morre que preserva `#C21E3A`/`#5C0F24`). Até lá, é provisório.

Nas cenas: `Rua` tem `Volume_Rua` (peso 1), `Volume_Corrida` (0, prioridade 5) e `Volume_Foco` (0, prioridade 10). `Roda` tem `Volume_Roda` (1), `Volume_Morre` (0, prio 5), `Volume_Levanta` (0, prio 6) e `Volume_Foco` (0, prio 10). O jogo só mexe nos pesos.

## 6. Paletas do A1 por seção

Cada seção tem duas listas de 16 cores: **ENV** (ambiente e luz) e **CHAR** (figurino, pele, breu e espelho). A pele nunca entra no ENV. Estas listas vão para os `PaletteDef` e para as LUTs.

**CHAR padrão** (Rua, Roda, Levanta): `#0E0B1F #3A1E16 #7A4A30 #B47A52 #5C0F24 #C21E3A #F0506A #8A5A00 #F2B822 #FFE58A #0E2A7A #2457D6 #6FA8FF #138A4A #E8409A #FFFFFF`

| Seção | ENV | CHAR | Luz |
|---|---|---|---|
| **Rua** (16h30) | `#0E0B1F #1D1838 #2E2A55 #4A4778 #7473A0 #A08A9A #8F7A6E #B79F86 #D9C4A3 #F1E6CC #8E4436 #C26A44 #2E7480 #1F3B32 #3F6E45 #E8A86A` | padrão | sol `#FFD9A0` da esquerda (0,9); hemisfério céu `#9A9AC8`, chão `#8F7A6E`; sombra lilás `#4A4778`; céu `#7473A0` → `#E8A86A` → `#F1E6CC` |
| **Corrida/ladeira** (hora dourada) | `#0E0B1F #241A44 #3E2C66 #6A4A82 #8A5A7A #B86A5A #C26A44 #E89A52 #F6C46E #FFE7A8 #5A3A4A #8E4436 #1F3B32 #2E5A48 #163E4E #FFF6DE` | padrão com `#6FA8FF` trocado por `#FFE7A8` | contraluz `#FFB45A` do fundo (1,0), fill `#6A4A82` (0,4), rim forte; Tonho em silhueta com borda dourada |
| **Roda** (noite) | `#0E0B1F #1D1838 #2E2A55 #3C3868 #4A4778 #5E5A8A #7473A0 #6A5A5A #8F7A6E #B79F86 #C88A4A #FFC86B #FFE2A0 #163E4E #1F3B32 #2E7480` | padrão | ~70% da tela em anil; poças de lamparina `#FFC86B` de cima; rim frio `#6FA8FF` da plateia |
| **Morre** | cinzas frios `#0E0B1F #16151E #1F1E2A #2A2936 #363544 #44434F #53525C #63626A #74737A #86858A #98979B #AAA9AC #BCBBBD #CECDCD #E0DFDD #F0EFEC` | os mesmos cinzas + **só** `#C21E3A`/`#5C0F24` (as fitas restantes) | um foco branco frio `#E0E4F0` de cima sobre o Boi; resto abaixo de L 0,35 |
| **Levanta** (chita) | `#0E0B1F #2A0A1E #5C0F24 #8E1B2C #C21E3A #F0506A #FF7A1A #F2B822 #FFE58A #138A4A #0E6B3A #2457D6 #E8409A #FFF6DE #2E2A55 #FFFFFF` | padrão | cones coloridos aditivos; chão de chita escura (`#5C0F24` com flores ouro e rosa); Boi com a luz mais forte `#FFF6DE` |
| **Créditos** (amanhecer) | `#1D1838 #2E2A55 #4A4778 #6A5A8E #8E7AAE #B48AB8 #D6A0B0 #F2B8A0 #FFD6B0 #FFF1D6 #163E4E #2E7480 #6FB3AE #1F3B32 #3F6E45 #FFFFFF` | padrão com 50% menos saturação | sol nascendo atrás da lagoa `#FFD6B0` |

**Reservadas para telegrafia** (nunca em cenário nem figurino, passam sem quantizar): sonar `#4BF0C8` (sua vez), lima `#C8FF3C` (ataque do Boi chegando), branco pleno em tela cheia por 1 frame (impacto/PERFEITO).

**Regra dos 3 planos** (A1 §2): fundo L 0,20–0,55, plateia L 0,30–0,45, chão L 0,55–0,75, personagens L 0,12–1,0 (o contraste máximo só neles).

## 7. Efeitos de tela (módulo Rendering)

- **Rewind/VHS** (`_LB_RewindK`): linhas horizontais, deslocamento de linhas, paleta mantida.
- **Whip** (A3 §5.5.3): 1/2 batida, 3 amostras deslocadas na horizontal e quantizadas na paleta, com faixas de dither. Sem motion blur.
- **Impact frame:** 1 frame em branco pleno ou invertido no acerto PERFEITO.
- Todos com intensidade dirigida pelo relógio da música, nunca por `Time.deltaTime`.

## 8. Orçamento e checagem

- A 480×270 os passes custam quase nada. O gargalo provável é o número de luzes na Roda e as sombras: 2 cascatas bastam (o asset está com 4, reduza se pesar).
- Personagens com 40 a 60 px de altura no plano médio (A3 §5.5.6). Se Tonho aparecer com 20 px, a dança não lê.
- Validação visual: prints de cada seção e de cada foco, como no protoF (`screenshots/v2/`). A Opção B permite capturar o RT de 480×270 direto.
