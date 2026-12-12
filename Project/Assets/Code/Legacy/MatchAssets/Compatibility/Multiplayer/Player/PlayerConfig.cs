using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using Photon.Pun;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Domain.Networking;
namespace Resonance.Multiplayer
{

    public class PlayerConfig : NetworkActorBehaviour
    {

        public Team PlayerTeam = Team.None;
        public List<MonoBehaviour> RemoteOnlyScripts = new List<MonoBehaviour>();
        public List<MonoBehaviour> LocalOnlyScripts = new List<MonoBehaviour>();
        [Space(5)]
        public GameObject LocalObjects;
        public GameObject RemoteObjects;
        [Header("Player References")]
        public Transform FlagPosition;
        public Transform carrierPoint;
        public GameObject AimPositionReference;
        public Mesh directionMesh;

        [Header("Hands Textures")]
        [ScriptableDrawer] public ArmsMaterial armsMaterial;
        private List<ArmsMaterial.MaterialColor> currentWeaponMaterials = new List<ArmsMaterial.MaterialColor>(); 

        void Awake()
        {
            if (!NetworkWrapper.IsConnected || !NetworkWrapper.InRoom) return;
            var spawnData = photonView.InstantiationData;
            PlayerTeam = (Team)spawnData[0];
            if (playerReferences.gunManager != null)
            {
                var attributes = ActorScope.GetAttributes(gameObject);
                playerReferences.gunManager.GetClassPreset(ReadClass(spawnData))?.ApplyPassive(attributes, Time.timeAsDouble);
            }
            if (isMine)
            {
                OnLocalPlayer();
            }
            else
            {
                OnRemotePlayer();
            }
        }
        internal static PlayerClass ReadClass(object[] spawnData)
        {
            if (spawnData != null && spawnData.Length > 1 && spawnData[1] is int serializedClass &&
                System.Enum.IsDefined(typeof(PlayerClass), serializedClass))
                return (PlayerClass)serializedClass;
            return PlayerClass.Vanguard;
        }

        public void OnRemotePlayer()
        {
            for (int i = 0; i < LocalOnlyScripts.Count; i++)
            {
                if (LocalOnlyScripts[i] != null)
                {
                     LocalOnlyScripts[i].enabled = false;
                }
            }
            LocalObjects.SetActive(false);
            gameObject.tag = RuntimeServices.REMOTE_PLAYER_TAG;
            gameObject.layer = (int)Mathf.Log(ProjectConfigRoot.TagsAndLayerSettings.RemotePlayerRootLayer.value, 2);
            GamePlayer playerData = new GamePlayer()
            {
                Name = photonView.Owner.NickName,
                Team = PlayerTeam,
                Actor = transform,
                isRealPlayer = true,
                isAlive = true,
                ActorViewID = photonView.ViewID,
                AimPosition = carrierPoint,
            };

            EventBus.Publish(new RemoteActorChangedEvent(new RemoteActorStateData()
        {
                PlayerName = photonView.Owner.NickName,
                GameActor = playerData,
                IsAlive = true,
                NetworkEntityId = new NetworkEntityId((uint)photonView.ViewID)
            }));
        }
        public void OnLocalPlayer()
        {
            gameObject.name = NetworkWrapper.NickName;
            for (int i = 0; i < RemoteOnlyScripts.Count; i++)
            {
                if (RemoteOnlyScripts[i] != null)
                {
                    RemoteOnlyScripts[i].enabled = false;
                }
            }
            RemoteObjects.SetActive(false);
            gameObject.tag = RuntimeServices.LOCAL_PLAYER_TAG;
            gameObject.layer = ProjectConfigRoot.TagsAndLayerSettings.GetLocalPlayerLayerIndex();

            armsMaterial?.SelectTeamMaterial(PlayerTeam);
            if (ProjectConfigRoot.Instance.spawnHandsVisual)
            {
                ShowSpawnHandsAsync().Forget();
            }
            playerReferences.DefaultCameraFOV = (float)RuntimeServices.Settings.GetSettingOf("FOV");
            EventBus.Subscribe<GameSettingsChangedEvent>(OnEvt_onGameSettingsChange_OnGameSettingsChanged);
        }

