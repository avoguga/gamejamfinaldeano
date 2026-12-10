# Iluminação

A iluminação deste jogo é **direção de arte, não simulação**. O A1 manda: luz colorida por seção com hierarquia (key, hemisfério, rim), cel de 3 faixas nos personagens, sombras em lilás e não em marrom, e a paleta quantizada no fim. Quase tudo é realtime e simples.

## 1. Baked ou realtime?

| Situação | Escolha | Por quê |
|---|---|---|
| Sol/lua (luz principal) | **Realtime**, sombra dura | o toon lê a luz principal para a rampa de 3 degraus; a pista é gerada ao longo de spline e o cenário é reciclado (pool), então lightmap não acompanha |
| Ambiente | **Trilight** (céu, horizonte, chão), sem skybox | já configurado em cada cena; é o "GI falso" do A2 §2.4 |
| Lanternas e lâmpadas da Roda | **Realtime** (Forward+) para as 2 a 4 que tocam os personagens + **poças falsas** (Decal) para o resto | ver §4 |
| Cenário fixo da Roda (palco, casas em volta) | **Baked opcional** (lightmap de baixa resolução) | a Roda é um lugar fixo; um lightmap de 8 texels/unidade dá oclusão e cor rebatida baratas. Só se o visual pedir |
| Rua | **Sem lightmap** | o cenário é instanciado ao longo da spline em runtime |

Os `LightingSettings` já existem em `Settings/Lighting/` e estão ligados às cenas:
- `LS_Rua_Tarde` e `LS_Roda_Noite`: Baked GI ligado (para quando alguém fizer bake), Realtime GI desligado, Progressive **GPU**, mixed = Subtractive, 8 texels/unidade, não-direcional. **Nada está assado**: o bake é manual (*Window > Rendering > Lighting > Generate Lighting*) e só vale para objetos marcados *Contribute GI*.
- `LS_Title`: sem GI.

Com pouca RAM, faça bake com o Editor sozinho aberto, e só da cena que precisa. O resultado (`LightingData.asset`, `Lightmap-*.exr`) vai pelo LFS.

## 2. Light probes

- Só fazem sentido se houver bake. Nesse caso, um **Light Probe Group** cobrindo o chão da Roda (grade de ~2 m, duas alturas: pé e chapéu) leva a cor rebatida para Tonho, o Boi e o povo.
- Na Rua, sem bake, sem probes: o hemisfério Trilight faz o papel.
- Personagens: *Light Probes = Blend Probes* quando houver probes; *Off* caso contrário. Reflection probes não são necessários (não há superfície espelhada além do espelho do chapéu, que é emissivo).

## 3. Luz por seção

Valores de partida já nas cenas (luz direcional, ambiente e névoa). Fonte: A1 §3.

| Seção | Cena | Luz principal | Ambiente (céu / horizonte / chão) | Névoa | Rim (global `_LB_RimColor`) |
|---|---|---|---|---|---|
| Rua (16h30) | Rua | `Sol_Tarde` `#FFD9A0`, 1,1, baixo, vindo da esquerda | `#9A9AC8` / `#B79F86` / `#8F7A6E` | `#D9C4A3`, linear 40–140 | sem rim forte |
| Corrida/ladeira (hora dourada) | Rua | contraluz `#FFB45A`, 1,0, do fundo da tela (gire o sol por Timeline na transição) | fill frio `#6A4A82` | `#F6C46E` | **forte**, `#FFE7A8` (borda dourada na silhueta) |
| Roda (noite) | Roda | `Lua_Rim` `#6FA8FF`, 0,25 (é o rim frio da plateia) + key quente das lâmpadas `#FFC86B` de cima | `#1D1838` / `#2E2A55` / `#3C3868` | `#1D1838`, linear 25–90 | `#6FA8FF` |
| Morre | Roda | um spot branco frio `#E0E4F0` de cima sobre o Boi caído; o resto apaga | ambiente cai (L < 0,35) | escura | desligado |
| Levanta | Roda | cones coloridos (ver §5) + a luz mais forte no Boi `#FFF6DE` | sobe junto | — | branco |
| Créditos (amanhecer) | Roda ou Title | sol nascendo `#FFD6B0` atrás da lagoa | anil → lilás → pêssego | — | suave |

