using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using Resonance.Foundation;
using Resonance.Combat;
using Resonance.Actors;
using Resonance.Multiplayer;
using Resonance.Anomaly;
using Resonance.UI;
using Resonance.Domain.Match;
namespace Resonance.Core
{

    [CreateAssetMenu(fileName = "ProjectConfigRoot", menuName = "项目/Config/Project Config Root")]
    public class ProjectConfigRoot : ScriptableObject
    {
        [Header("模块化配置")]
        public MatchRulesConfig rules;
        public WeaponCatalogConfig weapons;
        public ArenaCatalogConfig arenas;
        public FactionRosterConfig factions;
        public MatchContentCatalog matchContent;
        public ResonanceSuiteConfig resonance;
        [SerializeField] private InputBindings inputBindings;

        public InputBindings InputBindings => inputBindings;

        [Header("基础设置")]
        [ScriptableDrawer, SerializeField] private RuntimeSettingsProfile defaultSettings;
        [ScriptableDrawer] public MouseLookSettings mouseLookSettings;
        [ScriptableDrawer, SerializeField] private TagsAndLayersSettings tagsAndLayersSettings;

        public FactionRosterConfig.GameTeamInfo CurrentTeamUser { get; set; } = null;
        [HideInInspector] public bool isChatOpen = false;
        [HideInInspector] public string appKey = string.Empty;
        [HideInInspector] public int channelId = 2;
        [HideInInspector] public string sessionTicket = "";

        public static bool isDataCached = false;
        private static bool isCaching = false;
        private static ProjectConfigRoot m_instance;
        private static AsyncOperationHandle<ProjectConfigRoot> m_handle;
        public const string DataAddress = "ProjectConfigRoot";

    #if UNITY_EDITOR
        private const string EditorAssetPath = "Assets/Config/ProjectConfigRoot.asset";
    #endif

        public bool directConnectMode => rules.flow.directConnectMode;
        public bool guardDuplicateSessions => rules.flow.guardDuplicateSessions;
        public bool lobbyChatEnabled => rules.flow.lobbyChatEnabled;
        public bool tracerRoundsVisual => rules.combat.tracerRoundsVisual;
        public bool DiscardWeaponOnDeath => rules.combat.DiscardWeaponOnDeath;
        public bool selfExplosionDamage => rules.combat.selfExplosionDamage;
        public bool fireWhileSprinting => rules.combat.fireWhileSprinting;
        public bool autoHealthRecovery => rules.combat.autoHealthRecovery;
        public bool allyHealthBars => rules.feedback.allyHealthBars;
        public bool allowTeamSwitch => rules.flow.allowTeamSwitch;
        public bool showGore => rules.combat.showGore;
        public bool watchIdlePlayers => rules.flow.watchIdlePlayers;
        public bool AirSupplyCausesDamage => rules.combat.AirSupplyCausesDamage;
        public bool syncRemoteFootsteps => rules.feedback.syncRemoteFootsteps;
        public bool showNetGraph => rules.feedback.showNetGraph;
        public bool persistNickname => rules.flow.persistNickname;
        public bool ShowWeaponEquipment => rules.feedback.ShowWeaponEquipment;
        public bool prematchCountdownEnabled => rules.flow.prematchCountdownEnabled;
        public bool reticleEnabled => rules.feedback.reticleEnabled;
        public bool hitDirectionIndicator => rules.feedback.hitDirectionIndicator;
        public bool spawnHandsVisual => rules.feedback.spawnHandsVisual;
        public bool cameraSwayEnabled => rules.feedback.cameraSwayEnabled;
        public bool deathIconsEnabled => rules.feedback.deathIconsEnabled;
        public bool fallDamageEnabled => rules.combat.fallDamageEnabled;
        public bool simulatedBallistics => rules.combat.simulatedBallistics;
        public bool impactDecals => rules.combat.impactDecals;
        public bool projectileTrailsEnabled => rules.combat.projectileTrailsEnabled;
        public AmmunitionType AmmoType => rules.combat.AmmoType;
        public KillReportWeaponShowMode deathFeedWeaponDisplay => rules.feedback.deathFeedWeaponDisplay;
        public LobbyAccess lobbyAccess => rules.flow.lobbyAccess;
        public DeathCamType deathReplayMode => rules.flow.deathReplayMode;
        public KillNoticeMode personalKillFeedDisplay => rules.feedback.personalKillFeedDisplay;
        public SwapOnPickup swapOnPickupMode => rules.combat.swapOnPickupMode;
        public LeaveSpectatorModeAction onLeaveSpectatorMode => rules.flow.onLeaveSpectatorMode;
        public BotKillPolicy botKillCredit => rules.flow.botKillCredit;
        public MatchRulesConfig.ScoreScale matchScore => rules.matchScore;
        public string buildVersion => rules.flow.buildVersion;
        public string visitorNameFormat => rules.flow.visitorNameFormat;
        public string botTagFormat => rules.flow.botTagFormat;
        public int spawnShieldTime => rules.flow.spawnShieldTime;
        public int prematchTime => rules.flow.prematchTime;
        public float respawnDelay => rules.flow.respawnDelay;
        public int hitTestFrameStep => rules.combat.hitTestFrameStep;
        public int endMatchDelay => rules.flow.endMatchDelay;
        public float idleKickTime => rules.flow.idleKickTime;
        public int teamSwitchLimit => rules.flow.teamSwitchLimit;
        public int suicideLimit => rules.flow.suicideLimit;

