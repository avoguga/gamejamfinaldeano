using System;
using UnityEngine;

namespace LevantaBoi.Core
{
    /// <summary>
    /// Canal de evento em ScriptableObject (padrao do ARQUITETURA.md §3): quem emite chama Raise, quem escuta assina
    /// em OnEnable e cancela em OnDisable. O canal nao tem logica.
    /// </summary>
    public abstract class EventChannelSO<T> : ScriptableObject
    {
        public event Action<T> OnRaised;
#if UNITY_EDITOR
        [NonSerialized] public int raisedCount;
#endif
        public void Raise(T payload)
        {
#if UNITY_EDITOR
            raisedCount++;
#endif
            OnRaised?.Invoke(payload);
        }
    }

    [CreateAssetMenu(menuName = "LevantaBoi/Eventos/Canal Void")]
    public sealed class VoidEventChannelSO : ScriptableObject
    {
        public event Action OnRaised;
        public void Raise() => OnRaised?.Invoke();
    }

    [CreateAssetMenu(menuName = "LevantaBoi/Eventos/Canal Batida")]
    public sealed class BeatEventChannelSO : EventChannelSO<BeatSignal> { }
}
