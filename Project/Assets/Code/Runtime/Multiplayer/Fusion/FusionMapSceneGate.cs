using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed class FusionMapSceneGate : MonoBehaviour
    {
        private static readonly HashSet<NetworkRunner> runners = new HashSet<NetworkRunner>();

        [SerializeField] private GameObject fusionRoot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRunners() => runners.Clear();

        internal static void Register(NetworkRunner runner) => runners.Add(runner);
        internal static void Unregister(NetworkRunner runner) => runners.Remove(runner);

        private void Awake()
        {
            runners.RemoveWhere(runner => runner == null);
            if (runners.Count > 0) ActivateMatch();
        }

        internal void ActivateMatch() => fusionRoot.SetActive(true);
    }
}
