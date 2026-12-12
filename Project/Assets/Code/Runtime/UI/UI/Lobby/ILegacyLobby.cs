namespace Resonance.UI
{
    internal interface ILegacyLobby
    {
        bool ShowStatistics { get; }
        string CachePlayerName { get; set; }

        int CheckPlayerName(string name);
        void SetPlayerName(string name);
        bool EnterPassword(string password);
        bool SetRoomPassword(string password);
        void ConnectToServerRegion(int region, bool initialConnection = false);
        void LoadLocalLevel(string level);
        void ShowMenu();
        void SignOut();
        void SetRememberMe(bool value);
        void ApplySavedLobbyState();
        void ApplyBackgroundVolume(float volume);
        void SetRegionDropdown();
        void AutoMatch();
        void CreateRoom();
    }
}
