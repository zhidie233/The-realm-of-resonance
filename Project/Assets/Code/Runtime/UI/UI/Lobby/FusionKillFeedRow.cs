using DG.Tweening;
using Resonance.Core;
using Resonance.Domain.Match;
using Resonance.Foundation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Resonance.UI
{
    public sealed class FusionKillFeedRow : MonoBehaviour
    {
        [SerializeField] private TMP_Text killer;
        [SerializeField] private TMP_Text victim;
        [SerializeField] private TMP_Text weaponText;
        [SerializeField] private Image weaponIcon;
        [SerializeField] private Image headshotIcon;
        [SerializeField] private CanvasGroup opacity;
        private Tween fade;

        internal void ShowKill(string attackerName, string victimName, Team team, string localName,
            FirearmData weapon, bool headshot, ProjectConfigRoot config)
        {
            killer.text = attackerName;
            victim.text = victimName;
            var opposite = team == Team.Team1 ? Team.Team2 : team == Team.Team2 ? Team.Team1 : team;
            killer.color = attackerName == localName ? config.focusColor : team.GetTeamColor();
            victim.color = victimName == localName ? config.focusColor : opposite.GetTeamColor();
            victim.gameObject.SetActive(true);
            bool showIcon = config.deathFeedWeaponDisplay == KillReportWeaponShowMode.WeaponIcon;
            weaponText.gameObject.SetActive(!showIcon);
            weaponText.text = weapon.Name;
            weaponIcon.gameObject.SetActive(showIcon && weapon.WeaponIcon != null);
            weaponIcon.sprite = weapon.WeaponIcon;
            headshotIcon.gameObject.SetActive(headshot);
            Show();
        }

        internal void ShowMessage(string player, string message, Team team)
        {
            string color = ColorUtility.ToHtmlStringRGB(team.GetTeamColor());
            killer.text = $"<color=#{color}>{player}</color> {message}";
            killer.color = Color.white;
            victim.gameObject.SetActive(false);
            weaponText.gameObject.SetActive(false);
            weaponIcon.gameObject.SetActive(false);
            headshotIcon.gameObject.SetActive(false);
            Show();
        }

        private void Show()
        {
            fade?.Kill();
            transform.SetAsFirstSibling();
            gameObject.SetActive(true);
            opacity.alpha = 1;
            fade = DOTween.To(() => opacity.alpha, value => opacity.alpha = value, 0, 1)
                .SetDelay(10).SetEase(Ease.Linear).SetLink(gameObject)
                .OnComplete(() => gameObject.SetActive(false));
        }
    }
}
