# Importação de assets do protoF (pipeline unity-assets)

Reaproveitamento do protótipo HTML (`AbreARoda/protoF`): modelos, dados, paletas e texturas. Tudo é gerado por script, então é só rodar de novo quando o protoF mudar.

## 1. Fluxo

| passo | ferramenta | saída |
|---|---|---|
| 1. Modelos → .glb cru | `protoF/tools/unity_export/export_models.js` (Chrome headless, `chrome.lock`, 800x450) | `Tools~/export/raw/*.glb` + `manifest.json` |
| 2. Refino PSX | `Tools~/blender/refine.py` (Blender 5.1 em background) | `Assets/_Project/Art/Models/{Characters,Props,Env}/*.glb`, `Docs/previews/*.png`, `Tools~/export/refine_report.json` |
| 3. Dados → JSON | `protoF/tools/unity_export/export_data.js` | `Assets/_Project/Data/Import/*.json` |
| 4. Paletas → LUT | `Tools~/palettes/make_luts.py` (lê `palettes.json`) | `Assets/_Project/Art/Textures/LUT/{LUT,PAL,CLUT}_<seção>.png` |
| 5. Texturas PSX | `Tools~/aseprite/psx_textures.lua` (Aseprite batch) | `Assets/_Project/Art/Textures/PSX/T_*.png` |

Comandos:
```
node protoF/tools/unity_export/export_models.js [filtro]
"C:\Program Files\Blender Foundation\Blender 5.1\blender.exe" --background --factory-startup --python Tools~/blender/refine.py -- [filtro]
node protoF/tools/unity_export/export_data.js
python Tools~/palettes/make_luts.py
"C:\Program Files (x86)\Steam\steamapps\common\Aseprite\Aseprite.exe" -b --script-param out=Assets/_Project/Art/Textures/PSX --script Tools~/aseprite/psx_textures.lua
```

## 2. Convenções dos modelos

- **1 u = 1 m, Y para cima.** O personagem olha para **+Z**. O Boi olha para **+X**, como no protoF.
- **Pose de repouso:** todos os pivôs com rotação 0. A pose do protoF é aplicada por cima (`dance.json` → `apply`).
- **Hierarquia rígida, sem skinning.** Cada pivô do rig é um nó com nome. As malhas são filhas: `<pivô>_m<i>`.
  - Personagem (rig de 14 pivôs): `body > hips > {thighL > shinL > footL, thighR > ..., chest > {head > hatPivot > hat, uArmL > fArmL > handL, uArmR > fArmR > handR > itemPivot > item}}`. Também `skirt` e `headMesh`.
  - Boi: `rig > {skirtG, body > {neck > neck2 > head > {jaw, eyeL/R > lidL/R, hornL/R, earL/R, star}, tail, knot_00..23, ribbon_00..23}, dancer_thL > dancer_shL > dancer_ftL, ...}`.
  - Povo: `body`, `armL`/`armR` (pivô no ombro, para a palma), `hat_palha`, `hat_bone`, `hat_lenco` (mostrar 0 ou 1).
- **Fitas:** a malha verlet não é exportada. Ficam os nós `ribbon_NN` (âncoras) com `extras.ribbon = { len, width, colors[nós], stiff, dir }`. O sistema de fitas da Unity cria as tiras a partir deles.
- **Materiais:** nome `M_<tinta>_<textura>[_unlit]`. A tinta é o id de contorno/paleta do protoF (`palettes.json` → `INK`).
- **TEXCOORD_1** (`uv1` na Unity) = `(tinta/255, papel/255)`:
  - cenário: papel = índice de cor `ENV.R`. As cores de vértice já vêm assadas com a paleta indicada em `extras.palette`.
  - povo: papel = pano (0 pele, 1 roupa, 2 cabelo, 3 calça, 4 detalhe), para tingir por instância.
