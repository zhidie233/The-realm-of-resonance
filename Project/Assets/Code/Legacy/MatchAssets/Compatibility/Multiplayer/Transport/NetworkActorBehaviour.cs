using UnityEngine;
using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using Resonance.Foundation;
using Resonance.Multiplayer;
namespace Resonance.Core
{

    public class NetworkActorBehaviour : MonoBehaviourPun {

        protected GameMode mGameMode = GameMode.FreeMatch;
        private List<Player> PlayerList = new List<Player>();
        private bool GameModeDownloaded = false;

        public bool isRoomReady
        {
            get { return (PhotonNetwork.IsConnected && PhotonNetwork.InRoom); }
        }
        public GameObject FindPlayerRoot(int view)
        {
            PhotonView _view = PhotonView.Find(view);
            if (_view != null)
            {
                return _view.gameObject;
            }
            else
            {
                return null;
            }
        }
        public PhotonView FindPlayerView(int view)
        {
            PhotonView _view = PhotonView.Find(view);

            if (_view != null)
            {
                return _view;
            }
            else
            {
                return null;
            }
        }

        public void CheckViewAllocation()
        {
            if (PhotonNetwork.IsMasterClient && photonView.ViewID <= 0)
            {
                PhotonNetwork.AllocateRoomViewID(photonView);
            }
        }

        public PhotonView GetPhotonView(GameObject go)
        {
            PhotonView view = go.GetComponent<PhotonView>();
            if (view == null)
            {
                view = go.GetComponentInChildren<PhotonView>();
            }
            return view;
        }
        public Transform Root
        {
            get
            {
                return transform.root;
            }
        }

        public Transform Parent
        {
            get
            {
                return transform.parent;
            }
        }
        public bool isMine
        {
            get
            {
                return photonView.IsMine;
            }
        }
        public bool isConnected
        {
            get
            {
                return PhotonNetwork.IsConnected;
            }
        }

        public GameObject FindPhotonPlayer(Player p)
        {
            GameObject player = GameObject.Find(p.NickName);
            if (player == null)
            {
                return null;
            }
              return player;
        }
        public string GetTeam(Player p)
        {
            if (p == null || !isConnected)
                return null;

                return (string)p.CustomProperties[NetProtocol.TeamKey];
        }
        public Team GetTeamEnum(Player p)
        {
            if (p == null || !isConnected)
                return Team.All;

            string t = (string)p.CustomProperties[NetProtocol.TeamKey];

            switch (t)
            {
                case "Team2":
                    return Team.Team2;
                case "Team1":
                    return Team.Team1;
            }
            return Team.All;
        }
        public GameMode GetGameMode
        {
            get
            {
                if (!isConnected || !PhotonNetwork.InRoom)
                    return GameMode.FreeMatch;

                if (!GameModeDownloaded)
                {
                    GameMode[] result = (GameMode[])System.Enum.GetValues(typeof(GameMode));
                    string gm = (string)PhotonNetwork.CurrentRoom.CustomProperties[NetProtocol.GameModeKey];
                    for (int i = 0; i < result.Length; i++)
                    {
                        if (result[i].ToString() == gm)
                        {
                            mGameMode = result[i];
                            GameModeDownloaded = true;
                            break;
                        }
                    }
                }

                return mGameMode;
            }
        }
        public GameMode GetGameModeUpdated
        {
            get
            {
                if (!isConnected || !PhotonNetwork.InRoom)
                    return GameMode.FreeMatch;

                GameMode[] result = (GameMode[])System.Enum.GetValues(typeof(GameMode));
                string gm = (string)PhotonNetwork.CurrentRoom.CustomProperties[NetProtocol.GameModeKey];
                for (int i = 0; i < result.Length; i++)
                {
                    if (result[i].ToString() == gm)
                    {
                        return result[i];
                    }
                }
                return mGameMode;
            }
        }

        public string LocalName
        {
            get
            {
                if (PhotonNetwork.LocalPlayer != null && isConnected)
                {
                    return PhotonNetwork.LocalPlayer.NickName;
                }
                else
                {
                    return "None";
                }
            }
        }
        public List<Player> GetPlayersInTeam(string team)
        {
            PlayerList.Clear();
            PlayerList = new List<Player>();

            Player[] players = PhotonNetwork.PlayerList;
            for (int i = 0; i < players.Length; i++)
            {
                if ((string)players[i].CustomProperties[NetProtocol.TeamKey] == team)
                {
                    PlayerList.Add(players[i]);
                }
            }
            return PlayerList;
        }
        public bool isOneTeamMode
        {
            get
            {
                bool b = false;
                GameMode m = GetGameMode;
                if (m == GameMode.FreeMatch) { b = true; }
                return b;
            }
        }
        public bool isOneTeamModeUpdate
        {
            get
            {
                bool b = false;
                GameMode m = GetGameModeUpdated;
                if (m == GameMode.FreeMatch) { b = true; }
                return b;
            }
        }

        public Player LocalPlayer => PhotonNetwork.LocalPlayer;
    }
}
