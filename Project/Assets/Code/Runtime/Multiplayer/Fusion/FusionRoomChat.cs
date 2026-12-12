using System;
using System.Text;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    internal sealed class FusionRoomChat
    {
        private static readonly ReliableKey RequestKey = ReliableKey.FromInts(3, 0, 0, 0);
        private static readonly ReliableKey MessageKey = ReliableKey.FromInts(4, 0, 0, 0);
        private readonly NetworkRunner runner;
        private readonly FusionRunnerMatchRules binding;

        [Serializable]
        private sealed class ChatMessage
        {
            public string Sender;
            public string Text;
            public bool Team;
        }

        internal Func<PlayerRef, (string Name, int Team)> ResolvePlayer { get; set; }
        internal event Action<string, string, bool> MessageReceived;

        internal FusionRoomChat(NetworkRunner runner, NetworkEvents events, FusionRunnerMatchRules binding)
        {
            this.runner = runner;
            this.binding = binding;
            events.OnReliableData ??= new NetworkEvents.ReliableDataEvent();
            events.OnReliableData.AddListener((_, player, key, bytes) => Receive(player, key, bytes));
        }

        internal void Send(string text, bool team)
        {
            if (string.IsNullOrEmpty(text) || !runner.IsRunning) return;
            var message = new ChatMessage { Text = text, Team = team };
            if (runner.IsServer || runner.GameMode == GameMode.Single)
                Publish(runner.LocalPlayer, message);
            else
                runner.SendReliableDataToServer(RequestKey, Encode(message));
        }

        private void Receive(PlayerRef sender, ReliableKey key, byte[] bytes)
        {
            if (bytes.Length == 0 || (key != RequestKey && key != MessageKey)) return;
            ChatMessage message;
            try
            {
                message = JsonUtility.FromJson<ChatMessage>(Encoding.UTF8.GetString(bytes));
            }
            catch (ArgumentException)
            {
                return;
            }
            if (message == null || string.IsNullOrEmpty(message.Text)) return;
            if (runner.IsServer && key == RequestKey) Publish(sender, message);
            else if (!runner.IsServer && key == MessageKey) Deliver(message);
        }

        private void Publish(PlayerRef sender, ChatMessage message)
        {
            if (ResolvePlayer == null) return;
            var senderInfo = GetPlayer(sender);
            message.Sender = string.IsNullOrEmpty(senderInfo.Name) ? $"Player {sender.PlayerId}" : senderInfo.Name;
            var bytes = Encode(message);
            foreach (var player in runner.CommittedPlayers)
            {
                if (message.Team && GetPlayer(player).Team != senderInfo.Team) continue;
                if (player == runner.LocalPlayer)
                    Deliver(message);
                else
                    runner.SendReliableDataToPlayer(player, MessageKey, bytes);
            }
        }

        private (string Name, int Team) GetPlayer(PlayerRef player)
        {
            var identity = ResolvePlayer(player);
            if (identity.Name != null || binding.ReadyRoom == null) return identity;
            return binding.ReadyRoom.GetChatIdentity(player);
        }

        private void Deliver(ChatMessage message) => MessageReceived?.Invoke(message.Sender, message.Text, message.Team);
        private static byte[] Encode(ChatMessage message) => Encoding.UTF8.GetBytes(JsonUtility.ToJson(message));
    }
}
