using UnityEngine;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.UI;
using TMPro;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Match;
using Resonance.Multiplayer;
using Resonance.Domain.Match;
namespace Resonance.UI
{

    public class KillReportBinding : NetworkActorBehaviour
    {
        [SerializeField] private TextMeshProUGUI KillerText = null;
        [SerializeField] private TextMeshProUGUI KilledText = null;
        [SerializeField] private TextMeshProUGUI WeaponText = null;
        public Image WeaponIconImg;
        [SerializeField] private Image KillTypeImage = null;
        private CanvasGroup Alpha;
        private CancellationTokenSource hideTimer;

        public void Init(KillReport feed)
        {
            if (Alpha == null) Alpha = GetComponent<CanvasGroup>();
            hideTimer?.Cancel();
            SetActiveAll(true);
            Alpha.alpha = 1;
            switch (feed.messageType)
            {
                case KillReportMessageType.WeaponKillEvent:
                    OnKillMessage(feed);
                    break;
                case KillReportMessageType.Message:
                    OnMessage(feed);
                    break;
                case KillReportMessageType.TeamHighlightMessage:
                    OnTeamHighlight(feed);
                    break;
            }
            gameObject.SetActive(true);
            HideAsync().Forget();
        }

        void OnKillMessage(KillReport info)
        {
            KillerText.text = info.Killer;
            KilledText.text = info.Killed;
            KillerText.color = isLocalPlayerName(info.Killer) ? ProjectConfigRoot.Instance.focusColor : info.KillerTeam.GetTeamColor();
            KilledText.color = isLocalPlayerName(info.Killed) ? ProjectConfigRoot.Instance.focusColor : GetOppositeTeam(info.KillerTeam).GetTeamColor();
            if (ProjectConfigRoot.Instance.deathFeedWeaponDisplay == KillReportWeaponShowMode.WeaponName)
            {
                WeaponIconImg.gameObject.SetActive(false);
                WeaponText.text = info.Message;
            }
            else
            {
                WeaponText.gameObject.SetActive(false);
                Sprite icon = null;
                if (info.WeaponID >= 0)
                {
                    icon = ProjectConfigRoot.Instance.GetWeapon(info.WeaponID).WeaponIcon;
                }
                else
                {
                    if (!string.IsNullOrEmpty(info.Message))
                        icon = KillReportEntry.Instance.GetCustomIcon(info.Message);

                    if (icon == null)
                    {
                        int normalizedID = Mathf.Abs(info.WeaponID + 1);
                        if (normalizedID <= KillReportEntry.Instance.customIcons.Count - 1)
                        {
                            icon = KillReportEntry.Instance.customIcons[normalizedID].Icon;
                        }
                    }
                }
                WeaponIconImg.gameObject.SetActive(icon != null);
                WeaponIconImg.sprite = icon;
            }
            KillTypeImage.gameObject.SetActive(info.HeadShot);
        }

        void OnMessage(KillReport info)
        {
            DisableAll();
            KillerText.gameObject.SetActive(true);
            KillerText.text = info.Message;
        }

        void OnTeamHighlight(KillReport info)
        {
            DisableAll();
            KillerText.gameObject.SetActive(true);
            string hex = ColorUtility.ToHtmlStringRGB(info.KillerTeam.GetTeamColor());
            KillerText.text = string.Format("<color=#{0}>{1}</color> {2}", hex, info.Killer, info.Message);
        }

        void DisableAll()
        {
            SetActiveAll(false);
        }

        void SetActiveAll(bool active)
        {
            KillerText.gameObject.SetActive(active);
            KilledText.gameObject.SetActive(active);
            WeaponText.gameObject.SetActive(active);
            WeaponIconImg.gameObject.SetActive(active);
            KillTypeImage.gameObject.SetActive(active);
        }

        Team GetOppositeTeam(Team team)
        {
            if (isOneTeamMode || team == Team.None) { return team; }

            return (team == Team.Team1) ? Team.Team2 : Team.Team1;
        }

        bool isLocalPlayerName(string playerName) { return playerName == NetworkWrapper.LocalPlayer.NickName; }

        private async UniTask HideAsync()
        {
            using var timer = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            hideTimer = timer;
            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(10), cancellationToken: timer.Token);
                await CanvasGroupFader.AnimateAlphaAsync(Alpha, Alpha.alpha, 0, Alpha.alpha, timer.Token);
            }
            finally
            {
                if (hideTimer == timer) hideTimer = null;
            }
            gameObject.SetActive(false);
        }

        private void OnDisable() => hideTimer?.Cancel();
    }
}
