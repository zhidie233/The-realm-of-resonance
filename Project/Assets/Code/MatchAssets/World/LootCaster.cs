using UnityEngine;
using Cysharp.Threading.Tasks;
using Resonance.Foundation;
using Resonance.Core;
namespace Resonance.World
{

    public class LootCaster : MonoBehaviour
    {
        public struct LootData
        {
            public int PackID;
            public float Delay;
        }

        public GameObject DestroyEffect;
        private int PackID = 0;

        public void SetUp(LootData dropData)
        {
            PackID = dropData.PackID;
            CallProcess(dropData.Delay).Forget();
        }

        async UniTask CallProcess(float delay)
        {
            await UniTask.Delay(Mathf.Max(0, Mathf.RoundToInt((delay) * 1000)), cancellationToken: destroyCancellationToken);
            EventBus.Publish(new AirSupplyRequestedEvent(transform.position, PackID));
            if(DestroyEffect != null)
            {
                Instantiate(DestroyEffect, transform.position, Quaternion.identity);
            }
            Destroy(gameObject);
        }
    }
}
