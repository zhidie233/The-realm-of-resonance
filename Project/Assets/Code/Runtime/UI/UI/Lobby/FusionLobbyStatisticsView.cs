using System.Collections.Generic;
using Resonance.Core;
using Resonance.Domain.Networking;
using Resonance.Multiplayer.Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Resonance.UI
{
    public sealed class FusionLobbyStatisticsView : MonoBehaviour
    {
        [SerializeField] private TMP_Text rooms;
        [SerializeField] private TMP_Text online;
        [SerializeField] private TMP_Text inRooms;
        [SerializeField] private TMP_Text inLobby;
        [SerializeField] private TMP_Text ping;
        [SerializeField] private Image pingIndicator;
        private FusionLobbyStatisticsConnection connection;
        private float nextRefresh;

        internal string Region => connection?.Region;
        internal IReadOnlyList<NetworkRoomSummary> Rooms => connection?.Rooms;
        internal int? Ping { get; private set; }
        internal string UserId { get; set; }

        private void OnEnable()
        {
            nextRefresh = 0f;
            connection = new FusionLobbyStatisticsConnection(UserId);
            Render(default);
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            var stats = connection.Read(now);
            if (now < nextRefresh) return;
            nextRefresh = now + 0.5f;
            Render(stats);
        }

        private void Render((int? Rooms, int? InRooms, int? OnMaster, int? Ping, bool Retrying) stats)
        {
            Ping = stats.Ping;
            string Show(int? value) => value?.ToString() ?? "—";
            rooms.text = string.Format(GameTexts.RoomsCreated, Show(stats.Rooms));
            online.text = string.Format(GameTexts.PlayersOnline, Show(stats.InRooms + stats.OnMaster));
            inRooms.text = string.Format(GameTexts.PlayersPlaying, Show(stats.InRooms));
            inLobby.text = string.Format(GameTexts.PlayersInLobby, Show(stats.OnMaster));
            ping.text = stats.Ping?.ToString() ?? string.Empty;
            int milliseconds = stats.Ping ?? 500;
            pingIndicator.color = milliseconds <= 150 ? Color.green : milliseconds < 225 ? Color.yellow : Color.red;
            pingIndicator.fillAmount = Mathf.Clamp01(1f - milliseconds / 500f);
        }

        private void OnDisable()
        {
            connection?.Dispose();
            connection = null;
        }
    }
}
