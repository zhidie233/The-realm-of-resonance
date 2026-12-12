using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using System.Collections.Generic;
using Photon.Realtime;
using System;
using UnityEngine.UI;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Linq;
using Resonance.Foundation;
using Resonance.Multiplayer;
namespace Resonance.Core
{
    public static partial class ExtensionMethods
    {
        public static void PostScore(this Player player, int ScoreToAdd = 0)
        {
            int current = player.GetPlayerScore();
            current = current + ScoreToAdd;
            Hashtable score = new Hashtable();
            score[NetProtocol.ScoreKey] = current;
            player.SetCustomProperties(score);
        }
        public static int GetPlayerScore(this Player player)
        {
            int s = 0;

            if (player.CustomProperties.ContainsKey(NetProtocol.ScoreKey))
            {
                s = (int)player.CustomProperties[NetProtocol.ScoreKey];
                return s;
            }

            return s;
        }

        public static int GetKills(this Player p)
        {
            int k = 0;
            if (p.CustomProperties.ContainsKey(NetProtocol.KillsKey))
            {
                k = (int)p.CustomProperties[NetProtocol.KillsKey];
                return k;
            }
            return k;
        }

        public static int GetDeaths(this Player p)
        {
            int d = 0;
            if (p.CustomProperties.ContainsKey(NetProtocol.DeathsKey))
            {
                d = (int)p.CustomProperties[NetProtocol.DeathsKey];
                return d;
            }
            return d;
        }

        public static void PostKill(this Player p, int kills)
        {
            int current = p.GetKills();
            current = current + kills;
            Hashtable score = new Hashtable();
            score[NetProtocol.KillsKey] = current;
            p.SetCustomProperties(score);
        }

        public static void PostDeaths(this Player p, int deaths)
        {
            int current = p.GetDeaths();
            current = current + deaths;
            Hashtable score = new Hashtable();
            score[NetProtocol.DeathsKey] = current;
            p.SetCustomProperties(score);
        }
        public static int GetRoomScore(this Room room, Team team)
        {
            object teamId;
            if (team == Team.Team1)
            {
                if (room.CustomProperties.TryGetValue(NetProtocol.Team1Score, out teamId))
                {
                    return (int)teamId;
                }
            } else if (team == Team.Team2)
            {
                if (room.CustomProperties.TryGetValue(NetProtocol.Team2Score, out teamId))
                {
                    return (int)teamId;
                }
            }

            return 0;
        }
        public static void SetTeamScore(this Room r, Team t, int scoreToAdd = 1)
        {
            if (t == Team.None) return;

            int score = 0;
            score = r.GetRoomScore(t);
            score += scoreToAdd;
            string key = (t == Team.Team1) ? NetProtocol.Team1Score : NetProtocol.Team2Score;
            Hashtable h = new Hashtable();
            h.Add(key, score);
            r.SetCustomProperties(h);
        }
    }
}
