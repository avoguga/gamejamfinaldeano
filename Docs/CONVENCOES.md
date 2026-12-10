# Convenções

## 1. Onde as coisas ficam

- **Tudo do jogo em `Assets/_Project/`.** O sublinhado deixa a pasta no topo. Nada solto na raiz de `Assets/`, que fica para o que pacotes e plugins criam.
- Primeiro por **tipo** (Art, Audio, Prefabs...), depois por **feature/personagem/seção** (Tonho, Boi, Rua, Roda). Exemplo: `Art/Models/Personagens/Boi/SK_Boi.fbx`, `Art/Materials/Personagens/M_Boi_Saia.mat`, `Prefabs/Personagens/PF_Boi.prefab`.
- Assets de terceiros em `ThirdParty/<Fornecedor>_<Pacote>/`, sem reorganizar por dentro (facilita atualizar). Cada um com uma linha em `CREDITOS.txt` (licença CC0 ou CC-BY com crédito, uso comercial permitido).
- Arquivos-fonte pesados que não são assets do jogo (`.blend`, `.aseprite`, projeto do REAPER) podem ir para `Art/Textures/_Fontes/` (o `_` no começo) ou ficar fora do repositório. Se entrarem, vão pelo LFS.

## 2. Nomes de assets

`Prefixo_Nome_Variante`. PascalCase, sem acento, sem espaço, sem ç (o Git e alguns build targets sofrem com isso). O texto que o jogador vê pode ter acento. O nome do arquivo não.

| Tipo | Prefixo | Exemplo |
|---|---|---|
| Malha estática | `SM_` | `SM_Casa_Taipa_A` |
| Malha com rig | `SK_` | `SK_Tonho`, `SK_Boi` |
| Textura | `T_` + sufixo | `T_Chita_Escura_D` (D cor, N normal, M máscara, E emissão, R rampa) |
| LUT de paleta | `LUT_` | `LUT_Roda_Env`, `LUT_Roda_Char` |
| Material | `M_` | `M_Tonho_Tunica` |
| Shader Graph / Sub Graph | `SG_` / `SSG_` | `SG_Toon_Personagem`, `SSG_RampaToon` |
| Shader HLSL / include | `SH_` / `.hlsl` | `SH_Contorno`, `OKLab.hlsl` |
| Clip de animação | `A_` | `A_Tonho_T3_Corte` (o id do passo do A3 no nome) |
| Animator Controller | `AC_` | `AC_Povo` |
| Timeline | `TL_` | `TL_Rua_Apito`, `TL_Roda_Levanta` |
| Prefab | `PF_` | `PF_Tonho` |
| Variante de prefab | `PF_<Base>_<Variante>` | `PF_Povo_Base`, `PF_Povo_Senhora`, `PF_Boi_Morre` |
| ScriptableObject (dado) | `SO_<Tipo>_<Nome>` | `SO_Foco_Masc1`, `SO_Danca_T3_Corte`, `SO_Boi_B3_Chifrada`, `SO_Plano_S06` |
| Canal de evento | `EVT_<Modulo>_<Evento>` | `EVT_Focus_Enter` |
| Volume Profile | `VP_` | `VP_Roda`, `VP_Foco` |
| Lighting Settings | `LS_` | `LS_Rua_Tarde` |
| Render Texture | `RT_` | `RT_PixelArt_480x270` |
| Mixer | `<Projeto>_Mixer` | `LevantaBoi_Mixer` |
| Stem de música | `MUS_<Secao>_<BPM>_<Instrumento>` | `MUS_Rua_116_Zabumba`, `MUS_Roda_120_Sanfona` |
| Stinger | `STG_` | `STG_FocoOk`, `STG_ParouPorQue` |
| Efeito sonoro | `SFX_<Quem>_<Acao>_<nn>` | `SFX_Tonho_Espada_01`, `SFX_Boi_Raspada_02` |
| Sistema de partículas (prefab) | `FX_` | `FX_Confete_Acerto`, `FX_Poeira_Raspada` |
| Cena | PascalCase, sem prefixo | `Bootstrap`, `Rua`, `Roda`, `Teste_Relogio` |

Pastas: PascalCase, no singular ou plural como já estão. Não renomeie pastas da estrutura sem combinar.

## 3. Código C#

- Namespace = namespace raiz do asmdef + subpasta. `Scripts/Gameplay/Focus/FocusRunner.cs` fica em `LevantaBoi.Gameplay.Focus`.
- Um tipo público por arquivo, com o nome do arquivo igual ao do tipo. Todo `MonoBehaviour` e `ScriptableObject` sozinho no seu arquivo (senão a build quebra).
- `PascalCase` para tipos, métodos e propriedades. `camelCase` para locais e parâmetros. `_camelCase` para campos privados. Campos serializados privados com `[SerializeField] private`.
- Nomes de identificadores em inglês ou português, mas **consistentes por módulo**. Termos do folguedo ficam em português (`Folego`, `Embaixada`, `Mesura`, `Varal`), porque não têm tradução boa.
- ScriptableObjects de dado têm `[CreateAssetMenu(menuName = "LevantaBoi/<Area>/<Tipo>")]`.
- Sem `Find*`, `SendMessage`, `Invoke` ou corrotina com espera para coisa musical (ver `ARQUITETURA.md`).

## 4. Prefabs

