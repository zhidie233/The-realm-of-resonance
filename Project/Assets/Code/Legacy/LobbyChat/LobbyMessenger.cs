using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Scripting.APIUpdating;
using Photon.Chat;
using TMPro;
using Resonance.Core;
namespace Resonance.Multiplayer
{

    [MovedFrom(true, sourceNamespace: "Resonance.Multiplayer", sourceAssembly: "Resonance.Runtime")]
    public partial class LobbyMessenger : MonoBehaviour, IChatClientListener, ILobbyChat
    {

        [Header("Settings")]
        public string[] ChannelsToJoinOnConnect;
        public int HistoryLengthToFetch;
        private string selectedChannelName = "";
        public bool ShowState = true;

        [Header("References")]
        public GameObject ChatRoot;
        public GameObject ChatButton;
        public RectTransform ChatPanel;
        public TMP_InputField InputFieldChat;
        public TextMeshProUGUI CurrentChannelText;
        [SerializeField] private TextMeshProUGUI ChannelText = null;
        [SerializeField] private Animator ChatAnimator;
        private readonly Dictionary<string, Toggle> channelToggles = new Dictionary<string, Toggle>();
        public GameObject Title;
        public TextMeshProUGUI StateText;
        public TextMeshProUGUI UserIdText;
        public ChatClient chatClient = null;
        private bool isShow = false;
        private static string HelpText = "\n    -- HELP --\n" +
            "To subscribe to channel(s):\n" +
                "\t<color=#E07B00>\\subscribe</color> <color=green><list of channelnames></color>\n" +
                "\tor\n" +
                "\t<color=#E07B00>\\s</color> <color=green><list of channelnames></color>\n" +
                "\n" +
                "To leave channel(s):\n" +
                "\t<color=#E07B00>\\unsubscribe</color> <color=green><list of channelnames></color>\n" +
                "\tor\n" +
                "\t<color=#E07B00>\\u</color> <color=green><list of channelnames></color>\n" +
                "\n" +
                "To switch the active channel\n" +
                "\t<color=#E07B00>\\join</color> <color=green><channelname></color>\n" +
                "\tor\n" +
                "\t<color=#E07B00>\\j</color> <color=green><channelname></color>\n" +
                "\n" +
                "To send a private message:\n" +
                "\t\\<color=#E07B00>msg</color> <color=green><username></color> <color=green><message></color>\n" +
                "\n" +
                "To change status:\n" +
                "\t\\<color=#E07B00>state</color> <color=green><stateIndex></color> <color=green><message></color>\n" +
                "<color=green>0</color> = Offline " +
                "<color=green>1</color> = Invisible " +
                "<color=green>2</color> = Online " +
                "<color=green>3</color> = Away \n" +
                "<color=green>4</color> = Do not disturb " +
                "<color=green>5</color> = Looking For Group " +
                "<color=green>6</color> = Playing" +
                "\n\n" +
                "To clear the current chat tab (private chats get closed):\n" +
                "\t<color=#E07B00>\\clear</color>";

        private void Start()
        {
            UserIdText.text = "";
            StateText.text = "";
            StateText.gameObject.SetActive(true);
            UserIdText.gameObject.SetActive(true);
            Title.SetActive(true);
            ChatPanel.gameObject.SetActive(false);
            ChatButton.SetActive(false);
            ChatRoot.SetActive(false);
        }

        public void Connect(string appId, string version, string userId)
        {
            if (string.IsNullOrEmpty(appId)) return;
            if (chatClient != null && chatClient.State != ChatState.Disconnected) return;

            this.chatClient = new ChatClient(this);
    #if !UNITY_WEBGL
            this.chatClient.UseBackgroundWorkerForSending = false;
    #endif
            this.chatClient.Connect(appId, version, new AuthenticationValues(userId));
        }

        public void Disconnect()
        {
            if (chatClient != null && chatClient.State is not (ChatState.Disconnected or ChatState.Disconnecting))
                chatClient.Disconnect();
        }

        public void SetShow()
        {
            isShow = !isShow;
            ChatAnimator.SetBool("show", isShow);
        }

        public void OnDestroy() => Disconnect();
        public void OnApplicationQuit() => Disconnect();

        public void Update()
        {
            if (this.chatClient != null)
            {
                this.chatClient.Service();
            }
            this.StateText.gameObject.SetActive(ShowState);
        }

        public void OnEnterSend()
        {
            if (GameInputDevices.GetKey(KeyCode.Return) || GameInputDevices.GetKey(KeyCode.KeypadEnter))
            {
                SendChatMessage(this.InputFieldChat.text);
                this.InputFieldChat.text = "";
            }
        }

