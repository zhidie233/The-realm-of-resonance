using Resonance.Multiplayer.Fusion;
using TMPro;
using UnityEngine;

namespace Resonance.UI
{
    public sealed class FusionScoreboardRow : MonoBehaviour
    {
        [SerializeField] private TMP_Text playerName;
        [SerializeField] private TMP_Text kills;
        [SerializeField] private TMP_Text deaths;
        [SerializeField] private TMP_Text score;
        [SerializeField] private GameObject highlight;

        internal static int GetScore(FusionSandboxActor actor, int killReward, int headshotBonus) =>
            actor.ScoringKills * killReward + actor.ObjectiveScore + actor.ScoringHeadshots * headshotBonus;

        internal void Render(FusionSandboxActor actor, bool local, int points)
        {
            playerName.text = actor.DisplayName;
            kills.text = actor.Kills.ToString();
            deaths.text = actor.Deaths.ToString();
            score.text = points.ToString();
            if (highlight != null) highlight.SetActive(local);
        }
    }
}