        public string MainMenuScene => arenas.MainMenuScene;
        public string OnDisconnectScene => arenas.OnDisconnectScene;
        public Color focusColor => arenas.focusColor;
        public SimpleSceneLoader sceneLoader => arenas.sceneLoader;
        public List<MapInfo> SceneTable => arenas.SceneTable;
        public List<GameModeSettings> gameModeTable => arenas.gameModeTable;

        public List<FirearmData> WeaponTable => weapons.WeaponTable;
        public WeaponSlotGuide weaponSlotGuide => weapons.weaponSlotGuide;

        public string Team1Name => factions.Team1Name;
        public Color Team1Color => factions.Team1Color;
        public string Team2Name => factions.Team2Name;
        public Color Team2Color => factions.Team2Color;
        public GameObject Team1PlayerPrefab => ResolvePrefab(factions.Team1PlayerPrefab);
        public GameObject Team2PlayerPrefab => ResolvePrefab(factions.Team2PlayerPrefab);
        public GameObject BotTeam1 => ResolvePrefab(factions.BotTeam1);
        public GameObject BotTeam2 => ResolvePrefab(factions.BotTeam2);
        public GameObject BotTeam3 => ResolvePrefab(factions.BotTeam3);
        public List<FactionRosterConfig.GameTeamInfo> GameTeam => factions.GameTeam;

        private static GameObject ResolvePrefab(AssetReferenceGameObject reference)
        {
            if (reference == null) return null;
#if UNITY_EDITOR
            if (!Application.isPlaying) return reference.editorAsset as GameObject;
#endif
            return reference.Asset as GameObject;
        }


        public bool resonanceEnabled => resonance.resonanceEnabled;
        public ResonanceConfig resonanceConfig => resonance.resonanceConfig;
        public GravityConfig gravityConfig => resonance.gravityConfig;
        public GroundFireConfig groundFireConfig => resonance.groundFireConfig;
        public MeteoriteConfig meteoriteConfig => resonance.meteoriteConfig;
        public RobotConfig robotConfig => resonance.robotConfig;
        public SupplyConfig supplyConfig => resonance.supplyConfig;

        private static void OnDataCached()
        {
            if (GameCursor.IsMobile) return;

            var cursor = m_instance.mouseLookSettings?.customCursor;
            if (cursor != null) RuntimeScope.Root.GetComponent<GamePointer>().SetImage(cursor);
        }

        void OnDisable()
        {
            isDataCached = false;
            RolePrefix = "";
        }

        public void ResetInstance()
        {
            m_settingProfile = null;
            m_tagsAndLayerSettings = null;
            isDataCached = false;
            isCaching = false;
            if (m_handle.IsValid())
            {
                m_handle.Completed -= FinishLoading;
                Addressables.Release(m_handle);
                m_handle = default;
            }
            m_instance = null;
        }

