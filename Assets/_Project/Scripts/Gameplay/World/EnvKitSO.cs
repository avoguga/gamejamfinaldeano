using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// Kit de cenario: os .glb de Art/Models/Env (+ props e povo) medidos pelo EnvKitBuilder (editor).
    /// Convencao (IMPORT_ASSETS): fachada olha para +Z local, profundidade para -Z, largura em X centrada, base em y 0.
    /// Cores de vertice assadas por papel (uv1.y*255 = ENV.R); o WorldBuilder repinta com a paleta do clipe (palettes.json).
    /// </summary>
    [CreateAssetMenu(menuName = "LevantaBoi/Env Kit", fileName = "SO_EnvKit")]
    public sealed class EnvKitSO : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string id;
            public GameObject prefab;
            [Tooltip("Largura em X (fachada).")] public float width;
            [Tooltip("Profundidade atras da linha da fachada (-Z).")] public float depth;
            public float height;
            [Tooltip("Graus somados ao yaw: 0 = fachada para +Z local.")] public float yawOffset;
            public Vector3 boundsMin, boundsMax;
            [Tooltip("Peso no sorteio (casas).")] public float weight = 1;
        }

        public List<Entry> entries = new();
        [Tooltip("Data/Import/palettes.json (envClip = ENV.PALS do protoF).")]
        public TextAsset palettes;

        [Header("Padroes pintados (unity-assets: Art/Textures/Env, cinza tingido pela paleta)")]
        [Tooltip("Indice = id do padrao (1 paralelepipedo, 2 pedra portuguesa, 3 telha, 4 laje, 5 terra batida, 6 porta, 7 veneziana, 8 janela, 9 azulejo).")]
        public Texture2D[] patterns = new Texture2D[10];
        [Tooltip("Luminancia media de cada padrao (o material compensa para a cor media continuar a da paleta).")]
        public float[] patMean = new float[10];
        [Tooltip("Unidades de mundo por ladrilho (x, y).")]
        public Vector2[] patTile = new Vector2[10];

        [Tooltip("O glTFast entrega V como 1-v: papel = round((1-uv1.y)*255). Medido pelo EnvKitBuilder.")]
        public bool flipRoles;

        public Texture2D Pattern(int id) => patterns != null && id > 0 && id < patterns.Length ? patterns[id] : null;
        public Vector2 Tile(int id) => patTile != null && id > 0 && id < patTile.Length && patTile[id].x > 0 ? patTile[id] : new Vector2(2.4f, 2.4f);
        public float Mean(int id) => patMean != null && id > 0 && id < patMean.Length && patMean[id] > 0.05f ? patMean[id] : 1f;

        [Header("Material (REV_ARTE b3)")]
        public float facadeAffine = 0.6f;
        public float groundAffine = 0f;
        [Tooltip("0 = gouraud por vertice (REV_ARTE), 1 = cor assada pura (protoF).")]
        [Range(0, 1)] public float envUnlit = 0f;

        [Header("Arcos de bandeirinha (lente da camera)")]
        [Tooltip("Altura minima do ponto mais baixo das bandeirinhas no corredor da camera (u acima da rua).")]
        public float archMinHeight = 7.5f;
        [Tooltip("Escala vertical maxima do arco (o .glb tem coroa 6,4).")]
        public float archMaxScaleY = 2.0f;
        [Tooltip("Escala do vao (pes do arco em RW+0,9 = 7,3 no protoF).")]
        public float archSpanScale = 1.1f;

        [Header("Casario")]
        [Tooltip("Variacao de largura das casas (escala X).")]
        public Vector2 houseWidthScale = new(0.92f, 1.12f);

        public Entry Get(string id)
        {
            foreach (var e in entries) if (e != null && e.id == id && e.prefab) return e;
            return null;
        }

        public bool HasStreet => Get("casa_porta") != null || Get("casa_meia") != null;
    }
}
