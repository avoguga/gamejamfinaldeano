using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LevantaBoi.Core
{
    /// <summary>
    /// Unico ponto que carrega cenas (ADDRESSABLES.md). Carrega aditivo e marca a secao como cena ativa,
    /// para a iluminacao dela valer. A ativacao pode esperar (allowSceneActivation) ate o compasso certo.
    /// </summary>
    public sealed class SectionLoader : MonoBehaviour
    {
        string loaded;

        void Awake() => Services.Register(this);
        void OnDestroy() => Services.Unregister(this);

        public bool IsLoaded(string scene) => SceneManager.GetSceneByName(scene).isLoaded;

        public void Load(string scene, bool makeActive = true) => StartCoroutine(LoadRoutine(scene, makeActive));

        IEnumerator LoadRoutine(string scene, bool makeActive)
        {
            if (!string.IsNullOrEmpty(loaded) && loaded != scene && SceneManager.GetSceneByName(loaded).isLoaded)
                yield return SceneManager.UnloadSceneAsync(loaded);
            if (!SceneManager.GetSceneByName(scene).isLoaded)
                yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Additive);
            loaded = scene;
            if (makeActive) SceneManager.SetActiveScene(SceneManager.GetSceneByName(scene));
        }
    }
}