        public FirearmData GetWeapon(int id) => weapons.GetWeapon(id);
        public int GetWeaponID(string gunName) => weapons.GetWeaponID(gunName);
        public string[] WeaponStringList() => weapons.WeaponStringList();

        public int CheckPlayerName(string pName)
        {
            for (int i = 0; i < GameTeam.Count; i++)
            {
                if (pName == GameTeam[i].UserName) return 1;
            }
            if (pName.Contains("[") || pName.Contains("{")) return 2;
            CurrentTeamUser = null;
            return 0;
        }

        public bool CheckPasswordUse(string PName, string Pass)
        {
            if (string.IsNullOrEmpty(PName) || string.IsNullOrEmpty(Pass)) return false;

            for (int i = 0; i < GameTeam.Count; i++)
            {
                var teamUser = GameTeam[i];
                if (!string.Equals(PName, teamUser.UserName, StringComparison.Ordinal)) continue;

                var password = Environment.GetEnvironmentVariable("RESONANCE_STAFF_PASSWORD_" + teamUser.UserName);
                if (!string.IsNullOrEmpty(password) && string.Equals(Pass, password, StringComparison.Ordinal))
                {
                    CurrentTeamUser = teamUser;
                    return true;
                }
            }
            return false;
        }

        private string _role = string.Empty;
        public string RolePrefix
        {
            get
            {
                if (CurrentTeamUser != null && !string.IsNullOrEmpty(CurrentTeamUser.UserName))
                {
                    return string.Format("<color=#{1}>[{0}]</color>", CurrentTeamUser.m_Role.ToString(), ColorUtility.ToHtmlStringRGBA(CurrentTeamUser.m_Color));
                }
                return string.Empty;
            }
            private set => _role = value;
        }

        private RuntimeSettingsProfile m_settingProfile;
        public RuntimeSettingsProfile RuntimeSettings
        {
            get
            {
                if (m_settingProfile == null) m_settingProfile = Instantiate(defaultSettings);
                return m_settingProfile;
            }
        }

        private static TagsAndLayersSettings m_tagsAndLayerSettings;
        public static TagsAndLayersSettings TagsAndLayerSettings
        {
            get
            {
                if (m_tagsAndLayerSettings == null && Instance != null)
                {
                    m_tagsAndLayerSettings = Instance.tagsAndLayersSettings;
                }
                return m_tagsAndLayerSettings;
            }
        }

        public static ProjectConfigRoot Instance
        {
            get
            {
                if (m_instance == null && !isCaching)
                {
    #if UNITY_EDITOR
                    if (!Application.isPlaying)
                    {
                        m_instance = UnityEditor.AssetDatabase.LoadAssetAtPath<ProjectConfigRoot>(EditorAssetPath);
                        return m_instance;
                    }
    #endif
                    m_handle = Addressables.LoadAssetAsync<ProjectConfigRoot>(DataAddress);
                    m_instance = m_handle.WaitForCompletion();
                    if (m_instance != null)
                    {
                        isDataCached = true;
                        OnDataCached();
                    }
                }
                return m_instance;
            }
        }

        public static async UniTask LoadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (m_instance != null) return;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                m_instance = UnityEditor.AssetDatabase.LoadAssetAtPath<ProjectConfigRoot>(EditorAssetPath);
                isDataCached = m_instance != null;
                return;
            }
#endif
            if (!isCaching)
            {
                isCaching = true;
                m_handle = Addressables.LoadAssetAsync<ProjectConfigRoot>(DataAddress);
                m_handle.Completed += FinishLoading;
            }
            await UniTask.WaitUntil(() => !isCaching, cancellationToken: cancellationToken);
        }

        private static void FinishLoading(AsyncOperationHandle<ProjectConfigRoot> handle)
        {
            isCaching = false;
            if (handle.Status == AsyncOperationStatus.Succeeded)
            {
                m_instance = handle.Result;
                isDataCached = m_instance != null;
                if (isDataCached) OnDataCached();
                return;
            }

            Debug.LogError($"配置资产加载失败：{DataAddress}");
            Addressables.Release(handle);
            m_handle = default;
        }
    }
}
