using UnityEngine;
using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using System.Linq;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Combat;
using Resonance.Actors;
using Resonance.World;
using Resonance.UI;
namespace Resonance.Multiplayer
{

    public partial class PlayerNetworkHandler : NetworkActorBehaviour, IPunObservable
    {
        public Team RemoteTeam { get; set; }
        public PlayerFPState FPState = PlayerFPState.Idle;
        public Transform HeadTarget;
        public float SmoothingDelay = 8f;
        public List<NetworkFirearm> NetworkGuns = new List<NetworkFirearm>();
        [SerializeField]
        PhotonTransformViewPositionModel m_PositionModel = new PhotonTransformViewPositionModel();
        [SerializeField]
        PhotonTransformViewRotationModel m_RotationModel = new PhotonTransformViewRotationModel();
        public Material InvincibleMat;

        private PlayerTagDrawer DrawName;
        private bool SendInfo = false;
        private bool isWeaponBlocked = false;
        private NetworkFirearm currentGun;
        private Transform _transform;
        private Vector3 networkHeadLookAt = Vector3.zero;
        private bool networkIsGrounded;
        private string RemotePlayerName = string.Empty;
        private Vector3 networkVelocity;
        PhotonTransformViewPositionControl _positionControl;
        PhotonTransformViewRotationControl _rotationControl;
        bool _receivedNetworkUpdate = false;
        private Vector3 headEuler = Vector3.zero;
        private int currentWeaponID = -1;
        public bool isFriend { get; set; }
        public int networkWeaponID { get; set; }
        public NetworkFirearm CurrentGun { get; set; }
        public PlayerState NetworkBodyState { get; set; }

        protected virtual void Awake()
        {
            NetworkCallbacks.PlayerEnteredRoom += OnPhotonPlayerConnected;
            if (!PhotonNetwork.IsConnected || !PhotonNetwork.InRoom) return;

            _transform = transform;
            _positionControl = new PhotonTransformViewPositionControl(m_PositionModel);
            _rotationControl = new PhotonTransformViewRotationControl(m_RotationModel);
            DrawName = GetComponent<PlayerTagDrawer>();
            NetworkGuns.ForEach(x =>
            {
                if (x != null) x.gameObject.SetActive(false);
            });
        }

        private void Start()
        {
            InvokeRepeating(nameof(SlowLoop), 0, 1);
        }
        public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
        {
            _positionControl.OnPhotonSerializeView(_transform.localPosition, stream, info);
            _rotationControl.OnPhotonSerializeView(_transform.localRotation, stream, info);

    #if UNITY_EDITOR
            if (isMine == false)
            {
                DoDrawEstimatedPositionError();
            }
    #endif

            if (stream.IsWriting)
            {
                stream.SendNext(GetHeadLookPosition());
                stream.SendNext(fpController.State);
                stream.SendNext(fpController.isGrounded);
                stream.SendNext((byte)PlayerReferences.gunManager.GetCurrentWeaponID);
                stream.SendNext(FPState);
                stream.SendNext(fpController.Velocity);
            }
            else
            {
                networkHeadLookAt = (Vector3)stream.ReceiveNext();
                NetworkBodyState = (PlayerState)stream.ReceiveNext();
                networkIsGrounded = (bool)stream.ReceiveNext();
                networkWeaponID = (int)((byte)stream.ReceiveNext());
                FPState = (PlayerFPState)stream.ReceiveNext();
                networkVelocity = (Vector3)stream.ReceiveNext();
                _receivedNetworkUpdate = true;
            }
        }

        protected virtual void OnDisable()
        {
            if (ProjectConfigRoot.Instance.DiscardWeaponOnDeath && LobbyMenu.Instance != null && !LobbyMenu.Instance.isApplicationQuitting)
            {
                if (NetGunsRoot != null) NetGunsRoot.gameObject.SetActive(false);
            }
            NetworkCallbacks.PlayerEnteredRoom -= OnPhotonPlayerConnected;
        }

