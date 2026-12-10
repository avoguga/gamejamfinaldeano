# Addressables: precisa?

## Resposta curta

**Não agora.** O pacote não está instalado. O jogo usa cenas no Build Settings, `SceneManager.LoadSceneAsync(..., LoadSceneMode.Additive)` e referências diretas em ScriptableObjects.

## Por quê

- **Tamanho.** É um jogo de jam: cerca de 4 minutos, 2 cenas de seção (Rua e Roda), 3 personagens com 900 a 1.500 tris, texturas pequenas de pixel-art, uns 12 stems por seção. Tudo cabe na memória com folga. O build deve ficar bem abaixo de 1 GB.
- **Sem conteúdo remoto.** Não há DLC, atualização de conteúdo pela rede nem catálogo baixado.
- **Custo de Addressables:** grupos, labels, build de conteúdo separado do build do player, carregamento sempre assíncrono, `Release` manual (vazamento de memória se esquecer), mais um sistema para o time aprender durante a jam. Um esquecimento de "Build Addressables" antes do build do player gera um jogo sem assets, o que é um erro clássico.
- **O áudio, que é o que pesa, já resolve com import settings.** Stems longos com *Load Type* = Compressed In Memory ou Streaming, conforme `AUDIO.md`, não precisam de Addressables para não estourar a memória.

## Como deixar a troca fácil depois

1. **Um ponto só carrega cenas:** o `SectionLoader` (Core). Ninguém chama `SceneManager` direto. Se um dia trocar para `Addressables.LoadSceneAsync`, muda um arquivo.
2. **Nada em `Resources/`.** Pasta `Resources` entra inteira no build e não tem descarregamento fino. Se aparecer vontade de usar, é hora de pensar em Addressables.
3. **Conteúdo grande referenciado por SO de seção** (`SongSectionDef` aponta para stems, paleta e Volume). Na troca, esses campos viram `AssetReference` e o resto do código não muda.

## Quando ligar

Ligue Addressables se acontecer **um** destes:

- **Build para Web (WebGL/WebGPU)** com download inicial grande demais. Aí vale baixar a Roda enquanto o jogador corre a Rua.
- A memória da plataforma-alvo apertar (ex.: carregar os stems de todas as seções de uma vez não cabe).
- O jogo crescer para várias fases/músicas, com conteúdo que entra e sai.
- Quiser publicar conteúdo novo (músicas, roupas) sem novo build.

## Se ligar

- O Editor 6000.3.21f1 já traz `com.unity.addressables` **2.9.1** embutido (funciona offline): *Package Manager > Unity Registry > Addressables*, ou adicionar `"com.unity.addressables": "2.9.1"` ao `Packages/manifest.json`.
- Grupos sugeridos: `Base` (Bootstrap, UI, Tonho, sons do jogador), `Secao_Rua`, `Secao_Roda` (cena, stems, cenário), cada grupo *Pack Together*, local.
- Adicione "Build Addressables" ao processo de build (o `unity build` com um método de build que chama `AddressableAssetSettings.BuildPlayerContent()` antes).
- O `.gitignore` já ignora `Assets/StreamingAssets/aa/` e `ServerData/`.
