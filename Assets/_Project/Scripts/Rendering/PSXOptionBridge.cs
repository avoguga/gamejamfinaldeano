using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Rendering
{
    /// <summary>
    /// Liga a opcao "FILTRO PSX" (GameOptions.Psx, menu de opcoes) ao PSXDisplay: desligado = camera direto na tela
    /// em resolucao cheia, sem o pos PSX (o PSXFeature so roda fora do backbuffer). Se pendura sozinho no PSXDisplay da cena.
    /// (UNITY-SETUP; nao mexe nos arquivos do ARTE.)
    /// </summary>
    public sealed class PSXOptionBridge : MonoBehaviour
    {
        PSXDisplay display;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var d = FindFirstObjectByType<PSXDisplay>(); if (!d || d.GetComponent<PSXOptionBridge>()) return;
            d.gameObject.AddComponent<PSXOptionBridge>();
        }

        void OnEnable() { display = GetComponent<PSXDisplay>(); GameOptions.Load(); GameOptions.Changed += Apply; Apply(); }
        void OnDisable() => GameOptions.Changed -= Apply;

        void Apply() { if (display && display.psx != GameOptions.Psx) display.Toggle(); }
    }
}
