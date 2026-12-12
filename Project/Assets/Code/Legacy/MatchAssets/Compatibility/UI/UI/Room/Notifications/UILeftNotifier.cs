using UnityEngine;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
namespace Resonance.UI
{

    public class UILeftNotifier : MonoBehaviour
    {

        [SerializeField] private TextMeshProUGUI m_Text = null;
        private CancellationTokenSource pendingHide;

        public void SetInfo(string t, float time)
        {
            m_Text.text = t;
            pendingHide?.Cancel();
            HideAsync(time).Forget();
        }

        private async UniTask HideAsync(float seconds)
        {
            using var operation = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            pendingHide = operation;
            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, seconds)), cancellationToken: operation.Token);
            }
            finally
            {
                if (pendingHide == operation) pendingHide = null;
            }
            gameObject.SetActive(false);
        }

        private void OnDisable() => pendingHide?.Cancel();
    }
}
