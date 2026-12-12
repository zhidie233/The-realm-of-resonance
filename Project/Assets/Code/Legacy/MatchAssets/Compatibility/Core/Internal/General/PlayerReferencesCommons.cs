using Photon.Pun;
using System;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Multiplayer;
namespace Resonance.Core
{

    public abstract class PlayerReferencesCommon : MonoBehaviour
    {
        public Action onDie;

        public abstract Collider[] AllColliders
        {
            get;
        }

        public abstract Animator PlayerAnimator
        {
            get;
            set;
        }

        public abstract Transform BotAimTarget
        {
            get;
            set;
        }

        public abstract Team PlayerTeam
        {
            get;
        }

        private PhotonView _networkView = null;
        public PhotonView NetworkView
        {
            get
            {
                if (_networkView == null) _networkView = GetComponent<PhotonView>();
                return _networkView;
            }
        }

        public abstract void IgnoreColliders(Collider[] list, bool ignore);
        public abstract bool IsDead();
        public abstract int GetHealth();
        public virtual int GetMaxHealth() { return 100; }
        public virtual bool IsLocal()
        {
            return NetworkView.IsMine;
        }
        public virtual bool IsRealPlayer()
        {
            return true;
        }
        public virtual bool IsTeamMateOfLocalPlayer()
        {
            return RoomSettings.Instance != null && RoomSettings.Instance.isOneTeamMode ? false : PlayerTeam == RuntimeServices.LocalPlayer.Team;
        }
    }
}
