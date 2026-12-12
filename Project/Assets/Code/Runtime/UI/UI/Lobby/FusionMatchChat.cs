using System.Collections.Generic;
using System.Text;
using Resonance.Core;
using Resonance.Multiplayer.Fusion;
using TMPro;
using UnityEngine;

namespace Resonance.UI
{
    public sealed class FusionMatchChat : MonoBehaviour
    {
        [SerializeField] private TMP_InputField chatInputField;
        [SerializeField] private TMP_Text chatText;
        [SerializeField] private int messageBufferLength;
        private readonly Queue<string> messages = new Queue<string>();
        private readonly StringBuilder display = new StringBuilder();
        private FusionSandboxArena arena;
        private FusionRoomChat chat;
        private bool team;

        internal void Bind(FusionSandboxArena matchArena, FusionRoomChat roomChat)
        {
            arena = matchArena;
            chat = roomChat;
        }

        private void OnEnable()
        {
            if (chat == null) return;
            chat.MessageReceived += OnMessage;
            chatInputField.gameObject.SetActive(false);
            messages.Clear();
            AddLine(GameTexts.OpenChatStart);
            Invoke(nameof(HideChat), 5f);
        }

        private void OnDisable()
        {
            if (chat != null) chat.MessageReceived -= OnMessage;
            if (arena != null) arena.LocalChatOpen = false;
            CancelInvoke();
        }

        private void Update()
        {
            if (arena == null || chat == null || arena.LocalMenuOpen || arena.Object == null ||
                !arena.Object.IsValid || arena.IsMatchFinished) return;
            if (arena.LocalChatOpen)
            {
                if (GameInputDevices.GetKeyDown(KeyCode.Return) || GameInputDevices.GetKeyDown(KeyCode.KeypadEnter))
                    SubmitInputField();
                return;
            }
            if (InputHandler.isButtonDown("GeneralChat"))
            {
                team = false;
                OpenInput();
            }
            else if (InputHandler.isButtonDown("TeamChat"))
            {
                team = true;
                OpenInput();
            }
        }

        private void OpenInput()
        {
            arena.LocalChatOpen = true;
            chatInputField.gameObject.SetActive(true);
            chatInputField.SetTextWithoutNotify(string.Empty);
            chatInputField.ActivateInputField();
        }

        public void SubmitInputField()
        {
            if (arena == null || !arena.LocalChatOpen) return;
            string text = chatInputField.text;
            chatInputField.DeactivateInputField();
            chatInputField.gameObject.SetActive(false);
            arena.LocalChatOpen = false;
            chat.Send(text, team);
        }

        private void OnMessage(string sender, string text, bool toTeam)
        {
            AddLine($"[{(toTeam ? "TEAM" : "ALL")}] [{sender}]:{text}");
            display.Clear();
            foreach (string message in messages) display.AppendLine(message);
            chatText.text = display.ToString();
            CancelInvoke(nameof(HideChat));
            chatText.CrossFadeAlpha(1, 0.3f, true);
            Invoke(nameof(HideChat), 5f);
        }

        private void AddLine(string line)
        {
            messages.Enqueue(line);
            if (messages.Count > messageBufferLength) messages.Dequeue();
        }

        private void HideChat() => chatText.CrossFadeAlpha(0, 2, true);
    }
}
