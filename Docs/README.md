# LEVANTA, BOI! (projeto Unity)

Runner de ritmo em 3D pixel-art que vira um duelo de dança contra o Boi-bumbá. Tonho, um jovem Guerreiro alagoano, dança pelas ruas de Maceió numa corrida cinematográfica (no espírito de Sayonara Wild Hearts) e depois enfrenta o Boi na roda, em ritmo (Hi-Fi Rush / Dead as Disco). No caminho há momentos de foco em câmera lenta, com checkpoint. A música segue o jogador.

Este repositório é o **esqueleto** do projeto: pastas, assemblies, settings de render, áudio, input, cenas vazias e documentação. **Não tem código de gameplay ainda.** O protótipo jogável de referência é o HTML em `AbreARoda/protoF/`, e o design está em `AbreARoda/ideias/v2/` (PLANO_V2, A1, A2, A3, B1, B2, M1, M2).

## Versão e pacotes

| Item | Valor |
|---|---|
| Editor | **Unity 6000.3.21f1** (Unity 6.3 LTS) |
| Render | URP 17.3.0, espaço de cor **Linear** |
| Pacotes adicionados | Input System 1.20.0, Cinemachine 3.1.2, Splines 2.9.0, Timeline 1.8.12, Shader Graph 17.3.0, Test Framework 1.6.0, uGUI 2.0 (com TextMeshPro) |
| Removidos do template | Visual Scripting, Unity Version Control (collab-proxy), Multiplayer Center, AI Navigation |
| Fora por decisão | Addressables (ver `ADDRESSABLES.md`), VFX Graph (ver `PARTICULAS_VFX.md`), FMOD/Wwise (ver `AUDIO.md`) |

**Por que Cinemachine 3.1.2 e não 3.1.8:** o Editor em batchmode não baixa pacotes do registry sem login no Hub. A 3.1.2 já estava no cache local da máquina e resolve offline. Para atualizar: abrir pelo Unity Hub logado, Package Manager, Cinemachine, Update (ou trocar a versão em `Packages/manifest.json`). A API é a mesma (namespace `Unity.Cinemachine`).

## Como abrir

1. Instale o **Git LFS** antes de clonar (`git lfs install` uma vez por máquina). Sem ele, as texturas e os áudios chegam como arquivos-ponteiro de 130 bytes.
2. Pelo Unity Hub: *Add project from disk* e escolha esta pasta. Use o Editor **6000.3.21f1**. Outro patch do 6.3 funciona, mas não faça upgrade de versão sem combinar com o time.
3. Pela linha de comando: `unity open "<caminho>/LevantaBoi-Unity"`.
4. Abra `Assets/_Project/Scenes/Bootstrap.unity`. Para trabalhar numa seção, arraste `Scenes/Secoes/Rua.unity` ou `Roda.unity` para a Hierarchy (carregamento aditivo) e marque a seção como cena ativa (botão direito, *Set Active Scene*), para a iluminação dela valer.
5. A primeira importação gera a pasta `Library/` (alguns minutos). Ela nunca vai para o Git.

**Pouca RAM:** feche o Editor quando não estiver usando e prefira batchmode para tarefas automáticas (`unity run <projeto> -- -executeMethod ...`).

## Mapa do repositório

```
LevantaBoi-Unity/
  Assets/_Project/        tudo do jogo (nada solto em Assets/)
    Art/                  Models, Textures, Materials, Shaders, Animations, VFX, Fonts, UI
    Audio/                Music/Stems/<secao>, Music/Stingers, SFX/<quem>, Mixers
    Prefabs/              Personagens, Cenario, Props, VFX, Camera, UI, Sistemas
    Scenes/               Bootstrap, Title, Secoes/(Rua, Roda), Testes/
    ScriptableObjects/    dados: Musica, Foco, Danca, Briga, Cinema, Arte, Eventos
    Scripts/              um asmdef por módulo: Core, Rhythm, Gameplay, Camera, Fight, UI, Rendering, Editor, Tests
    Settings/             URP, Volumes, Input, Lighting, RenderTextures
    Timelines/            uma Timeline por plano-sequência
    ThirdParty/           assets de terceiros (com licença em CREDITOS)
  Packages/               manifest.json e lock
  ProjectSettings/
  Docs/                   esta documentação
```

## Documentos

| Arquivo | Assunto |
|---|---|
| `ARQUITETURA.md` | módulos e asmdefs, canais de evento em ScriptableObject, núcleo rítmico pelo relógio de áudio (`sb`/`tb`), checkpoint e rewind |
| `CONVENCOES.md` | nomes, prefabs e variantes, cenas, meta files, LFS e merge de YAML |
| `DADOS_SCRIPTABLEOBJECTS.md` | os ScriptableObjects do jogo e como o designer edita |
| `ADDRESSABLES.md` | por que não agora, e quando ligar |
| `RENDER_POSTPROCESSING.md` | URP para 3D pixel-art: baixa resolução, câmera estável, contorno, paleta OKLab, Volumes por seção |
| `ILUMINACAO.md` | baked x realtime, probes, luz por seção, lanternas, o cone do Levanta |
| `PARTICULAS_VFX.md` | Shuriken x VFX Graph, lista de efeitos, partículas presas ao pixel |
| `ANIMACAO_CINEMA.md` | Timeline + Cinemachine, animação travada na batida, trilhos em Splines |
| `AUDIO.md` | Mixer, snapshots, agendamento por `dspTime`, stems, nativo x FMOD |
| `ROADMAP.md` | ordem de portar o protótipo HTML |
| `setup/LevantaBoiProjectSetup.cs.txt` | o script de Editor de uso único que criou cenas, Volumes, mixer etc. (já removido do projeto; guardado como referência) |

## Passos manuais pendentes

- Atualizar o Cinemachine para 3.1.8 pelo Hub logado (opcional).
- AudioMixer: expor os parâmetros e acertar os volumes dos snapshots (`AUDIO.md`, seção "Passo manual").
- Nomear as Rendering Layers (Cenario, Personagem, FX, Povo) em *Project Settings > Tags and Layers* (`RENDER_POSTPROCESSING.md`).
- Se for publicar: criar um remote. Este repositório **não tem remote** de propósito.

## Build Windows da fatia (para jogar)

- Gerar: menu **LevantaBoi > Build Windows da Fatia** ou em batch `Unity.exe -batchmode -quit -projectPath <projeto> -executeMethod LevantaBoi.EditorTools.BuildFatia.Windows`. Sai em `Builds/Windows/LEVANTA_BOI.exe` (pasta fora do Git).
- Controles: setas/A-D dirigem, **Espaço** (ou J/F) é o botão único, **Esc** pausa (CONTINUAR, RECOMEÇAR TRECHO, OPÇÕES, SAIR PARA O TÍTULO). No título: ↑ ↓ escolhem, Espaço confirma. Opções: modo brincante, atraso do áudio (← → de 10 em 10 ms), filtro PSX, reduzir flashes, reduzir tremida, mostrar pontos (salvas no PlayerPrefs).
- Fumaça do build: `LEVANTA_BOI.exe -screen-fullscreen 0 -screen-width 960 -screen-height 540 -lbsmoke <pasta>` tira prints do próprio jogo (título, corrida, pausa) e grava `smoke.txt`. Último resultado em `Docs/previa/build_*`.
