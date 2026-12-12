using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Resonance.Core;
using Resonance.Domain.Networking;

namespace Resonance.UI
{
    internal readonly struct LobbyRoomRow
    {
        internal readonly NetworkRoomSummary Room;
        internal readonly string Map;
        internal readonly string Mode;
        internal readonly string Goal;
        internal readonly string Ping;
        internal readonly bool RequiresPassword;
        internal readonly Action Join;

        internal LobbyRoomRow(NetworkRoomSummary room, Action join, string map = "", string mode = "",
            string goal = "", string ping = "", bool requiresPassword = false)
        {
            Room = room;
            Map = map;
            Mode = mode;
            Goal = goal;
            Ping = ping;
            RequiresPassword = requiresPassword;
            Join = join;
        }
    }

    public class LobbyRoomList : MonoBehaviour
    {
        public ListLayoutHelper roomListHandler;
        [SerializeField] private TextMeshProUGUI NoRoomText;

        private readonly List<RoomListItemUI> rows = new List<RoomListItemUI>();

        internal void Render(IReadOnlyList<LobbyRoomRow> rooms)
        {
            NoRoomText.text = rooms.Count == 0 ? GameTexts.NoRoomsCreated : string.Empty;
            for (int index = 0; index < rooms.Count; index++)
            {
                if (index == rows.Count)
                {
                    var instance = Instantiate(roomListHandler.Prefab, roomListHandler.Panel, false);
                    rows.Add(instance.GetComponent<RoomListItemUI>());
                }
                var row = rows[index];
                row.Render(rooms[index]);
                row.gameObject.SetActive(true);
            }
            for (int index = rooms.Count; index < rows.Count; index++)
                rows[index].gameObject.SetActive(false);
        }
    }
}
