using UnityEngine;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Multiplayer;
using Resonance.World;
using Resonance.UI;
using Resonance.Domain.Match;
namespace Resonance.Actors
{

    public class ObserverMode : MonoBehaviour
    {
        public virtual bool isActive 
        { 
            get; 
            set; 
        } = false;
        private static bool s_enterAsSpectator = false;
        public static bool EnterAsSpectator
        {
            get => s_enterAsSpectator;
            set => s_enterAsSpectator = value;
        }
        public virtual bool CanSelectTeam()
        {
            if (!isActive) return true;
            return ProjectConfigRoot.Instance.onLeaveSpectatorMode == LeaveSpectatorModeAction.AllowSelectTeam;
        }

        private static ObserverMode _instance;
        public static ObserverMode Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<ObserverMode>();
                }
                return _instance;
            }
        }

        [GameToggle] public bool leaveSpectatorWithEscape = false;
        [SerializeField] private GameObject content = null;

        protected virtual void Awake()
        {
            if (EnterAsSpectator)
            {
                EnterAsSpectator = false;
                GameController.Instance.FirstSpawnDone = true;
                SetActiveSpectatorMode(true);
            }
            else
            {
                SetActiveUI(false);
            }
        }

        public void SetActiveSpectatorMode(bool active)
        {

            CommonUtil.LockCursor(active);
            if (active)
            {
                SetActiveUI(true);
                LobbyCamera.Instance.SetCameraMode(LobbyCamera.CameraMode.Spectator);
                LobbyCamera.Instance.SetActive(active);
                UIReferences.Instance.ShowMenu(false);
                PauseMenu.Instance.CloseMenu();
                UIReferences.Instance.SetActiveChangeTeamButton(false);
            }
            else
            {
                SetActiveUI(false);
                if (ProjectConfigRoot.Instance.onLeaveSpectatorMode == LeaveSpectatorModeAction.ReturnToLobby)
                {
                    CommonUtil.LockCursor(false);
                    UIReferences.Instance.leaveRoomConfirmation.AskConfirmation(GameTexts.LeaveMatchWarning, () =>
                    {
                        LobbyMenu.Instance.LeaveRoom(false);
                    }, () => { CommonUtil.LockCursor(true); });
                    return;
                }

                UIReferences.Instance.SetActiveChangeTeamButton(true);
                LobbyCamera.Instance.ResetCamera();

                if (!GameController.Joined)
                {
                    UIReferences.Instance.ShowMenu(true);
                    UIReferences.Instance.SetUpJoinButtons(true);
                }
                PauseMenu.Instance.OpenMenu();
            }
            isActive = active;
        }

        protected virtual void Update()
        {
            ListenInput();
        }

        void ListenInput()
        {
            if (!leaveSpectatorWithEscape) return;

            if (GameInputDevices.GetKeyDown(KeyCode.Escape))
            {
                SetActiveSpectatorMode(false);
            }
        }

        public void SetActiveUI(bool active) => content.SetActive(active);
    }
}
