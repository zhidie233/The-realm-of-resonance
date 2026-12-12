using UnityEngine;
using UnityEngine.UI;
using Photon.Realtime;
using Photon.Pun;
using TMPro;
using Resonance.Core;
namespace Resonance.Multiplayer
{

    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceAssembly: "Resonance.Runtime")]
    public class ReadyPlayerUI : MonoBehaviour
    {

        public TextMeshProUGUI NameText;
        public Image LevelImg;
        public Image TeamColorImg;
        public GameObject ReadyUI;
        public GameObject KickButton;
        public GameObject MasterClientUI;
        private Player ThisPlayer;
        private ReadyRoomHandler room;

        public Player GetPlayer()
        {
            return ThisPlayer;
        }

        internal void SetInfo(Player player, ReadyRoomHandler readyRoom)
        {
            ThisPlayer = player;
            room = readyRoom;
            NameText.text = string.Format(player.NickNameAndRole());
            TeamColorImg.color = player.GetPlayerTeam().GetTeamColor();
            MasterClientUI.SetActive(player.IsMasterClient);
            if (KickButton != null) { KickButton.SetActive(false); }
            UpdateState();

            LevelImg.gameObject.SetActive(false);
        }

        public void UpdateState()
        {
            ReadyUI.SetActive(room.IsPlayerReady(ThisPlayer));
        }

        public void KickThis()
        {
            if (!NetworkWrapper.IsMasterClient) return;

            PhotonNetwork.CloseConnection(ThisPlayer);
        }
    }
}
