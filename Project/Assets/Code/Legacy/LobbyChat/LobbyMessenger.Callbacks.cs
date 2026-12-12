using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Photon.Chat;
namespace Resonance.Multiplayer
{
    public partial class LobbyMessenger
    {
        public void DebugReturn(ExitGames.Client.Photon.DebugLevel level, string message)
        {
            if (level == ExitGames.Client.Photon.DebugLevel.ERROR)
            {
                UnityEngine.Debug.LogError(message);
            }
            else if (level == ExitGames.Client.Photon.DebugLevel.WARNING)
            {
                UnityEngine.Debug.LogWarning(message);
            }
            else
            {
            }
        }

        public void OnConnected()
        {
            if (this.ChannelsToJoinOnConnect != null && this.ChannelsToJoinOnConnect.Length > 0)
            {
                this.chatClient.Subscribe(this.ChannelsToJoinOnConnect, this.HistoryLengthToFetch);
            }

            UserIdText.text = "Connected as " + chatClient.UserId;
            ChatRoot.SetActive(true);
            this.ChatPanel.gameObject.SetActive(true);
            this.chatClient.SetOnlineStatus(ChatUserStatus.Online);
            ChannelText.text = selectedChannelName.ToUpper();
            ChatButton.SetActive(true);
            this.chatClient.SetOnlineStatus(ChatUserStatus.Online);
        }
        public void OnDisconnected()
        {
        }
        public void OnChatStateChange(ChatState state)
        {
            this.StateText.text = state.ToString();
        }
        public void OnSubscribed(string[] channels, bool[] results)
        {
            foreach (string channel in channels)
            {
                this.chatClient.PublishMessage(channel, "says 'hi'.");
            }
            ShowChannel(channels[0]);
        }
        private void InstantiateChannelButton(string channelName)
        {
            if (this.channelToggles.ContainsKey(channelName))
            {
                return;
            }
        }
        public void OnUnsubscribed(string[] channels)
        {
            foreach (string channelName in channels)
            {
                if (this.channelToggles.ContainsKey(channelName))
                {
                    Toggle t = this.channelToggles[channelName];
                    Destroy(t.gameObject);
                    this.channelToggles.Remove(channelName);
                    if (channelName == selectedChannelName && channelToggles.Count > 0)
                    {
                        IEnumerator<KeyValuePair<string, Toggle>> firstEntry = channelToggles.GetEnumerator();
                        firstEntry.MoveNext();
                        ShowChannel(firstEntry.Current.Key);
                        firstEntry.Current.Value.isOn = true;
                    }
                }
                else
                {
                }
            }
        }
        public void OnGetMessages(string channelName, string[] senders, object[] messages)
        {
            if (channelName.Equals(this.selectedChannelName))
            {
                ShowChannel(this.selectedChannelName);
            }
        }
        public void OnPrivateMessage(string sender, object message, string channelName)
        {
            this.InstantiateChannelButton(channelName);
            byte[] msgBytes = message as byte[];
            if (msgBytes != null)
            {
            }
            if (this.selectedChannelName.Equals(channelName))
            {
                ShowChannel(channelName);
            }
        }
        public void OnStatusUpdate(string user, int status, bool gotMessage, object message)
        {
            Debug.LogWarning("状态：" + string.Format("{0} 为 {1}，消息：{2}", user, status, message));
        }
        public void AddMessageToSelectedChannel(string msg)
        {
            ChatChannel channel = null;
            bool found = this.chatClient.TryGetChannel(this.selectedChannelName, out channel);
            if (!found)
            {
                return;
            }
            if (channel != null)
            {
                channel.Add("Bot", msg, 0);
            }
        }
        public void ShowChannel(string channelName)
        {
            if (string.IsNullOrEmpty(channelName))
            {
                return;
            }
            ChatChannel channel = null;
            bool found = this.chatClient.TryGetChannel(channelName, out channel);
            if (!found)
            {
                return;
            }
            this.selectedChannelName = channelName;
            ChannelText.text = selectedChannelName.ToUpper();
            this.CurrentChannelText.text = channel.ToStringMessages();
            foreach (KeyValuePair<string, Toggle> pair in channelToggles)
            {
                pair.Value.isOn = pair.Key == channelName ? true : false;
            }
        }
        public void OnUserSubscribed(string channel, string user)
        {     
        }
        public void OnUserUnsubscribed(string channel, string user)
        {     
        }
    }
}