- **Tudo o que aparece mais de uma vez é prefab.** Cenas só arranjam prefabs.
- **Prefab aninhado** para montar: `PF_Tonho` contém `PF_Chapeu_Catedral` e `PF_Espada`. Quem mexe no chapéu mexe uma vez.
- **Variante** quando é "o mesmo, com outra cara": `PF_Povo_Base` → `PF_Povo_Senhora`, `PF_Povo_Crianca`; `PF_Boi` → `PF_Boi_Morre` (materiais cinza, só as fitas vermelhas). A variante só sobrescreve o que muda.
- Overrides na cena são exceção. Se a mesma mudança aparece em duas cenas, ela vai para o prefab ou para uma variante. Antes de commitar, olhe *Overrides* no topo do Inspector e aplique ou reverta.
- A raiz do prefab fica em (0,0,0) com rotação zero e escala 1. Ajuste de escala vai na importação do modelo, não na raiz.
- Prefab de sistema (ex.: `PF_SongConductor`, `PF_AudioScheduler`) mora em `Prefabs/Sistemas/` e é instanciado só no Bootstrap.

## 5. Cenas

- `Bootstrap` é a cena 0 do Build e fica sempre carregada. `Title`, `Rua` e `Roda` são aditivas (ver `ARQUITETURA.md` §2).
- Para editar uma seção: abra o Bootstrap, arraste a seção para a Hierarchy e marque *Set Active Scene* nela. Ao salvar, salve as duas.
- Organização da Hierarchy com objetos vazios separadores, já criados nas cenas: `--- Volumes ---`, `--- Pista (Splines) ---`, `--- Cenario ---`, `--- Lanternas ---`, `--- Cameras (Cinemachine) ---`, `--- Timeline ---`. Os separadores ficam na origem, sem componentes.
- **Uma pessoa por cena por vez.** Cena é YAML e o merge funciona, mas conflito em cena é o pior tipo. Avise no canal antes de mexer numa seção. Quem precisar mexer em paralelo trabalha num prefab.
- Cenas de teste e sandbox em `Scenes/Testes/` com nome `Teste_<assunto>`. Não entram no Build.

## 6. Meta files

- *Version Control* = **Visible Meta Files** e *Asset Serialization* = **Force Text** já estão configurados.
- **Todo asset tem um `.meta`, e os dois vão juntos no mesmo commit.** O `.meta` guarda o GUID. Perdeu o `.meta`, perdeu todas as referências ao asset.
- **Mover e renomear sempre dentro do Unity** (Project window), nunca no Explorer. Se precisar mexer fora, mova o `.meta` junto.
- Pastas vazias não vão para o Git. Por isso há um `.gitkeep` nelas. O Unity ignora arquivos que começam com ponto, então o `.gitkeep` não ganha `.meta`. Quando a pasta ganhar conteúdo de verdade, o `.gitkeep` pode sair.
- Se aparecer um `.meta` órfão no `git status` (sem o arquivo), alguém esqueceu de commitar o asset. Não apague: pergunte.

## 7. Git, LFS e merge

### 7.1 LFS

- O `.gitattributes` manda para o LFS: modelos (`fbx`, `obj`, `blend`, `glb`...), imagens (`png`, `jpg`, `psd`, `aseprite`, `tga`, `exr`, `tif`...), áudio (`wav`, `ogg`, `mp3`, `aif`, `flac`), vídeo, fontes e bibliotecas nativas.
- Antes do primeiro clone em cada máquina: `git lfs install`.
- Conferir o que está no LFS: `git lfs ls-files`. Um `.png` que não aparece ali entrou como blob normal: corrija com `git lfs migrate import --include="*.png"` antes de subir.
- Binário não faz merge. Para arquivo binário que mais de uma pessoa edita (`.psd`, `.aseprite`, `.fbx` do Boi), combine quem é o dono ou use `git lfs lock <arquivo>` quando houver um remote que suporte locks.

### 7.2 Smart Merge (UnityYAMLMerge)

O `.gitattributes` marca cenas, prefabs, assets, materiais, animações, mixer e `.meta` com `merge=unityyamlmerge`. O driver é configurado por máquina (fica no `.git/config`, que não é versionado). Neste clone ele já está configurado. Em outra máquina, rode uma vez dentro do repositório (ajuste o caminho do Editor):

```bash
git config merge.unityyamlmerge.name "Unity SmartMerge (UnityYAMLMerge)"
git config merge.unityyamlmerge.driver "'C:/Program Files/Unity/Hub/Editor/6000.3.21f1/Editor/Data/Tools/UnityYAMLMerge.exe' merge -p %O %B %A %A"
git config merge.unityyamlmerge.recursive binary
```

Se o Smart Merge não conseguir resolver, ele deixa o conflito. Aí: abra a cena no Unity, refaça a mudança menor à mão, e não edite o YAML no editor de texto a menos que saiba o que é um `fileID`.

### 7.3 Commits

- Mensagem curta no imperativo, em português: `Adiciona FocusMomentDef da ladeira`, `Corrige snap da câmera no corte`.
- Um assunto por commit. Asset e `.meta` juntos. Não commite `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `.csproj` ou `.sln` (o `.gitignore` já cobre).
- Este repositório **não tem remote**. Quando o time decidir onde hospedar, alguém cria o remote e faz o primeiro push. Não use `--force` em branch compartilhado.
