using Resonance.Foundation;
namespace Resonance.Core
{

    public interface IGameMode 
    {
        void Initialize();
        void OnFinishTime(bool gameOver);
        void OnLocalPoint(int points, Team teamToAddPoint);
        void OnLocalPlayerKill();
        void OnLocalPlayerDeath();
        void OnOtherPlayerEnter(int participantId);
        void OnOtherPlayerLeave(int participantId);
        void OnTeamScoresChanged(int team1, int team2);
        bool isLocalPlayerWinner { get; }
    }
}
