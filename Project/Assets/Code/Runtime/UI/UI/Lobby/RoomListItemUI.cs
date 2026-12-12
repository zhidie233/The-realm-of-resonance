using System;
using UnityEngine;
using TMPro;

namespace Resonance.UI
{
    public class RoomListItemUI : MonoBehaviour
    {
        public TextMeshProUGUI RoomNameText;
        public TextMeshProUGUI MapNameText;
        public TextMeshProUGUI PlayersText;
        public TextMeshProUGUI GameModeText;
        public TextMeshProUGUI PingText;
        [SerializeField] private TextMeshProUGUI MaxKillText;
        public GameObject JoinButton;
        public GameObject FullText;
        [SerializeField] private GameObject PrivateUI;
        private Action joinRoom;

        internal void Render(LobbyRoomRow row)
        {
            var room = row.Room;
            RoomNameText.text = room.Name;
            PlayersText.text = $"{room.Players}/{room.Capacity}";
            MapNameText.text = row.Map;
            GameModeText.text = row.Mode;
            PingText.text = row.Ping;
            MaxKillText.text = row.Goal;
            PrivateUI.SetActive(row.RequiresPassword);
            bool available = room.CanJoin;
            JoinButton.SetActive(available);
            FullText.SetActive(!available);
            joinRoom = row.Join;
        }

        public void JoinRoom() => joinRoom();
    }
}