- **Rosto:** atlas de 4 expressões lado a lado. `KHR_texture_transform` com escala U 0,25; o offset U troca a expressão.
- **Texturas:** nearest, sem mipmap. Chapéu-catedral e franjas com alpha-cut (`MASK`).
- Orçamento PSX (REV_ARTE c0): Tonho ≤ 780, Mateus ≤ 680, elenco ≤ 560, Boi ≤ 1100, povo ≤ 200 (com 3 chapéus opcionais), props ≤ 400. O valor real de cada asset está no `refine_report.json`.

## 3. Dados (JSON)

O formato segue o `DataImporter` do unity-setup: **objetos crus do protoF, sem envelope**. Cada arquivo tem também as chaves `_source` e `_exported`, que os loaders ignoram. Tempo sempre em **sb** (compasso 2/4).
Prioridade de leitura: `Data/Import` (unity-assets) > `Audio/song.json` (audio) > `Data/Gerado` (unity-setup).
`tl`, `focus`, `clips`, `fight` e `song` já vêm do `Data/Gerado` e do `Audio`. O pipeline de assets **não** os duplica.

| arquivo (`Data/Import/`) | conteúdo | uso |
|---|---|---|
| `palettes.json` | `{ alias, pals: { id: { env[], char[], sky, key, hemi, rim, fog, crowd, ramp?, unlit? } } }` (forma do `PaletteSetSO`), mais `master` (paleta C), `FITAS`, `FITAS12`, `INK`, `envRoles` (`ENV.R`) e `envClip` (`ENV.PALS`) | `PaletteSetSO`, LUTs |
| `camera.json` | poses chase (close/default/wide), `DUEL_PTS`, `TON_H`, molas, kick de FOV | rig de câmera |
| `dance.json` | `POSES`, `MOVES`, `ALIAS`, `BOI_MODES`, `poseKeys`, `neutral`, `legKeys`, easings, `apply` (como cada chave vira rotação de pivô, IK de joelho, squash, step 12 fps) | `PoseDef`, `DanceMoveDef` |
| `chart_compiled.json` | `GM.chart` compilado no boot (cps, forks, obst, fitas, setPieces). Pode vir parcial se o protoF só compilar ao iniciar | testes de validação |
| `clips_resolved.json` | `CLIPS` com as chaves `lv` resolvidas para `b` absoluto (`LV`) | referência |

**Atenção, Euler:** as rotações em `dance.json` estão em radianos, ordem XYZ do three.js (destro). Converter para o espaço canhoto da Unity do mesmo jeito que o glTFast converte os nós: espelhar X, ou seja, (x, y, z) → (x, −y, −z).

## 4. LUTs

- `LUT_<seção>.png` (1024x64, linear, point): é a LUT de índice do protoF. As linhas 0 a 31 são do cenário e as 32 a 63 dos personagens. R = i1, G = i2, B = t. Usar com `PAL_<seção>.png` (48x1).
- `CLUT_<seção>.png` (1024x32, sRGB): faixa de cor pronta (cor mais próxima da paleta do cenário). Serve direto no **Color Lookup** do URP (REV_ARTE b5, contribuição 0,7).
- Importação: sem mipmap, `FilterMode.Point`, sem compressão. LUT e PAL em sRGB off.

## 5. Import no Unity

- `Scripts/Editor/Import/ArtImportPostprocessor.cs`: aplica as opções de import. `Art/Textures/PSX` fica point, sem mips, sem compressão, repeat. `Art/Textures/LUT` fica linear, point e clamp; `CLUT_` usa bilinear; `PAL_` é readable.
- `Scripts/Editor/Import/ArtImportCheck.cs`: menu **LevantaBoi > Arte > Verificar modelos importados**, ou em batch `-executeMethod LevantaBoi.EditorTools.ArtImportCheck.Run`. Carrega cada `.glb` via glTFast e confere tris, materiais, uv2 (ink/role) e os pivôs do rig. Grava `Tools~/export/unity_import_report.json`. Última execução (11/12): 55/55 ok.
- Elenco skinned (modelador): os nomes listados em `Tools~/blender/cast/OWNED.txt` (um por linha, `#` comenta) saem do `Tools~/blender/cast/build_cast.py` e o `refine.py` os pula. O ArtImportCheck soma os tris de `MeshFilter` e de `SkinnedMeshRenderer` e confere os mesmos nomes de nó do rig (os ossos são Transforms com nome).
- Env e povo são só vertex colour. Para o glTF manter o `TEXCOORD_1` (ink, role), eles levam um `TEXCOORD_0` zerado e uma textura branca 4x4 multiplicada no material (o exportador do Blender descarta UVs de materiais sem textura).
- Variantes do povo (`povo_leque`, `povo_crianca`, `povo_idoso`, `povo_vaqueiro`): ver 5.1.
- `povo_lod1.glb`: figura de fundo (REV_ARTE c4) com os mesmos pivôs `armL`/`armR` e os 3 chapéus opcionais `hat_*` (cerca de 10 tris cada; mostrar 0 ou 1).

