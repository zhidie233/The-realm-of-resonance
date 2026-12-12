using Cysharp.Threading.Tasks;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Bots;
using Resonance.Match;
using Resonance.World;
using Resonance.UI;
namespace Resonance.Multiplayer
{
    public partial class GameController
    {
        public void OnRemoteActorChange(RemoteActorStateData data)
        {
            int id = OthersActorsInScene.FindIndex(x => x.Name == data.PlayerName);
            if (id != -1)
            {
                if (data.IsAlive)
                {
                    if (data.GameActor != null)
                    {
                        OthersActorsInScene[id] = data.GameActor;
                    }
                    else
                    {
                        OthersActorsInScene[id].isAlive = data.IsAlive;
                    }
                    OthersActorsInScene[id].EntityId = data.NetworkEntityId;
                }
                else
                {
                    if (OthersActorsInScene[id].Actor == null)
                    {
                        OthersActorsInScene[id].isAlive = false;
                    }
                }
            }
            else
            {
                if (data.IsAlive)
                {
                    if (data.GameActor == null) { Debug.LogWarning($"玩家 {data.PlayerName} 的 Actor 数据尚未构建。"); return; }
                    if (data.GameActor.ActorViewID == 0) data.GameActor.BindPunView(data.GameActor.GetPunView());
                    OthersActorsInScene.Add(data.GameActor);
                }
            }
        }
        public void RegisterGamePlayer(GamePlayer newPlayer, bool force = false)
        {
            if (OthersActorsInScene.Exists(x => x.Name == newPlayer.Name) && !force) return;
            int index = OthersActorsInScene.FindIndex(x => x.Name == newPlayer.Name);
            if (index == -1)
            {
                OthersActorsInScene.Add(newPlayer);
            }
            else
            {
                OthersActorsInScene[index] = newPlayer;
            }
        }
        public Transform FindActor(int ViewID)
        {
            for (int i = 0; i < OthersActorsInScene.Count; i++)
            {
                if (OthersActorsInScene[i].ActorViewID == ViewID && OthersActorsInScene[i].Actor != null)
                {
                    return OthersActorsInScene[i].Actor;
                }
            }
            if (LocalPlayer != null && LocalPlayer.GetPhotonView().ViewID == ViewID) { return LocalPlayer.transform; }
            return null;
        }
        public Transform FindActor(Player player)
        {
            if (player == null) return null;
            for (int i = 0; i < OthersActorsInScene.Count; i++)
            {
                if (OthersActorsInScene[i].GetPunView()?.Owner?.ActorNumber == player.ActorNumber)
                {
                    return OthersActorsInScene[i].Actor;
                }
            }
            if (LocalPlayer != null && LocalPlayer.GetPhotonView().Owner.ActorNumber == player.ActorNumber) { return LocalPlayer.transform; }
            return null;
        }
        public GamePlayer FindActor(string actorName)
        {
            for (int i = 0; i < OthersActorsInScene.Count; i++)
            {
                if (OthersActorsInScene[i].Actor != null && OthersActorsInScene[i].Actor.name == actorName)
                {
                    return OthersActorsInScene[i];
                }
            }
            if (LocalPlayer != null && LocalPlayer.GetPhotonView().Owner.NickName == actorName) { return LocalActor; }
            return null;
        }
        public GamePlayer GetGameActor(int viewID)
        {
            if (LocalActor.ActorViewID == viewID) { return LocalActor; }
            for (int i = 0; i < OthersActorsInScene.Count; i++)
            {
                if (OthersActorsInScene[i].ActorViewID == viewID)
                {
                    return OthersActorsInScene[i];
                }
            }
            return null;
        }
        public GamePlayer GetGamePlayer(string nickName)
        {
            GamePlayer player = OthersActorsInScene.Find(x => x.Name == nickName);
            if (player == null && nickName == LocalName)
            {
                player = LocalActor;
            }
            return player;
        }
        public GamePlayer[] GetGamePlayerInTeam(Team team, bool registeredActorsOnly = true)
        {
            List<GamePlayer> list = new List<GamePlayer>();
            if (registeredActorsOnly)
            {
                for (int i = 0; i < OthersActorsInScene.Count; i++)
                {
                    if (OthersActorsInScene[i].Team == team)
                    {
                        list.Add(OthersActorsInScene[i]);
                    }
                }
                if (LocalActor.Team == team) list.Add(LocalActor);
            }
            else
            {
            }
            return list.ToArray();
        }
        public List<GamePlayer> GetNonTeamMatePlayers(bool includeBots = true)
        {
            Team playerTeam = NetworkWrapper.LocalPlayer.GetPlayerTeam();
            List<GamePlayer> list = new List<GamePlayer>();
            bool oneTeamMode = isOneTeamMode;
            for (int i = 0; i < OthersActorsInScene.Count; i++)
            {
                if (oneTeamMode)
                {
                    if (OthersActorsInScene[i].Team == Team.All && OthersActorsInScene[i].Actor != LocalActor.Actor)
                    {
                        list.Add(OthersActorsInScene[i]);
                    }
                }
                else
                {
                    if (OthersActorsInScene[i].Team != playerTeam)
                    {
                        if (OthersActorsInScene[i].isRealPlayer) { list.Add(OthersActorsInScene[i]); }
                        else if (includeBots) { list.Add(OthersActorsInScene[i]); }
                    }
                }
            }
            return list;
        }
    }
}
