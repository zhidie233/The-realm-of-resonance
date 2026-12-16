using Cysharp.Threading.Tasks;
using Unity.AI.Navigation;
using UnityEngine;
namespace Resonance.Bots
{

    public class UpdateNavmesh : MonoBehaviour
    {
        private NavMeshSurface navMeshSurface;
        public float updateInterval = 1.0f;

        private void Start()
        {
            navMeshSurface = GetComponent<NavMeshSurface>();
            PeriodicNavMeshUpdate().Forget();
        }

        async UniTask PeriodicNavMeshUpdate()
        {
            while (true)
            {
                await UniTask.Delay(Mathf.Max(0, Mathf.RoundToInt((updateInterval) * 1000)), cancellationToken: destroyCancellationToken);
                UpdateNavMeshData();
            }
        }

        private void UpdateNavMeshData()
        {
            navMeshSurface.BuildNavMesh();

        }
    }
}