### 5.1 Variantes do povo (roda)

Feitas do zero no Blender (`Tools~/blender/crowd_variants.py`, CC0), com o mesmo contrato do `povo.glb` (ActorRig `Kind.Povo`): nós `body`, `armL` e `armR` (pivô no ombro, para a palma) e chapéus opcionais `hat_*` (mostrar 0 ou 1), material `M_crowd_vc`, `uv1` = (tinta 12, papel). O ArtImportCheck agora exige `body/armL/armR` e no máximo 200 tris em `povo*`.
Papel 5 = **cor fixa**: o `VaryCrowd` só recolore os papéis 0 a 4, então palha, couro, bengala, cabelo branco, olhos e sapatos ficam com a cor assada.

| arquivo | quem | tris (total / máx. visível) | chapéus |
|---|---|---|---|
| `povo_leque` | mulher de saia longa, coque, leque aberto na mão direita (gomos alternados entre o papel 4 e creme fixo) | 182 / 174 | `hat_lenco` (lenço, papel 4), `hat_flor` (flor no coque, papel 4) |
| `povo_crianca` | criança de 1,0 u, cabeça grande, short | 198 / 178 | `hat_bone` (boné, papel 4), `hat_palha` (palha fixa) |
| `povo_idoso` | idoso curvado, careca com cabelo e bigode brancos, bengala no chão à direita (filha de `body`) | 196 / 196 | `hat_palha` (palha fixa, aba larga) |
| `povo_vaqueiro` | vaqueiro de gibão de couro (fixo), lenço no pescoço (papel 4), botas | 183 / 183 | `hat_couro` (chapéu de couro de meia-lua com estrela dourada) |

Prévias: `Docs/previews/povo_<variante>.png` e a fila `Docs/previews/povo_variantes.png` (em cima com as cores assadas, embaixo com papéis sorteados como no `VaryCrowd`). Sem LOD1 por enquanto: no fundo, use o `povo_lod1`.

## 6. Passes REV_ARTE no Blender (`Tools~/blender/redesign.py`)

Rodam dentro do `refine.py`. Nenhum nó do rig é renomeado: os passes só **acrescentam** nós filhos ou movem pivôs.