        public void OnClickSend()
        {
            if (this.InputFieldChat != null)
            {
                SendChatMessage(this.InputFieldChat.text);
                this.InputFieldChat.text = "";
            }
        }

        public int TestLength = 2048;
        private byte[] testBytes = new byte[2048];

        private void SendChatMessage(string inputLine)
        {
            if (string.IsNullOrEmpty(inputLine))
            {
                return;
            }
            if ("test".Equals(inputLine))
            {
                if (this.TestLength != this.testBytes.Length)
                {
                    this.testBytes = new byte[this.TestLength];
                }

                this.chatClient.SendPrivateMessage(this.chatClient.AuthValues.UserId, testBytes, true);
            }

            bool doingPrivateChat = this.chatClient.PrivateChannels.ContainsKey(this.selectedChannelName);
            string privateChatTarget = string.Empty;
            if (doingPrivateChat)
            {

                string[] splitNames = this.selectedChannelName.Split(new char[] { ':' });
                privateChatTarget = splitNames[1];
            }

            if (inputLine[0].Equals('\\'))
            {
                string[] tokens = inputLine.Split(new char[] { ' ' }, 2);
                if (tokens[0].Equals("\\help"))
                {
                    PostHelpToCurrentChannel();
                }
                if (tokens[0].Equals("\\state"))
                {
                    int newState = 0;

                    List<string> messages = new List<string>();
                    messages.Add("i am state " + newState);
                    string[] subtokens = tokens[1].Split(new char[] { ' ', ',' });

                    if (subtokens.Length > 0)
                    {
                        newState = int.Parse(subtokens[0]);
                    }

                    if (subtokens.Length > 1)
                    {
                        messages.Add(subtokens[1]);
                    }
                    this.chatClient.SetOnlineStatus(newState, messages.ToArray());
                }
                else if ((tokens[0].Equals("\\subscribe") || tokens[0].Equals("\\s")) && !string.IsNullOrEmpty(tokens[1]))
                {
                    this.chatClient.Subscribe(tokens[1].Split(new char[] { ' ', ',' }));
                }
                else if ((tokens[0].Equals("\\unsubscribe") || tokens[0].Equals("\\u")) && !string.IsNullOrEmpty(tokens[1]))
                {
                    this.chatClient.Unsubscribe(tokens[1].Split(new char[] { ' ', ',' }));
                }
                else if (tokens[0].Equals("\\clear"))
                {
                    if (doingPrivateChat)
                    {
                        this.chatClient.PrivateChannels.Remove(this.selectedChannelName);
                    }
                    else
                    {
                        ChatChannel channel;
                        if (this.chatClient.TryGetChannel(this.selectedChannelName, doingPrivateChat, out channel))
                        {
                            channel.ClearMessages();
                        }
                    }
                }
                else if (tokens[0].Equals("\\msg") && !string.IsNullOrEmpty(tokens[1]))
                {
                    string[] subtokens = tokens[1].Split(new char[] { ' ', ',' }, 2);
                    if (subtokens.Length < 2) return;

                    string targetUser = subtokens[0];
                    string message = subtokens[1];
                    this.chatClient.SendPrivateMessage(targetUser, message);
                }
                else if ((tokens[0].Equals("\\join") || tokens[0].Equals("\\j")) && !string.IsNullOrEmpty(tokens[1]))
                {
                    string[] subtokens = tokens[1].Split(new char[] { ' ', ',' }, 2);
                    if (channelToggles.ContainsKey(subtokens[0]))
                    {
                        ShowChannel(subtokens[0]);
                    }
                    else
                    {
                        this.chatClient.Subscribe(new string[] { subtokens[0] });
                    }
                }
                else
                {
                }
            }
            else
            {
                if (doingPrivateChat)
                {
                    this.chatClient.SendPrivateMessage(privateChatTarget, inputLine);
                }
                else
                {
                    this.chatClient.PublishMessage(this.selectedChannelName, inputLine);
                }
            }
        }

        public void PostHelpToCurrentChannel()
        {
            this.CurrentChannelText.text += HelpText;
        }

        public bool isConnected() { if (chatClient == null) { return false; } return chatClient.State == ChatState.ConnectedToFrontEnd; }
        private static LobbyMessenger _instance;
        public static LobbyMessenger Instance
        {
            get
            {
                if (_instance == null)
                    _instance = FindObjectOfType<LobbyMessenger>();
                return _instance;
            }
        }
    }
}
