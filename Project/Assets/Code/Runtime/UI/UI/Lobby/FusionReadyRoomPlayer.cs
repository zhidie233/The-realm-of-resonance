using Resonance.Core;
using Resonance.Domain.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Resonance.UI
{
    public sealed class FusionReadyRoomPlayer : MonoBehaviour
    {
        [SerializeField] private TMP_Text NameText;
        [SerializeField] private Image LevelImg;
        [SerializeField] private Image TeamColorImg;
        [SerializeField] private GameObject ReadyUI;
        [SerializeField] private GameObject KickButton;
        [SerializeField] private GameObject MasterClientUI;

        internal void SetInfo(ReadyRoomPlayer player)
        {
            NameText.text = player.Nickname;
            TeamColorImg.color = player.Team.GetTeamColor();
            MasterClientUI.SetActive(player.IsHost);
            ReadyUI.SetActive(player.IsReady);
            if (KickButton != null) KickButton.SetActive(false);
            LevelImg.gameObject.SetActive(false);
        }
    }
}
