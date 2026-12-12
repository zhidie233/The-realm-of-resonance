using System;
using System.Collections.Generic;
using Resonance.Core;
using Resonance.Domain.Networking;
using Resonance.Foundation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Resonance.UI
{
    public sealed class FusionReadyRoomView : MonoBehaviour
    {
        [SerializeField] private GameObject Content;
        [SerializeField] private FusionReadyRoomPlayer ReadyPlayerPrefab;
        [SerializeField] private GameObject LoadingMapUI;
        [SerializeField] private GameObject StartScreen;
        [SerializeField] private GameObject waitingRequiredPlayersUI;
        [SerializeField] private RectTransform PlayerListPanel;
        [SerializeField] private TMP_Text RoomNameText;
        [SerializeField] private TMP_Text MapNameText;
        [SerializeField] private TMP_Text GameModeText;
        [SerializeField] private TMP_Text TimeText;
        [SerializeField] private TMP_Text GoalText;
        [SerializeField] private TMP_Text BotsText;
        [SerializeField] private TMP_Text PlayerCountText;
        [SerializeField] private Image MapPreview;
        [SerializeField] private RectTransform[] PlayerListHeaders;
        [SerializeField] private Button[] readyButtons;

        private readonly List<FusionReadyRoomPlayer> rows = new List<FusionReadyRoomPlayer>();
        private GameModeSettings mode;
        private Action toggleReady;
        private Action start;
        private Action spectate;
        private Action leave;

        internal void ShowRoom(string roomName, MapInfo map, GameModeSettings gameMode, int duration, int goal, bool bots,
            Action toggle, Action begin, Action watch, Action exit)
        {
            toggleReady = toggle;
            start = begin;
            spectate = watch;
            leave = exit;
            mode = gameMode;
            RoomNameText.text = roomName.ToUpper();
            MapPreview.sprite = map.Preview;
            MapNameText.text = map.ShowName.ToUpper();
            GameModeText.text = gameMode.ModeName.ToUpper();
            TimeText.text = (duration / 60) + ":00";
            BotsText.text = string.Format("BOTS: {0}", bots ? "ON" : "OFF");
            string goalName = gameMode.GoalName.ToUpper();
            GoalText.text = goal == 0 ? goalName : $"{goal} {goalName}";
            Content.SetActive(true);
            StartScreen.SetActive(true);
        }

        internal void ShowPlayers(ReadyRoomPlayer[] players, int localId, bool isHost, int capacity, int participantCount)
        {
            ClearRows();
            bool oneTeam = mode.gameMode == GameMode.FreeMatch;
            foreach (var header in PlayerListHeaders) header.gameObject.SetActive(!oneTeam);
            bool localReady = false;
            int spectators = 0;
            foreach (var player in players)
            {
                if (player.PlayerId == localId) localReady = player.IsReady;
                if (player.Team == Team.None) spectators++;
                if (oneTeam || player.Team == Team.Team1) AddReadyRow(player);
            }
            if (!oneTeam)
            {
                PlayerListHeaders[1].SetAsLastSibling();
                foreach (var player in players)
                    if (player.Team == Team.Team2) AddReadyRow(player);
            }

            int required = mode.MinPlayersToStart;
            readyButtons[0].gameObject.SetActive(isHost);
            readyButtons[0].interactable = participantCount >= required;
            readyButtons[1].gameObject.SetActive(!isHost);
            readyButtons[1].GetComponentInChildren<TMP_Text>().text = localReady ? "取消" : "准备";
            waitingRequiredPlayersUI.SetActive(participantCount < required);
            PlayerCountText.text = required > 1
                ? string.Format("{0} OF {2} PLAYERS ({1} MAX)", participantCount, capacity, required)
                : string.Format("{0} PLAYERS ({1} MAX)", participantCount, capacity);
            if (spectators > 0) PlayerCountText.text += $" 观战 {spectators}";
        }

        internal void ShowLoadingScreen(bool show) => LoadingMapUI.SetActive(show);

        internal void HideRoom()
        {
            ShowLoadingScreen(false);
            StartScreen.SetActive(false);
            Content.SetActive(false);
            ClearRows();
            toggleReady = start = spectate = leave = null;
        }

        public void SetLocalReady() => toggleReady?.Invoke();
        public void MasterStartTheGame() => start?.Invoke();
        public void EnterAsSpectator() => LobbyUI.ShowConfirmationWindow(GameTexts.EnterAsSpectator, spectate);
        public void LeaveRoom() => LobbyUI.ShowConfirmationWindow(GameTexts.LeaveRoomConfirmation, leave);

        private void AddReadyRow(ReadyRoomPlayer player)
        {
            var row = Instantiate(ReadyPlayerPrefab, PlayerListPanel, false);
            row.SetInfo(player);
            row.gameObject.SetActive(true);
            rows.Add(row);
        }

        private void ClearRows()
        {
            foreach (var row in rows)
            {
                row.gameObject.SetActive(false);
                Destroy(row.gameObject);
            }
            rows.Clear();
        }
    }
}
