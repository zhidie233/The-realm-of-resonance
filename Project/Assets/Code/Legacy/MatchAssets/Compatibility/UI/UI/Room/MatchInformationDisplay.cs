using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using TMPro;
using Resonance.Core;
using Resonance.Multiplayer;
namespace Resonance.UI
{

    public class MatchInformationDisplay : MonoBehaviour
    {
        [Header("Settings")]
        public float Delay = 1.2f;
        public float VisibleTime = 3.5f;
        public float FadeDuration = 1;
        public string fakeDate = "DAY 21 10:25:36";
        [Header("References")]
        public CanvasGroup RootAlpha;
        public TextMeshProUGUI MapNameText;
        public TextMeshProUGUI DateText;
        public TextMeshProUGUI GameModeText;
        public TextMeshProUGUI TeamText;
        private CancellationTokenSource display;

        public void DisplayInfo()
        {
            GameRoomInfo props = NetPropertyStore.ReadCurrentRoom();
            MapNameText.text = props.mapName.ToUpper();
            DateText.text = fakeDate;
            GameModeText.text = props.gameMode.GetName().ToUpper();
            TeamText.text = NetworkWrapper.LocalPlayer.GetPlayerTeam().GetTeamName().ToUpper();
            display?.Cancel();
            ShowAsync().Forget();
        }

        private async UniTask ShowAsync()
        {
            using var operation = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            display = operation;
            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, Delay)), cancellationToken: operation.Token);
                RootAlpha.gameObject.SetActive(true);
                await CanvasGroupFader.AnimateAlphaAsync(RootAlpha, 0, 1, FadeDuration, operation.Token);
                await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, VisibleTime)), cancellationToken: operation.Token);
                await CanvasGroupFader.AnimateAlphaAsync(RootAlpha, 1, 0, FadeDuration, operation.Token);
            }
            finally
            {
                if (display == operation) display = null;
            }
            RootAlpha.gameObject.SetActive(false);
        }

        private void OnDisable() => display?.Cancel();

        private static MatchInformationDisplay _instance;
        public static MatchInformationDisplay Instance
        {
            get
            {
                if (_instance == null) { _instance = FindObjectOfType<MatchInformationDisplay>(); }
                return _instance;
            }
        }
    }
}
