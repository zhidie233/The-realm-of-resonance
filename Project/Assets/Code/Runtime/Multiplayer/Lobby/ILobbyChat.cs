namespace Resonance.Multiplayer
{
    public interface ILobbyChat
    {
        void Connect(string appId, string version, string userId);
        void Disconnect();
    }
}
