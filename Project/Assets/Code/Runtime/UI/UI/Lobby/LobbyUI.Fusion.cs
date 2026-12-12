using System.Collections.Generic;
using Resonance.Domain.Networking;

namespace Resonance.UI
{
    public partial class LobbyUI
    {
        private FusionLobbyStatisticsView statistics;
        internal string FusionRegion => statistics?.Region;
        internal IReadOnlyList<NetworkRoomSummary> FusionRooms => statistics?.Rooms;
        internal int? FusionPing => statistics?.Ping;

        internal void InitializeFusion(FusionLobbyPanel controller)
        {
            fusion = controller;
            if (ServersDropdown != null) ServersDropdown.gameObject.SetActive(false);
            if (PhotonStatisticsUI == null) return;
            statistics = PhotonStatisticsUI.GetComponent<FusionLobbyStatisticsView>();
            if (statistics != null) PhotonStatisticsUI.SetActive(false);
        }

        internal void ShowFusionHome(string userId = null)
        {
            ChangeWindow(MainWindowName);
            if (statistics != null)
            {
                if (userId != null) statistics.UserId = userId;
                PhotonStatisticsUI.SetActive(true);
            }
        }

        internal void ShowFusionLogin()
        {
            if (statistics != null) PhotonStatisticsUI.SetActive(false);
            ChangeWindow("player name");
        }

        internal void SetFusionBusy(bool busy) => overAllEmptyLoading.SetActive(busy);

        internal void ShowFusionMessage(string message) => messageWindow.ShowMessage(message);

        internal void ShowRoomPassword()
        {
            PasswordLogText.text = string.Empty;
            EnterPasswordUI.SetActive(true);
        }

        internal void ShowWrongRoomPassword() => PasswordLogText.text = "Wrong room password";

        public void AutoMatch()
        {
            if (fusion != null) fusion.QuickPlay();
            else legacy.AutoMatch();
        }

        public void CreateRoom()
        {
            if (fusion != null) fusion.Host();
            else legacy.CreateRoom();
        }
    }
}
