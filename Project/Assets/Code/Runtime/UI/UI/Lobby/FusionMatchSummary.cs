using System;
using Resonance.Core;
using Resonance.Foundation;
using Resonance.Multiplayer;
using Resonance.Multiplayer.Fusion;
using TMPro;
using UnityEngine;

namespace Resonance.UI
{
    public sealed class FusionMatchSummary : MonoBehaviour
    {
        [SerializeField] private TMP_Text PlayerNameText;
        [SerializeField] private TMP_Text KillsText;
        [SerializeField] private TMP_Text DeathsText;
        [SerializeField] private TMP_Text ScoreText;
        [SerializeField] private TMP_Text KDRText;
        [SerializeField] private TMP_Text TimePlayedText;
        [SerializeField] private TMP_Text WinScoreText;
        [SerializeField] private TMP_Text HeadshotsText;
        [SerializeField] private TMP_Text TotalScoreText;
        [SerializeField] private GameObject Content;
        private Action leave;

        internal void Bind(Action goToLobby) => leave = goToLobby;

        internal void Collect(FusionSandboxActor actor, int timePlayed, bool winner, ProjectConfigRoot config)
        {
            int kills = actor.SummaryKills;
            int deaths = actor.Deaths;
            int kd = kills <= 0 ? -deaths : deaths > 0 ? kills / deaths : kills;
            int score = actor.ScoringKills * config.matchScore.KillReward + actor.ObjectiveScore;
            int scorePerTime = timePlayed * config.matchScore.PerMinuteScore;
            int winScore = winner ? config.matchScore.WinMatchReward : 0;
            int headshotBonus = actor.ScoringHeadshots * config.matchScore.HeadshotExtraReward;
            int total = score + winScore + scorePerTime + headshotBonus;
            PlayerNameText.text = actor.DisplayName;
            KillsText.text = string.Format("{0}: <b>{1}</b>", GameTexts.Kills.ToUpper(), kills);
            DeathsText.text = string.Format("{0}: <b>{1}</b>", GameTexts.Deaths.ToUpper(), deaths);
            ScoreText.text = string.Format("{0}: <b>{1}</b>", GameTexts.Score.ToUpper(), score);
            WinScoreText.text = string.Format(GameTexts.WinMatch, winScore);
            KDRText.text = string.Format("{0}\n<size=10>KDR</size>", kd);
            TimePlayedText.text = string.Format("{0} <b>{1}</b> +{2}", GameTexts.TimePlayed.ToUpper(),
                StringHelpers.GetTimeFormat((float)timePlayed / 60, timePlayed), scorePerTime);
            HeadshotsText.text = string.Format("{0} <b>{1}</b> +{2}", GameTexts.HeadShot.ToUpper(), actor.Headshots, headshotBonus);
            TotalScoreText.text = string.Format("{0}\n<size=9>{1}</size>", total, GameTexts.TotalScore.ToUpper());
            string key = NetProtocol.GetUniqueKeyForPlayer("score", actor.DisplayName);
            PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) + total);
        }

        internal void Show()
        {
            if (Content.activeSelf) return;
            Content.SetActive(true);
            GameCursor.SetLocked(false);
            Invoke(nameof(GoToLobby), 60f);
        }

        public void GoToLobby()
        {
            CancelInvoke();
            leave?.Invoke();
        }
    }
}