| asset | o que muda | nós novos |
|---|---|---|
| todo o elenco | alpargata (c0): só um fallback, o protoF já cria os pés (actors.js:66 corrigido) | `footL_mesh`, `footR_mesh` (filhos de `footL/R`) |
| todo o elenco | fitas em repouso, tira de 3 segmentos com vertex colour e dupla face | `ribbon_NN_strip` (filho de `ribbon_NN`, extras `staticStrip`). A Unity pode escondê-las e usar fitas verlet a partir de `ribbon_NN` |
| chapéu catedral (Tonho) | espessura real: paredes douradas seguindo o recorte das empenas entre os quads frente e trás | `hat_rim` (filho de `hat`); as tiras laterais antigas saem |
| Tonho | calça anil (`M_breu_calca`, T_Calca) | (nenhum) |
| Biluca (c2) | espada longa (a do Tonho, lâmina ×1,4) no lugar do pandeiro | `item_espada_*` (filhos de `item`) |
| Kel (c2) | lira dourada em U de 0,3 u | `item` (novo, sob `itemPivot`), `item_lira`, `item_lira_cordas` |
| Dedé (c2) | estrela de 5 pontas de 0,5 u na vara, espelho no centro | `item_star`, `item_star_mirror` |
| Boi (mãos do miolo) | punho segurando o aro da armação na frente, para closes: palma e polegar por dentro, bloco de 4 dedos por cima do aro e descendo por fora, unhas nas pontas (sulcos e unhas na textura 8x8 `T_MaoMiolo`, `M_pele_miolo`). 42 tris por mão | `dancer_handL`, `dancer_handR` (filhos de `skirtG`) |
| Boi (c3) | `jaw` com pivô na dobradiça (traseira de cima da mandíbula); `lidL/R` com pivô no centro do olho; saia erguida para mostrar 0,3 u das pernas do brincante; alpargata escura; corpo de veludo arredondado (Catmull-Clark + 230 tris); nós `knot_NN` com 6 tris | (nenhum) |

Orçamentos finais: Tonho 722, Mateus 680, Zefa 485 (coroa de rainha, REV_ARTE a.5: só o Tonho tem silhueta de catedral; a coroa não é dizimada), Biluca 570, Kel 538, Dedé 505, masc1/2 540, Boi 1074 (com as mãos), povo 196 (LOD1 117 com os 3 chapéus).
O Mateus já vem do protoF com o cone torto 12°.

## 7. Peças de cenário para o WorldBuilder (pedido do cenario)

Convenção: pivô no centro da base da fachada, frente em +Z, fundo em -Z, y=0 no chão. Unlit, vertex colour assado com a paleta indicada.
- `TEXCOORD_0`: UV de padrão em unidades de tile (o `aPuv` do env.js).
- `TEXCOORD_1`: (envCor/255, papel ENV.R/255).
- `TEXCOORD_2`: x = sombra/AO (0,5 neutro), y = id do padrão/255 (0 liso; 1 paralelepípedo, 2 pedra portuguesa, 3 telha, 4 laje, 5 terra).

| peça | o que é | tris |
|---|---|---|
| `env_coqueiro` (v4) | frondas com 2 faces (cópia invertida a 3 mm), papel leaf/leafS alternado por fronda, trunk/base por anel (6 anéis), canteiro de pedra r 0,5–0,62 h 0,2 com aro interno, tufo de capim e chão | 168 |
| `env_vela` | vela de 0,35 u, 6 lados (papéis trim/trimS = cal) + pavio; chama no nó filho `chama` (papel lantern) | 40 |
| `env_lanterna_papel` | lanterna de papel de 6 lados, 0,24 × 0,34 u, papel lantern, aros wood, arame string | 62 |
| `env_casa_esquina` | esquina chanfrada de 5,5 × 5,0 u: porta no chanfro, platibanda em volta, laje atrás | 225 |
| `env_casa_azulejo` | meia-morada de 4,6 u com painel de azulejo na platibanda (xadrez shutA/trim) e faixa no barrado | 180 |
| `env_sobrado3` | sobrado de 6,2 × 5,2 u com 3 sacadas | 340 |

Texturas de chão em `Art/Textures/Env/T_Pat_*.png`: 64x64, só luminância (a paleta tinge), tileáveis. A lista e os tamanhos de tile estão em `patterns.json`. Gerador: `Tools~/textures/env_patterns.py` (port do `patTex`). Import (`ArtImportPostprocessor`): linear, point, repeat, sem mips.

### 7.1 Texturas de fachada (item 5)