Regras:
- **Sombras em lilás** (`#4A4778` de dia): vem do ambiente frio + paleta. Nunca escureça a sombra com preto ou marrom.
- **Hierarquia:** key colorida 0,8–1,0; hemisfério 0,35–0,5; rim só nos personagens.
- Use **Rendering Layers** (`Cenario`, `Personagem`, ver `RENDER_POSTPROCESSING.md` §4.1) para que luzes de destaque dos personagens não lavem o cenário, e vice-versa.
- A troca de luz entre seções na mesma cena (Rua → Corrida, Roda → Morre → Levanta) é animada por **Timeline** (trilhas de cor e intensidade), com o tempo da Timeline em batidas (ver `ANIMACAO_CINEMA.md`). A mudança forte cai no tempo 1 do compasso.

## 4. Lanternas e lâmpadas (Roda)

O A1 pede **poças de lamparina** no chão da roda: chão claro (`#8F7A6E`/`#B79F86`) só dentro do raio e anil (`#3C3868`) fora.

- **Poça falsa:** um URP Decal Projector por lanterna, com textura de disco em 2 ou 3 degraus (sem gradiente suave) e cor `#FFC86B`. Fica exata na paleta, não custa luz e não cintila. Prefab `PF_Lanterna` = modelo + emissivo (bloom) + decal.
- **Luz real só onde há personagem:** 2 a 4 point lights `#FFC86B` (alcance 4–6 m, sem sombra) nas lanternas perto do centro. O Forward+ aguenta mais, mas cada luz a mais suja o toon com meio-tom.
- **Bandeirolas com lâmpadas:** emissivo nas lâmpadas e uma única direcional/spot fraca de cima, centrada entre Tonho e o Boi. O A1 §6.9 pede esse **foco permanente** em toda seção de roda, com queda de 1 degrau de rampa.
- Lanternas balançam no vento no contratempo (código simples, ou animação com tempo na batida).

## 5. O cone de luz do Levanta

O momento em que o Boi se levanta é a imagem-assinatura do final.

- **Luz:** um Spot Light `#FFF6DE` de cima sobre o Boi, ângulo fechado, intensidade alta, sombra dura ligada só neste spot.
- **Cone visível:** um mesh de cone (aberto, sem tampa) com material Unlit aditivo, transparente, cor `#FFF6DE` em 2 faixas de dither ancoradas no texel. Nada de volumetria de verdade: na baixa resolução o cone em dither lê melhor e entra na paleta.
- **Coreografia** (Timeline, em batidas): no compasso do Levanta o `Volume_Levanta` sobe de 0 a 1 e o `Volume_Morre` desce; o cone acende num corte no tempo 1; os cones coloridos da festa entram um por batida (encarnado, ouro, azul-rei, verde, rosa); o wipe de paleta Morre → Levanta dura 1 batida.
- **Chão de chita escura** para os dançarinos não sumirem sob tanta luz (A1 §3.5).
- Prefab `PF_Cone_Levanta` (Spot + mesh do cone) em `Prefabs/VFX/`.

## 6. Checklist rápido

- [ ] Uma luz direcional por seção, sombra dura, 2 cascatas.
- [ ] Ambiente Trilight com as cores da tabela; sem skybox (a câmera limpa com `#0E0B1F` e o céu é um gradiente/mesh no cenário).
- [ ] Névoa linear da seção ligada.
- [ ] Rim global da seção definido.
- [ ] Lanternas: decal + no máximo 4 luzes reais.
- [ ] Bake só na Roda, só se o visual pedir.
