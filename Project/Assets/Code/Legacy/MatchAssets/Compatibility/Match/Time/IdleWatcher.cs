using UnityEngine;
using TMPro;
using Resonance.Core;
using Resonance.Multiplayer;
namespace Resonance.Match
{

    public class IdleWatcher : MonoBehaviour
    {
        public TextMeshProUGUI afkText;

        private float lastInput;
        private Vector3 oldMousePosition = Vector3.zero;
        private bool Leaving = false;
        private bool Watching = false;
        private float idleKickTime = 60;

        protected virtual void Awake()
        {
            idleKickTime = ProjectConfigRoot.Instance.idleKickTime;
            if (!ProjectConfigRoot.Instance.watchIdlePlayers)
            {
                this.enabled = false;
                gameObject.SetActive(false);
            }
        }

        protected virtual void Update()
        {
            float time = Time.time;
            if ((NetworkWrapper.LocalPlayer == null || GameInputDevices.AnyKey) || ((oldMousePosition != GameInputDevices.MousePosition)))
            {
                lastInput = time;
                if (Watching)
                {
                    afkText.gameObject.SetActive(false);
                    Watching = false;
                }
            }
            else if ((time - lastInput) > idleKickTime * 0.5f)
            {
                Watching = true;
            }
            oldMousePosition = GameInputDevices.MousePosition;
            if (((lastInput + idleKickTime) - 10f) < time)
            {
                float t = idleKickTime - (time - lastInput);
                if (t >= 0)
                {
                    SetAFKCount(t);
                }
            }
            if ((lastInput + idleKickTime) < time && !Leaving)
            {
                CommonUtil.LockCursor(false);
                NetworkWrapper.Instance.hasAFKKick = true;
                LeaveMatch();
                Leaving = true;
            }
        }

        public void SetAFKCount(float seconds)
        {
            afkText.gameObject.SetActive(true);
            afkText.text = string.Format(GameTexts.AFKWarning, seconds.ToString("F2"));
        }

        public void LeaveMatch()
        {
            if (NetworkWrapper.IsConnected)
            {
                NetworkWrapper.LeaveRoom();
            }
            else
            {
                CommonUtil.LoadLevel(ProjectConfigRoot.Instance.MainMenuScene);
            }
        }
    }
}