`Art/Textures/Env/T_Pat_{porta,veneziana}.png` têm 64x128; `T_Pat_{janela,azulejo}.png` têm 64x64. Tons de cinza, tingidos pela paleta, como as de chão.
Ids em `TEXCOORD_2.y*255`: 6 porta (folha com 1,6 u ou mais de altura), 7 veneziana (folha de janela ou sacada), 8 janela (vidro e bandeira), 9 azulejo (painel da platibanda e faixa do barrado de `env_casa_azulejo`; cada peça ocupa 0..0,5 da textura, que tem 2x2 azulejos).
Para os ids 6 a 9, `TEXCOORD_0` vai de 0..1 por folha, vidro ou peça (u na horizontal da fachada, v de baixo para cima).
Variação por casa: deslocamento de ±0,03 no canal de sombra (`TEXCOORD_2.x`). Sobrevive à recoloração por clipe.
**Atenção ao V no glTFast:** como no uv1 dos personagens, o y de TODOS os canais UV chega como 1−y na Unity. Desfaça isso no shader: id = round((1−uv2.y)*255), papel = round((1−uv1.y)*255), e amostre as fachadas com (u, 1−v) para a porta ficar de pé.

### 7.2 Lote festa / título / Levanta (11/12)

Mesmas convenções da seção 7 (pivô na base, frente +Z, unlit, vertex colour assado, uv0/uv1/uv2 como acima; V invertido pelo glTFast). Gerados pelo `inpage.js` do protoF (passo 1) e refinados no `refine.py`. Sockets são nós vazios no .glb.

| peça | paleta | o que é | tris | sockets / nós |
|---|---|---|---|---|
| `env_casa_esquina_esq` | (fachada, seed 24) | `env_casa_esquina` espelhada em X (winding corrigido), para o outro lado da rua: chanfro à esquerda | 225 | |
| `env_estandarte` | boi | estandarte do folguedo: mastro de 2,9 u, travessa com 3 ponteiras, bandeira 1,0 × 1,4 u com ponta, borda, estrela (frente e verso), franja de 14 triângulos e 2 fitas. Bandeira dupla face, 6 cm à frente do mastro (passe `estandarte_front` no `redesign.py`; no protoF o mastro cortava a estrela) | 162 | `topo` (0; 2,9; 0), `pega` (0; 1,0; 0) para a mão |
| `env_fogos_estouro` | festa | estouro: 18 raios em cartões cruzados + clarão central, raio ~1,0–1,4 u. Escalar/girar por instância | 80 | |
| `env_fogos_chuveiro` | festa | chorão: 10 arcos caindo (tiras de 2 faces), dourado | 200 | |
| `env_serpentinas` | festa | 3 serpentinas de papel (~1,3 u, caindo, 2 faces), cores flag, flag+2, flag+4 | 336 | malhas `serpentina_1`, `serpentina_2` |
| `env_bandeirinhas_seg3` / `_seg6` | festa | segmento modular de bandeirinhas ao longo de +X, 3 u (8 bandeiras, flecha 0,3) e 6 u (16, flecha 0,6). Encadear socket_b → socket_a | 80 / 96 | `socket_a` (0,0,0), `socket_b` (3 ou 6, 0, 0) |
| `env_roda_velas` | levanta | anel de 16 velas (r 2,4 u, alturas 0,26–0,46) para o Morre/Levanta; chamas numa malha separada para piscar/acender | 576 | nó `chama`; `candle_00`..`candle_15` na ponta de cada pavio (luz/partícula) |
| `env_vagalumes_fita` | levanta | fita-vaga-lume: hélice subindo 5,5 u, larga no meio, 2 faces. `uv0.x` vai de 0 a 1 ao longo da fita: rolar no shader para a luz subir | 192 | |
| `env_igreja_hero` | boi | igreja herói do título: pilastras, 3 portas + degraus, 3 sacadas do coro, óculo, frontão com volutas e pinhas, torres com aberturas, cruzes. Acima da meta de ~600 | 688 | |
| `env_largo_titulo` | boi | cenário do título ao entardecer: chão em disco (pedra portuguesa no uv), cruzeiro, bancos, 2 postes com lanterna, bandeirinhas; a igreja herói 12 u atrás e 2 coqueiros em malhas separadas | 1610 | malhas `igreja`, `coqueiros`; `camera_titulo` (0; 1,7; 14), `logo` (0; 9; −6), `spawn_tonho` (0; 0; 5) |

