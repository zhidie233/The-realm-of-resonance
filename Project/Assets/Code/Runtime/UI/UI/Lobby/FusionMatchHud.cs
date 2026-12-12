using DG.Tweening;
using R3;
using Resonance.Core;
using Resonance.Foundation;
using Resonance.Multiplayer.Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Resonance.UI
{
    internal sealed class FusionMatchHud : MonoBehaviour
    {
        [SerializeField] private TMP_Text health;
        [SerializeField] private Image healthBar;
        [SerializeField] private TMP_Text ammo;
        [SerializeField] private TMP_Text reserve;
        [SerializeField] private TMP_Text fireMode;
        [SerializeField] private TMP_Text resonance;
        [SerializeField] private TMP_Text clock;
        [SerializeField] private TMP_Text spawnProtection;
        [SerializeField] private CanvasGroup freeScore;
        [SerializeField] private CanvasGroup teamScore;
        [SerializeField] private CanvasGroup flagScore;
        [SerializeField] private TMP_Text kills;
        [SerializeField] private TMP_Text waitingForPlayers;
        [SerializeField] private TMP_Text teamOne;
        [SerializeField] private TMP_Text teamTwo;
        [SerializeField] private Image teamOneBackground;
        [SerializeField] private Image teamTwoBackground;
        [SerializeField] private TMP_Text flagOne;
        [SerializeField] private TMP_Text flagTwo;
        [SerializeField] private Image flagOneIcon;
        [SerializeField] private Image flagTwoIcon;
        [SerializeField] private GameObject roundFinish;
        [SerializeField] private TMP_Text finalTitle;
        [SerializeField] private TMP_Text winnerText;
        [SerializeField] private TMP_Text nextRoundCount;
        [SerializeField] private GameObject deathPanel;
        [SerializeField] private TMP_Text deathCountdown;
        [SerializeField] private TMP_Text killerName;
        [SerializeField] private TMP_Text killerHealth;
        [SerializeField] private TMP_Text killerWeapon;
        [SerializeField] private TMP_Text spectating;
        [SerializeField] private Image killerWeaponIcon;
        [SerializeField] private GameObject killerLevelIcon;
        [SerializeField] private GameObject spectatorContent;
        [SerializeField] private GameObject prematchContent;
        [SerializeField] private TMP_Text prematchText;
        [SerializeField] private AudioSource prematchSource;
        [SerializeField] private AudioClip prematchAudio;
        [SerializeField] private FusionDamageIndicator damageIndicator;
        [SerializeField] private FusionKillFeed killFeed;
        [SerializeField] private FusionMatchMarkers markers;
        [SerializeField] private FusionCombatFeedback combatFeedback;
        [SerializeField] private FusionCameraFeedback cameraFeedback;
        [SerializeField] private GameObject pingTracker;
        [SerializeField] private TMP_Text pingText;
        [SerializeField] private GameObject pingWarning;
        [SerializeField] private GameObject idleWarning;
        [SerializeField] private TMP_Text idleCountdown;
        [SerializeField] private GameObject equipment;
        [SerializeField] private CanvasGroup equipmentContent;
        [SerializeField] private RectTransform equipmentHighlight;
        [SerializeField] private Image[] equipmentIcons;

        internal FusionDamageIndicator DamageIndicator => damageIndicator;
        internal FusionKillFeed KillFeed => killFeed;
        internal FusionMatchMarkers Markers => markers;
        internal FusionCombatFeedback CombatFeedback => combatFeedback;
        internal FusionCameraFeedback CameraFeedback => cameraFeedback;

        private readonly CompositeDisposable subscriptions = new CompositeDisposable();
        private MatchHudState state;
        private int lastPrematchTime = -1;
        private int? observedPrematchCompletions;
        private int equipmentSlot = -1;
        private Sequence equipmentTween;
        internal void Bind(MatchHudState matchState, ProjectConfigRoot config)
        {
            state = matchState;
            teamOneBackground.color = flagOne.color = flagOneIcon.color = config.Team1Color;
            teamTwoBackground.color = flagTwo.color = flagTwoIcon.color = config.Team2Color;
        }

        internal void RenderPing(int ping, bool visible, bool warning)
        {
            pingText.text = $"PING: {ping}";
            pingText.gameObject.SetActive(visible);
            pingWarning.SetActive(warning);
            pingTracker.SetActive(visible || warning);
        }

        internal void RenderIdleWarning(float remaining)
        {
            bool show = remaining > 0f && remaining <= 10f;
            idleWarning.SetActive(show);
            idleCountdown.gameObject.SetActive(show);
            if (show) idleCountdown.text = string.Format(GameTexts.AFKWarning, remaining.ToString("F2"));
        }

        internal void RenderEquipment(FusionSandboxActor actor, ProjectConfigRoot config)
        {
            if (actor == null)
            {
                if (equipmentSlot < 0) return;
                equipmentTween?.Kill();
                equipment.SetActive(false);
                equipmentSlot = -1;
                return;
            }

            for (int i = 0; i < equipmentIcons.Length; i++)
            {
                var icon = equipmentIcons[i];
                var weapon = actor.WeaponForSlot(i);
                bool occupied = weapon != null;
                var slot = icon.transform.parent.gameObject;
                if (slot.activeSelf != occupied) slot.SetActive(occupied);
                if (occupied) icon.sprite = config.GetWeapon(weapon.PresentationId).WeaponIcon;
            }

            int previous = equipmentSlot;
            equipmentSlot = actor.WeaponSlot;
            if (equipmentSlot == previous) return;
            var selected = equipmentIcons[equipmentSlot];
            var position = selected.transform.parent.localPosition;
            if (previous < 0)
            {
                equipmentContent.alpha = 0f;
                equipmentHighlight.localPosition = position;
                for (int i = 0; i < equipmentIcons.Length; i++)
                    equipmentIcons[i].color = i == equipmentSlot ? Color.black : Color.white;
                return;
            }

            equipmentTween?.Kill();
            equipment.SetActive(true);
            equipmentTween = DOTween.Sequence()
                .Append(DOTween.To(() => equipmentContent.alpha, alpha => equipmentContent.alpha = alpha, 1f, 0.25f))
                .Append(equipmentHighlight.DOLocalMove(position, 1f / 5.5f).SetEase(Ease.InOutSine));
            for (int i = 0; i < equipmentIcons.Length; i++)
            {
                var icon = equipmentIcons[i];
                var color = i == equipmentSlot ? Color.black : Color.white;
                equipmentTween.Join(DOTween.To(() => icon.color, value => icon.color = value, color, 0.3f));
            }
            equipmentTween.AppendInterval(2.5f)
                .Append(DOTween.To(() => equipmentContent.alpha, alpha => equipmentContent.alpha = alpha, 0f, 0.25f))
                .OnComplete(() => equipment.SetActive(false));
        }

        private void OnEnable()
        {
            subscriptions.Add(state.Health.Subscribe(RenderHealth));
            subscriptions.Add(state.Weapon.Subscribe(RenderWeapon));
            subscriptions.Add(state.Resonance.Subscribe(value => resonance.text = value.ToString("0")));
            subscriptions.Add(state.Countdown.Subscribe(value => clock.text = value.HasValue
                ? $"{value.Value / 60:00}:{value.Value % 60:00}" : string.Empty));
            subscriptions.Add(state.MatchStatus.Subscribe(RenderScore));
        }

        private void RenderHealth(HealthHudValue? value)
        {
            var current = value.GetValueOrDefault();
            health.text = value.HasValue ? current.Health.ToString() : "--";
            healthBar.fillAmount = current.Fill;
            if (value.HasValue) health.color = healthBar.color = current.Color;
        }

        private void RenderWeapon(WeaponHudValue? value)
        {
            var weapon = value.GetValueOrDefault();
            bool hasAmmo = value.HasValue && !weapon.Melee;
            ammo.text = hasAmmo ? weapon.Magazine.ToString() : "--";
            reserve.text = !hasAmmo ? "--" : weapon.Infinite ? "∞" : weapon.Reserve.ToString();
            fireMode.text = value.HasValue ? weapon.FireMode : string.Empty;
        }

        private void RenderScore(MatchStatusHudValue? value)
        {
            var score = value.GetValueOrDefault();
            freeScore.alpha = value.HasValue && !score.IsWaiting && score.Mode == GameMode.FreeMatch ? 1 : 0;
            teamScore.alpha = value.HasValue && !score.IsWaiting && score.Mode == GameMode.TeamMatch ? 1 : 0;
            flagScore.alpha = value.HasValue && !score.IsWaiting && score.Mode == GameMode.CaptureMatch ? 1 : 0;
            kills.text = string.Format(GameTexts.PlayerStart, score.LeaderName);
            if (waitingForPlayers != null)
            {
                waitingForPlayers.text = score.WaitingMessage;
                waitingForPlayers.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(score.WaitingMessage));
            }
            teamOne.text = flagOne.text = score.FirstTeamScore.ToString();
            teamTwo.text = flagTwo.text = score.SecondTeamScore.ToString();
            bool roundFinished = score.Result != RoundResult.Playing;
            spawnProtection.text = score.SpawnProtection > 0 && !score.IsDead
                ? $"出生保护倒计时: <b>{score.SpawnProtection}</b>" : string.Empty;
            spawnProtection.gameObject.SetActive(score.SpawnProtection > 0 && !score.IsDead);
            if (roundFinish == null) return;
            roundFinish.SetActive(roundFinished);
            if (roundFinished)
            {
                finalTitle.text = GameTexts.FinalRounds;
                winnerText.text = score.Result == RoundResult.Draw ? "平局" : $"{score.WinnerName} {GameTexts.FinalWinner}";
                nextRoundCount.text = score.RoundBreakSeconds.ToString();
            }
            deathPanel.SetActive(score.IsDead && !roundFinished);
        }

        internal void RenderDeath(string name, int? health, string weapon, Sprite icon, int seconds)
        {
            if (deathPanel == null) return;
            killerName.text = name;
            killerHealth.text = health.HasValue ? $"HEALTH: {health}" : string.Empty;
            killerWeapon.text = weapon.ToUpperInvariant();
            killerWeaponIcon.sprite = icon;
            killerWeaponIcon.enabled = icon != null;
            killerLevelIcon.SetActive(false);
            spectating.text = $"<size=8>{GameTexts.Spectating}:</size>\n{name}";
            deathCountdown.text = seconds < 0 ? "等待下一回合复活" :
                string.Format(GameTexts.RespawnIn, Mathf.Max(0, seconds - 1));
        }

        internal void RenderSpectator(bool active)
        {
            if (spectatorContent != null && spectatorContent.activeSelf != active)
                spectatorContent.SetActive(active);
        }

        internal void ShowMatchSummary()
        {
            roundFinish?.SetActive(false);
            deathPanel?.SetActive(false);
        }

        internal void RenderPrematch(int seconds, int completions)
        {
            bool completed = observedPrematchCompletions.HasValue && observedPrematchCompletions.Value != completions;
            observedPrematchCompletions = completions;
            if (prematchContent == null || (seconds == lastPrematchTime && !completed)) return;
            bool play = seconds > 0 || completed;
            lastPrematchTime = seconds;
            if (play && prematchSource != null && prematchAudio != null)
            {
                prematchSource.clip = prematchAudio;
                prematchSource.Play();
            }
            prematchContent.SetActive(seconds > 0);
            if (seconds <= 0) return;
            prematchText.text = seconds.ToString();
            prematchContent.GetComponent<Animator>().Play("count", 0, 0);
        }

        private void OnDisable()
        {
            equipmentTween?.Kill();
            subscriptions.Clear();
        }
        private void OnDestroy() => subscriptions.Dispose();
    }
}