        private void OnDisable()
        {
            SetDefaultWeaponRender();
            if (isMine)
            {
                EventBus.Unsubscribe<GameSettingsChangedEvent>(OnEvt_onGameSettingsChange_OnGameSettingsChanged);
            }
        }

        private void OnDestroy()
        {
            if (!isMine)
            {
                EventBus.Publish(new RemoteActorChangedEvent(new RemoteActorStateData()
        {
                    PlayerName = gameObject.name,
                    GameActor = null,
                    IsAlive = false,
                }));
            }
        }

        void OnGameSettingsChanged()
        {
            playerReferences.DefaultCameraFOV = (float)RuntimeServices.Settings.GetSettingOf("FOV");
        }

    #if UNITY_EDITOR
        private void OnValidate()
        {
            if(carrierPoint == null)
            {
                var pa = GetComponent<PlayerRig>().playerAnimations;
                if (pa != null)
                {
                    Animator animator = pa.Animator;
                    if (animator != null) { carrierPoint = animator.GetBoneTransform(HumanBodyBones.UpperChest); }
                }
            }
        }

        private void OnDrawGizmos()
        {
            if (directionMesh == null) return;

            Gizmos.color = Color.yellow;
            Gizmos.DrawMesh(directionMesh, transform.position, transform.rotation, Vector3.one * 0.4f);
        }
    #endif

        public void DoSpawnWeaponRenderEffect(Renderer[] renderers)
        {
            if (!ProjectConfigRoot.Instance.spawnHandsVisual) return;
            if (currentWeaponMaterials.Count > 0)
            {
                foreach (var item in currentWeaponMaterials)
                {
                    if (item.Material == null) continue;
                    item.Material.color = item.Color;
                }
            }
            currentWeaponMaterials.Clear();
            foreach (var item in renderers)
            {
                if (item == null) continue;
                Material[] mats = item.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].HasProperty("_Color")) continue;
                    ArmsMaterial.MaterialColor mc = new ArmsMaterial.MaterialColor(mats[i]);
                    currentWeaponMaterials.Add(mc);
                }
            }
        }

        private async UniTask ShowSpawnHandsAsync()
        {
            float d = 0;
            float st = ProjectConfigRoot.Instance.spawnShieldTime;
            float value = 0;
            Color teamColor = PlayerTeam.GetTeamColor();
            while (d < 1)
            {
                d += Time.deltaTime / st;
                value = Mathf.PingPong(Time.time, 0.25f) * 4;
                if (currentWeaponMaterials.Count > 0)
                {
                    for (int i = 0; i < currentWeaponMaterials.Count; i++)
                    {
                        if (currentWeaponMaterials[i].Material == null) continue;
                        currentWeaponMaterials[i].Material.color = Color.Lerp(currentWeaponMaterials[i].Color, teamColor, value);
                    }
                }
                await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken);
            }
            SetDefaultWeaponRender();
        }

        void SetDefaultWeaponRender()
        {
            if (currentWeaponMaterials.Count > 0)
            {
                foreach (var item in currentWeaponMaterials)
                {
                    item.Material.color = item.Color;
                }
            }
        }

        public bool isLocal { get { return photonView.IsMine; } }
        public PhotonView View { get { return photonView; } }
        public bool isTeamMate { get { return (PlayerTeam == NetworkWrapper.LocalPlayer.GetPlayerTeam() && !isOneTeamMode); } }

        private PlayerRig _playerReferences;
        public PlayerRig playerReferences
        {
            get
            {
                if (_playerReferences == null) _playerReferences = GetComponentInParent<PlayerRig>();
                return _playerReferences;
            }
        }


        private void OnEvt_onGameSettingsChange_OnGameSettingsChanged(GameSettingsChangedEvent e) => OnGameSettingsChanged();
    }
}