Prévias: `Docs/previews/<nome>.png` (4 vistas orto). Closes em perspectiva: `Docs/previews/closeup_{boi_maos,roda_velas,largo_titulo,igreja_hero,estandarte}.png`, gerados por `Tools~/blender/closeups.py` (só renderiza, não exporta).

## 8. Teclas 3D e obstáculos da corrida (ARTISTA 3D, 12/12)

Gerados do zero por código (CC0) em `Tools~/blender/props/` (`pk.py` é o kit de faces; `sheet.py` monta as prévias):
```
blender --background --factory-startup --python Tools~/blender/props/teclas.py -- <pasta_celulas>
blender --background --factory-startup --python Tools~/blender/props/obstaculos.py -- <pasta_celulas>
python Tools~/blender/props/sheet.py <pasta_celulas> Docs/previews/teclas.png espaco,esquerda,direita,cima,baixo,esc,r,enter a_rest,b_now,c_side,d_top,e_small
```

### 8.1 Teclas (`Art/Models/UI/tecla_<id>.glb`, para o cinemático dos momentos de ESPAÇO)

Ids: `espaco` (cap de 3,6 u, "ESPAÇO"), `esquerda`/`direita`/`cima`/`baixo` (1,0 u, setas), `esc` (1,5 u), `r` (1,0 u), `enter` (2,25 u). Profundidade 1,0 u, altura 0,69 u, 176 tris.
- Nós: `tecla_<id>` (pivô no centro da base, frente +Z, rótulo lido de +Z para baixo) > `base` (chapa de tinta e haste, estática), `cap` (tampa) > `rim` (aro dourado do AGORA: começa desligado) e `contorno` (casco invertido de tinta, precisa de cull back).
- Apertar: `cap` desce 0,147 u (35% dos 0,42 u do cap), de y 0,27 para 0,123. Clipe glTF `press` (0,25 s, linear): 0 ms → 40 ms desce → fica até 120 ms → 200 ms sobe com +0,015 → 250 ms repouso.
- 1 material por tecla, `M_tecla_<id>_unlit` (KHR_materials_unlit), com textura pequena em point (rótulo em fonte 5x7 a 2x, letras altas 2x3 em ESC/ENTER e 3x3 no R) e uma fileira de amostras (rampa creme, rampa tinta, rampa ouro). O sombreado já vem assado por face.
- Prévia: `Docs/previews/teclas.png` (repouso, AGORA, lado, topo e escala 480x270 com 1 u = 22 px).

### 8.2 Obstáculos (`Art/Models/Props/`)

Mesmo quadro do `WorldBuilder.ObstaclesKit`: X atravessa a rua, a câmera de perseguição olha a face Blender +Y (glTF/Unity −Z). Lit (PSX Lit pelo `SpawnProp`), só cor de vértice (`COLOR_0` linear), 1 material.
| peça | o que é | medidas | tris |
|---|---|---|---|
| `prop_platibanda` (novo, entra no kit como `platibanda`) | mureta colonial de terraço: socle escuro, parede azul colonial com almofadas e losangos de cal, pilastras de cal, cornija de cal, **coroamento LIMA** (a cor do pulo, igual à corda do varal baixo), bandeirinhas na cornija, 2 vasos de barro com planta; pinhas de barro e ouro só nas pontas | 8,36 × 0,52 × 1,34 u (nas raias, `|x|` ≤ 3,8, no máximo 1,02 u) | 282 |
| `prop_banco` | banco de madeira com pano de chita da festa (barra em zigue-zague e flores), **travessa de cima LIMA** | 1,64 × 0,52 × 0,92 u | 130 |
| `prop_cesto` | cesto de palha com frutas (laranjas, abacaxi, bananas, pitangas), alça | 0,77 × 0,71 × 0,80 u | 346 |
A platibanda antes era procedural. Agora o `WorldBuilder` usa o .glb quando o kit tem a peça; sem ele, cai no procedural antigo. A profundidade ao longo da rua continua ≤ 1,2 u.
