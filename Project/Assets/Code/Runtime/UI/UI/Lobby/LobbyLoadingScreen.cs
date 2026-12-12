using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
namespace Resonance.UI
{
    public class LobbyLoadingScreen : MonoBehaviour
    {
        private static LobbyLoadingScreen _instance;
        public static LobbyLoadingScreen Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<LobbyLoadingScreen>();
                }
                return _instance;
            }
        }

        public GameObject content;
        public TextMeshProUGUI loadingText;
        public CanvasGroup canvasGroup;
        public Animator bottomAnimator;
        private CancellationTokenSource hideOperation;

        public LobbyLoadingScreen HideIn(float delay, bool faded)
        {
            hideOperation?.Cancel();
            var operation = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            hideOperation = operation;
            HideAsync(delay, faded, operation).Forget();
            return this;
        }

        public LobbyLoadingScreen SetActive(bool active)
        {
            content.SetActive(active);
            if (active)
            {
                hideOperation?.Cancel();
                if (bottomAnimator != null)
                {
                    bottomAnimator.SetBool("show", true);
                }
                if (canvasGroup != null) canvasGroup.alpha = 1;
            }
            return this;
        }

        public LobbyLoadingScreen SetText(string text)
        {
            if (loadingText != null) loadingText.text = text;
            return this;
        }

        private async UniTask HideAsync(float delay, bool faded, CancellationTokenSource operation)
        {
            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, delay)), cancellationToken: operation.Token);
                if (faded)
                {
                    float remaining = 1;
                    if (bottomAnimator != null) bottomAnimator.SetBool("show", false);
                    while (remaining > 0)
                    {
                        remaining -= Time.deltaTime / 0.5f;
                        if (canvasGroup != null)
                            canvasGroup.alpha = LobbyUI.Instance.blackScreenFader.fadeCurve.Evaluate(remaining);
                        await UniTask.Yield(PlayerLoopTiming.Update, operation.Token);
                    }
                }
            }
            finally
            {
                if (ReferenceEquals(hideOperation, operation)) hideOperation = null;
                operation.Dispose();
            }
            SetActive(false);
        }

        private void OnDisable() => hideOperation?.Cancel();
    }
}