        protected virtual void Update()
        {
            if (isConnected == false || !PhotonNetwork.InRoom) return;

            if (photonView != null && !isMine)
            {
                OnRemotePlayer();
            }
            else
            {
                OnLocalPlayer();
            }
        }
        void OnLocalPlayer()
        {
            PlayerReferences.playerAnimations.BodyState = fpController.State;
            PlayerReferences.playerAnimations.IsGrounded = fpController.isGrounded;
            PlayerReferences.playerAnimations.Velocity = fpController.Velocity;
            PlayerReferences.playerAnimations.FPState = FPState;
        }
        void OnRemotePlayer()
        {
            if (_transform.parent == null)
            {
                UpdatePosition();
                UpdateRotation();
            }

            HeadTarget.LookAt(networkHeadLookAt);
            PlayerReferences.playerAnimations.BodyState = NetworkBodyState;
            PlayerReferences.playerAnimations.IsGrounded = networkIsGrounded;
            PlayerReferences.playerAnimations.Velocity = networkVelocity;
            PlayerReferences.playerAnimations.FPState = FPState;

            if (!isOneTeamMode)
            {
                if (isFriend)
                    OnTeammatePlayer();
                else
                    OnEnemyPlayer();
            }
            else
            {
                OnEnemyPlayer();
            }

            if (!isWeaponBlocked)
            {
                CurrentTPVGun();
                currentWeaponID = networkWeaponID;
            }
        }
        void OnEnemyPlayer()
        {
            playerHealthManager.DamageEnabled = true;
            DrawName.SetActive(ObserverMode.Instance.isActive);
        }
        void OnTeammatePlayer()
        {
            playerHealthManager.DamageEnabled = true;
            DrawName.SetActive(true);
            characterController.enabled = false;

            if (!SendInfo)
            {
                SendInfo = true;
                PlayerReferences.playerRagdoll.IgnorePlayerCollider();
            }

        }
        public void CurrentTPVGun(bool local = false, bool force = false)
        {
            if (PlayerReferences.gunManager == null)
                return;
            if (networkWeaponID == currentWeaponID && !force) return;
            for (int i = 0; i < NetworkGuns.Count; i++)
            {
                currentGun = NetworkGuns[i];
                if (currentGun == null) continue;

                int currentID = (local) ? PlayerReferences.gunManager.GetCurrentWeapon().WeaponID : networkWeaponID;
                if (currentGun.GetWeaponID == currentID)
                {
                    currentGun.gameObject.SetActive(true);
                    if (!local)
                    {
                        CurrentGun = currentGun;
                        CurrentGun.SetUpType();
                    }
                }
                else
                {
                    if (currentGun != null)
                        currentGun.gameObject.SetActive(false);
                }
            }
        }

        void SlowLoop()
        {
            if (photonView == null || photonView.Owner == null) return;

            RemotePlayerName = photonView.Owner.NickName;
            RemoteTeam = photonView.Owner.GetPlayerTeam();
            gameObject.name = RemotePlayerName;
            if (DrawName != null) { DrawName.SetName(RemotePlayerName); }
            isFriend = (RemoteTeam == NetworkWrapper.LocalPlayer.GetPlayerTeam());
        }
        void UpdatePosition()
        {
            if (m_PositionModel.SynchronizeEnabled == false || _receivedNetworkUpdate == false)
            {
                return;
            }
            _transform.localPosition = _positionControl.UpdatePosition(_transform.localPosition);
        }
        void UpdateRotation()
        {
            if (m_RotationModel.SynchronizeEnabled == false || _receivedNetworkUpdate == false)
            {
                return;
            }
            _transform.localRotation = _rotationControl.GetRotation(_transform.localRotation);
        }
        void DoDrawEstimatedPositionError()
        {
            Vector3 targetPosition = _positionControl.GetNetworkPosition();
            Debug.DrawLine(targetPosition, _transform.position, Color.red, 2f);
            Debug.DrawLine(_transform.position, _transform.position + Vector3.up, Color.green, 2f);
            Debug.DrawLine(targetPosition, targetPosition + Vector3.up, Color.red, 2f);
        }
        public void SetSynchronizedValues(Vector3 speed, float turnSpeed)
        {
            _positionControl.SetSynchronizedValues(speed, turnSpeed);
        }
        public void OnPhotonPlayerConnected(Player newPlayer)
        {
            if (photonView.IsMine)
            {
                photonView.RPC(nameof(RPCSetWBlocked), RpcTarget.Others, isWeaponBlocked ? 1 : 0);
            }
        }
        private Vector3 GetHeadLookPosition()
        {
            if (PlayerReferences == null || PlayerReferences.playerIK == null)
                return HeadTarget.position + HeadTarget.forward;
            return PlayerReferences.playerIK.HeadLookTarget.position;
        }
        public Transform NetGunsRoot
        {
            get
            {
                if (!ProjectConfigRoot.Instance.DiscardWeaponOnDeath) { CurrentTPVGun(true); }
                var ng = NetworkGuns.FirstOrDefault(x => x != null);
                if (ng != null) return ng.transform.parent;
                return null;
            }
        }
        private PlayerRig _playerReferences;
        public PlayerRig PlayerReferences
        {
            get
            {
                if (_playerReferences == null) _playerReferences = GetComponent<PlayerRig>();
                return _playerReferences;
            }
        }
        private PlayerLocomotionController fpController => PlayerReferences.PlayerLocomotionController;
        private PlayerHealthManagerBase playerHealthManager => PlayerReferences.playerHealthManager;
        private CharacterController characterController => PlayerReferences.characterController;
    }
}
