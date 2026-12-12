using Photon.Realtime;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Multiplayer;
using Resonance.UI;
namespace Resonance.Match
{

    public class TeamDeathMatchMode : NetworkActorBehaviour, IGameMode
    {

        void Awake()
        {
            if (!NetworkWrapper.IsConnected)
                return;

            Initialize();
        }

        public void Initialize()
        {
            if (GameController.Instance.IsGameMode(GameMode.TeamMatch, this))
            {
                GameController.Instance.SetGameState(MatchState.Starting);
                TeamDeathMatchUI.Instance.ShowUp();
            }
            else
            {
                TeamDeathMatchUI.Instance.Hide();
            }
        }

        public void OnFinishTime(bool gameOver)
        {
            string finalText = "";
            if(!NetworkWrapper.OfflineMode && GetWinnerTeam() != Team.None)
            {
                finalText = GetWinnerTeam().GetTeamName();
            }
            else
            {
                finalText = GameTexts.NoOneWonName;
            }

            RoundFinishScreen.Instance?.Show(finalText);
        }

        public void OnLocalPlayerKill()
        {
            NetworkWrapper.CurrentRoom.SetTeamScore(NetworkWrapper.LocalPlayer.GetPlayerTeam());
        }

        public void OnLocalPoint(int points, Team team)
        {
            NetworkWrapper.CurrentRoom.SetTeamScore(team);
        }

        public void OnTeamScoresChanged(int team1, int team2)
        {
            TeamDeathMatchUI.Instance.SetScores(team1, team2);
            CheckScores(team1, team2);
        }

        public void OnOtherPlayerLeave(int participantId)
        {   
        }

        public void OnOtherPlayerEnter(int participantId)
        {       
        }

        public void OnLocalPlayerDeath()
        { 
        }

        public bool isLocalPlayerWinner
        {
            get
            {         
                return GetWinnerTeam() == NetworkWrapper.LocalPlayer.GetPlayerTeam();
            }
        }

        public Team GetWinnerTeam()
        {
            int team1 = NetworkWrapper.CurrentRoom.GetRoomScore(Team.Team1);
            int team2 = NetworkWrapper.CurrentRoom.GetRoomScore(Team.Team2);

            Team winner = Team.None;
            if (team1 > team2) { winner = Team.Team1; }
            else if (team1 < team2) { winner = Team.Team2; }
            else { winner = Team.None; }
            return winner;
        }

        void CheckScores(int team1, int team2)
        {
            if (NetworkWrapper.OfflineMode || !RoomSettings.Instance.RoomInfoFetched) return;

            if (team1 >= RoomSettings.Instance.GameGoal)
            {
                MatchTimeManager.Instance.FinishRound();
                return;
            }
            if (team2 >= RoomSettings.Instance.GameGoal)
            {
                MatchTimeManager.Instance.FinishRound();
            }
        }
    }
}
