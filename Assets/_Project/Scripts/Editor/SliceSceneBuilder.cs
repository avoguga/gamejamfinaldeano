using System.Collections.Generic;
using System.IO;
using System.Linq;
using LevantaBoi.CameraSystem;
using LevantaBoi.Core;
using LevantaBoi.Fight;
using LevantaBoi.Gameplay;
using LevantaBoi.Rendering;
using LevantaBoi.Rhythm;
using LevantaBoi.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace LevantaBoi.EditorTools
{
    /// <summary>
    /// Monta a cena da fatia vertical (Scenes/Fatia.unity) com todas as referencias, liga o PSXFeature nos renderers
    /// URP, zera o Render Scale, inclui os shaders PSX no build e poe a cena no Build Settings. Recriavel.
    /// Batch: unity run . -- -executeMethod LevantaBoi.EditorTools.SliceSceneBuilder.BuildAll
    /// </summary>
    public static class SliceSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Fatia.unity";
        const string MatDir = "Assets/_Project/Settings/Materials";
        static readonly string[] PsxShaders = { "LevantaBoi/PSX Lit", "LevantaBoi/PSX Char", "LevantaBoi/PSX Sky", "LevantaBoi/PSX Upscale", "Hidden/LevantaBoi/PSX Post", "Universal Render Pipeline/Particles/Unlit" };

        /// <summary>Batch: monta a cena e roda a verificacao de modelos do unity-assets numa abertura so.</summary>
        public static void BuildAllAndCheck() { BuildAll(); LevantaBoi.EditorTools.ArtImportCheck.Run(); }

        [MenuItem("LevantaBoi/Montar cena da Fatia")]
        public static void BuildAll()
        {
            SetupRenderers();
            IncludeShaders();
            BuildScene();
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[Fatia] cena montada em " + ScenePath);
        }

        // ------------------------------------------------------------ URP
        public static void SetupRenderers()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRendererData"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.StartsWith("Assets/_Project")) continue;
                var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
                if (rd.rendererFeatures.Any(f => f is PSXFeature)) continue;
                var feat = ScriptableObject.CreateInstance<PSXFeature>();
                feat.name = "PSXFeature";
                feat.postShader = Shader.Find("Hidden/LevantaBoi/PSX Post");
                AssetDatabase.AddObjectToAsset(feat, rd);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feat, out _, out long localId);
                var so = new SerializedObject(rd);
                var list = so.FindProperty("m_RendererFeatures"); list.arraySize++; list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feat;
                var map = so.FindProperty("m_RendererFeatureMap"); map.arraySize++; map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(rd);
                Debug.Log("[Fatia] PSXFeature adicionado em " + path);
            }
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.StartsWith("Assets/_Project")) continue;
                var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                a.renderScale = 1f;   // REV_ARTE §b1: nada de Render Scale, a resolucao vem do RT
                EditorUtility.SetDirty(a);
            }
        }

        static void IncludeShaders()
        {
            var gs = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/GraphicsSettings.asset");
            var so = new SerializedObject(gs);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            var have = new HashSet<Object>();
            for (int i = 0; i < arr.arraySize; i++) have.Add(arr.GetArrayElementAtIndex(i).objectReferenceValue);
            foreach (var n in PsxShaders)
            {
                var sh = Shader.Find(n);
                if (!sh || have.Contains(sh)) continue;
                arr.arraySize++; arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void AddToBuildSettings()
        {
            var list = EditorBuildSettings.scenes.ToList();
            list.RemoveAll(s => s.path == ScenePath);
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        static VolumeProfile PsxProfile()
        {
            const string path = DataImporter.OutDir + "/VP_PSX_Fatia.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!p) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
            if (!p.TryGet<PSXSettings>(out var s))
            {
                s = p.Add<PSXSettings>(true);
                s.name = "PSXSettings";
                AssetDatabase.AddObjectToAsset(s, p);
            }
            s.active = true;
            s.enabled.overrideState = true; s.enabled.value = true;
            EditorUtility.SetDirty(p);
            return p;
        }

        static Material SkyMaterial()
        {
            Directory.CreateDirectory(MatDir);
            string path = MatDir + "/M_Ceu_PSX.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("LevantaBoi/PSX Sky")); AssetDatabase.CreateAsset(m, path); }
            return m;
        }

        // ------------------------------------------------------------ cena
        public static void BuildScene()
        {
            // a cena nova descarrega assets sem dono: importar DEPOIS, senao as referencias viram "falso nulo"
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var d = DataImporter.ImportAll();

            // sistemas de ritmo e entrada
            var sys = new GameObject("Sistemas");
            var cond = sys.AddComponent<SongConductor>(); SetPrivate(cond, "song", d.song);
            sys.AddComponent<AudioSource>().playOnAwake = false;
            var sched = sys.AddComponent<AudioScheduler>();
            var groove = sys.AddComponent<GrooveFallback>(); SetPrivate(groove, "sfx", d.sfx); SetPrivate(groove, "notes", d.notes);
            var input = sys.AddComponent<PlayerInputReader>();
            SetPrivate(input, "actions", AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Project/Settings/Input/LevantaBoi_Input.inputactions"));

            // pista, mundo e personagens
            var track = new GameObject("Pista").AddComponent<TrackComponent>();
            var mundo = new GameObject("Mundo");
            var world = mundo.AddComponent<WorldBuilder>();
            world.kit = EnvKitBuilder.BuildKit();
            var visuals = mundo.AddComponent<RunVisuals>();
            var tonho = new GameObject("Tonho").AddComponent<ActorRig>(); tonho.kind = ActorRig.Kind.Tonho;
            var boi = new GameObject("Boi").AddComponent<ActorRig>(); boi.kind = ActorRig.Kind.Boi; boi.DanceIdle = "run";
            var danca = CharacterKitBuilder.ImportDance();
            tonho.model = CharacterKitBuilder.Model("tonho"); tonho.dance = danca;
            tonho.kitMascarado = CharacterKitBuilder.Model("masc1");
            tonho.kitPovo = CharacterKitBuilder.Model("povo_lod1");
            boi.model = CharacterKitBuilder.Model("boi"); boi.dance = danca;
            tonho.clips = boi.clips = AnimTools.Import();   // ANIMADOR: passos assados no Blender (anim.json)

            // briga
            var duel = new GameObject("Duelo").AddComponent<DuelSystem>(); duel.data = d.duel;

            // diretor
            var dirGo = new GameObject("Diretor");
            var dir = dirGo.AddComponent<GameDirector>();
            dir.song = d.song; dir.timeline = d.timeline; dir.clips = d.clips; dir.events = d.events; dir.noteBank = d.notes; dir.sfxBank = d.sfx;
            dir.track = track; dir.world = world; dir.visuals = visuals; dir.tonho = tonho; dir.boi = boi;
            dir.menuAudio = BuildMenuAudio(sys);
            // AUDIO: duck por toque nos stems e a palma do Levanta (os dois assinam os eventos sozinhos)
            var duck = sys.AddComponent<HitDuck>(); duck.conductor = cond; duck.events = d.events;
            var clap = sys.AddComponent<LevantaClap>(); clap.bank = d.sfx; clap.events = d.events; clap.duck = duck;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Audio/Mixers/LevantaBoi_Mixer.mixer"))
                if (o is UnityEngine.Audio.AudioMixerGroup mg && mg.name == "Jogador") clap.group = mg;
            dir.estandartePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/Env/env_estandarte.glb");

            // camera
            var camGo = new GameObject("CameraJogo") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f; cam.farClipPlane = 260; cam.fieldOfView = 60; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = LBMath.Hex("#2E2A55");
            var acd = camGo.AddComponent<UniversalAdditionalCameraData>(); acd.renderPostProcessing = false; acd.antialiasing = AntialiasingMode.None;
            camGo.AddComponent<AudioListener>(); camGo.AddComponent<MasterLimiter>();
            var rig = camGo.AddComponent<CameraRig>(); rig.cam = cam; rig.clips = d.clips; rig.events = d.events;
            camGo.transform.position = new Vector3(0, 4, -10);

            // ceu
            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere); sky.name = "Ceu";
            Object.DestroyImmediate(sky.GetComponent<Collider>());
            sky.transform.localScale = Vector3.one * 400; sky.GetComponent<MeshRenderer>().sharedMaterial = SkyMaterial();
            sky.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            sky.AddComponent<SkyFollow>().target = cam;

            // visual PSX: volume global, look por clipe e tela 480x270
            var vis = new GameObject("VisualPSX");
            var vol = vis.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 10; vol.sharedProfile = PsxProfile();
            var look = vis.AddComponent<ClipLookDriver>(); look.events = d.events; look.palettes = d.palettes; look.psxVolume = vol; look.startPalette = "apito";
            var disp = vis.AddComponent<PSXDisplay>(); disp.gameCamera = cam; disp.upscaleShader = Shader.Find("LevantaBoi/PSX Upscale");
            // VFX PSX e opcao "FILTRO PSX" ja na cena (o Boot por RuntimeInitializeOnLoad so roda no 1o carregamento: voltar ao titulo recarrega a cena)
            var fx = vis.AddComponent<PSXVfx>(); fx.events = d.events; fx.fxShader = Shader.Find("LevantaBoi/PSX FX");
            vis.AddComponent<PSXOptionBridge>();
            var title = vis.AddComponent<TitleSet>(); title.look = look; title.setPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/Env/env_largo_titulo.glb");
            if (!title.setPrefab) Debug.LogWarning("[Fatia] env_largo_titulo.glb nao achado");

            // HUD
            var hud = new GameObject("HUD", typeof(RectTransform)).AddComponent<Hud>(); hud.events = d.events; hud.worldCamera = cam;

            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.gray; RenderSettings.fog = false; RenderSettings.skybox = null;
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[Fatia] refs: song={(cond.Song ? cond.Song.name : "NULO")}");
        }

        // sons de menu do AUDIO (Audio/SFX/UI) + musica do titulo, nos grupos UI e Stems do mixer
        static MenuAudio BuildMenuAudio(GameObject parent)
        {
            var ma = parent.AddComponent<MenuAudio>();
            const string ui = "Assets/_Project/Audio/SFX/UI/";
            AudioClip C(string n) { var c = AssetDatabase.LoadAssetAtPath<AudioClip>(ui + n + ".wav"); if (!c) Debug.LogWarning("[Fatia] som de menu faltando: " + n); return c; }
            for (int i = 0; i < 8; i++) ma.mover[i] = C("UI_Mover_" + i);
            ma.selecionar = C("UI_Selecionar"); ma.voltar = C("UI_Voltar"); ma.negar = C("UI_Negar");
            ma.opcaoLiga = C("UI_OpcaoLiga"); ma.opcaoDesliga = C("UI_OpcaoDesliga"); ma.jogar = C("UI_Jogar");
            ma.pausa = C("UI_Pausa"); ma.despausa = C("UI_Despausa"); ma.pausaCama = C("UI_PausaCama_loop");
            ma.tituloMusica = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Music/Stems/MUS_titulo_96.wav");
            const string cal = "Assets/_Project/Audio/SFX/Calib/";   // sons do CALIBRAR feitos pelo AUDIO
            ma.calibApito = AssetDatabase.LoadAssetAtPath<AudioClip>(cal + "CAL_Apito.wav");
            ma.calibZab = AssetDatabase.LoadAssetAtPath<AudioClip>(cal + "CAL_Zabumba.wav");
            ma.calibZabForte = AssetDatabase.LoadAssetAtPath<AudioClip>(cal + "CAL_Zabumba_Forte.wav");
            ma.calibToque = AssetDatabase.LoadAssetAtPath<AudioClip>(cal + "CAL_Toque.wav");
            if (!ma.calibApito || !ma.calibZab || !ma.calibZabForte || !ma.calibToque) Debug.LogWarning("[Fatia] sons do CALIBRAR faltando");
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Audio/Mixers/LevantaBoi_Mixer.mixer"))
                if (o is UnityEngine.Audio.AudioMixerGroup g) { if (g.name == "UI") ma.uiGroup = g; else if (g.name == "Stems") ma.musicGroup = g; }
            if (!ma.uiGroup) Debug.LogWarning("[Fatia] grupo UI do mixer nao achado");
            return ma;
        }

        static void SetPrivate(Object target, string field, Object value)
        {
            var f = target.GetType().GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (f == null) { Debug.LogError($"[Fatia] campo {field} nao existe em {target.GetType().Name}"); return; }
            f.SetValue(target, value);
            EditorUtility.SetDirty(target);
            if (!ReferenceEquals(f.GetValue(target), value) || value == null) Debug.LogError($"[Fatia] {target.GetType().Name}.{field} ficou nulo");
        }
    }
}
