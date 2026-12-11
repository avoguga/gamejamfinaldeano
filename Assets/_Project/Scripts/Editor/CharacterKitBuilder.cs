using System.Collections.Generic;
using System.IO;
using System.Text;
using LevantaBoi.Core;
using LevantaBoi.Gameplay;
using UnityEditor;
using UnityEngine;

namespace LevantaBoi.EditorTools
{
    /// <summary>
    /// Kit dos personagens: dance.json -> SO_Danca (poses/passos do protoF) + fitas lidas dos extras dos .glb
    /// (o glTFast nao guarda extras em runtime), e atalho para carregar os modelos.
    /// </summary>
    public static class CharacterKitBuilder
    {
        public const string DancePath = "Assets/_Project/ScriptableObjects/Fatia/SO_Danca.asset";
        public const string DanceJson = "Assets/_Project/Data/Import/dance.json";
        public const string ModelDir = "Assets/_Project/Art/Models/Characters/";

        [MenuItem("LevantaBoi/Arte/Importar danca e fitas (SO_Danca)")]
        static void ImportMenu()
        {
            var d = ImportDance();
            Debug.Log($"[Danca] {d.poses.Count} poses, {d.moves.Count} passos, {d.aliases.Count} apelidos, {d.ribbons.Count} fitas");
        }

        /// <summary>Cria/atualiza o SO_Danca (mesmo asset, conteudo novo) e devolve a instancia carregada do AssetDatabase.</summary>
        public static DanceDataSO ImportDance()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DancePath));
            var so = AssetDatabase.LoadAssetAtPath<DanceDataSO>(DancePath);
            if (!so)
            {
                so = ScriptableObject.CreateInstance<DanceDataSO>();
                AssetDatabase.CreateAsset(so, DancePath);
                so = AssetDatabase.LoadAssetAtPath<DanceDataSO>(DancePath);
            }
            so.LoadJson(File.ReadAllText(DanceJson));
            so.ribbons = ReadRibbons();
            so.ResetMaps();
            EditorUtility.SetDirty(so);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<DanceDataSO>(DancePath);
        }

        /// <summary>Modelo .glb importado pelo glTFast (ex.: "tonho", "boi", "masc1", "povo").</summary>
        public static GameObject Model(string id) => AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir + id + ".glb");

        // ------------------------------------------------------------ extras.ribbon dos nos (chunk JSON do .glb)
        static List<DanceDataSO.Ribbon> ReadRibbons()
        {
            var list = new List<DanceDataSO.Ribbon>();
            if (!Directory.Exists(ModelDir)) return list;
            foreach (var path in Directory.GetFiles(ModelDir, "*.glb"))
            {
                string id = Path.GetFileNameWithoutExtension(path);
                string json = GlbJson(path); if (json == null) continue;
                var root = MiniJson.Parse(json).AsObj(); if (root == null) continue;
                foreach (var no in root.Get("nodes").AsList())
                {
                    var n = no.AsObj(); var rb = n.Get("extras").AsObj().Get("ribbon").AsObj();
                    if (rb == null) continue;
                    var r = new DanceDataSO.Ribbon
                    {
                        model = id, node = n.Str("name", ""), len = (float)rb.Num("len", 0.5), width = (float)rb.Num("width", 0.1), stiff = (float)rb.Num("stiff", 0)
                    };
                    var dir = rb.Get("dir").AsList();
                    if (dir.Count >= 3) r.dir = new Vector3((float)dir[0].ToNum(), (float)dir[1].ToNum(), (float)dir[2].ToNum());
                    var cols = new List<Color>();
                    foreach (var c in rb.Get("colors").AsList()) if (c is string hex) cols.Add(LBMath.Hex(hex));
                    r.colors = cols.ToArray();
                    list.Add(r);
                }
            }
            return list;
        }

        static string GlbJson(string path)
        {
            var b = File.ReadAllBytes(path);
            if (b.Length < 20 || b[0] != (byte)'g' || b[1] != (byte)'l' || b[2] != (byte)'T' || b[3] != (byte)'F') return null;
            int len = System.BitConverter.ToInt32(b, 12);
            if (len <= 0 || 20 + len > b.Length) return null;
            return Encoding.UTF8.GetString(b, 20, len);
        }
    }
}
