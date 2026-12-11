using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevantaBoi.Core
{
    /// <summary>
    /// Registro simples de servicos (sem singletons espalhados). Os sistemas nascem no Bootstrap e se registram;
    /// quem precisa pede por tipo. Zerado a cada play (funciona com Enter Play Mode sem recarregar dominio).
    /// </summary>
    public static class Services
    {
        static readonly Dictionary<Type, object> map = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => map.Clear();

        public static void Register<T>(T service) where T : class => map[typeof(T)] = service;
        public static void Unregister<T>(T service) where T : class { if (map.TryGetValue(typeof(T), out var s) && ReferenceEquals(s, service)) map.Remove(typeof(T)); }
        public static T Get<T>() where T : class => map.TryGetValue(typeof(T), out var s) ? (T)s : null;
        public static bool TryGet<T>(out T service) where T : class { service = Get<T>(); return service != null; }
        public static void Clear() => map.Clear();
    }
}
