using System.Collections.Generic;
using System.Linq;
using Resonance.Combat;
using Resonance.Core;
using Resonance.Domain.Combat;
using Resonance.Foundation;
using Resonance.Multiplayer;
using Resonance.Multiplayer.Fusion;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using VContainer;

namespace Resonance.UI
{
    internal sealed class FusionMatchHudSource : MonoBehaviour
    {
        private FusionSandboxArena arena;
        private MatchHudState state;
        private FusionMatchHud view;
        private FusionWeaponPickupView pickup;
        private ProjectConfigRoot config;
        private FusionMatchSummary summary;
        private bool recordedRound;
        private int currentPing;
        private bool highPing;
        private float beganPlaying;
        private readonly List<FusionSandboxActor> roster = new List<FusionSandboxActor>();
        internal FusionSandboxArena Arena => arena;
        internal FusionPauseMenu PauseMenu { get; private set; }
        internal bool WatchesIdlePlayers => config.watchIdlePlayers;
        internal float IdleLimit => config.idleKickTime;
        internal void RenderIdleWarning(float remaining) => view.RenderIdleWarning(remaining);
        internal void BindSummary(System.Action leave) => summary?.Bind(leave);
        internal void RenderPing(int ping, bool warning)
        {
            currentPing = ping;
            highPing = warning;
            view.RenderPing(ping, (bool)config.RuntimeSettings.GetSettingOf("显示Ping"), warning);
        }

        internal static FusionMatchHudSource Attach(Scene scene, ScopedFusionNetworkSession session)
        {
            var arena = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<FusionSandboxArena>(true))
                .Single();
            DynamicGI.UpdateEnvironment();
            var state = session.Hud;
            var hud = Instantiate(session.HudPrefab);
            SceneManager.MoveGameObjectToScene(hud, scene);
            var source = hud.AddComponent<FusionMatchHudSource>();
            source.arena = arena;
            source.state = state;
            source.config = RuntimeScope.Root.Container.Resolve<ProjectConfigRoot>();
            source.view = hud.GetComponent<FusionMatchHud>();
            source.pickup = hud.GetComponent<FusionWeaponPickupView>();
            source.pickup.Bind(arena, source.config);
            source.PauseMenu = hud.GetComponent<FusionPauseMenu>();
            source.summary = hud.GetComponent<FusionMatchSummary>();
            hud.GetComponentInChildren<FusionMatchChat>(true)?.Bind(arena, session.Chat);
            source.beganPlaying = Time.time;
            ConfigureInput(hud);
            source.ApplyCameraSettings();
            source.view.Bind(state, source.config);
            source.view.KillFeed.Bind(arena, source.config);
            source.view.Markers.Bind(arena, source.config);
            hud.SetActive(true);
            return source;
        }

        private static void ConfigureInput(GameObject hud)
        {
            foreach (var events in hud.GetComponentsInChildren<EventSystem>(true))
            {
                if (events.TryGetComponent<StandaloneInputModule>(out var oldModule)) oldModule.enabled = false;
                if (!events.TryGetComponent<InputSystemUIInputModule>(out var module))
                    module = events.gameObject.AddComponent<InputSystemUIInputModule>();
                if (module.actionsAsset == null) module.AssignDefaultActions();
            }
        }

        private void OnEnable() => EventBus.Subscribe<GameSettingsChangedEvent>(OnSettingsChanged);
        private void OnDisable() => EventBus.Unsubscribe<GameSettingsChangedEvent>(OnSettingsChanged);
        private void OnSettingsChanged(GameSettingsChangedEvent _)
        {
            ApplyCameraSettings();
            RenderPing(currentPing, highPing);
        }

        private void ApplyCameraSettings()
        {
            var profile = config.RuntimeSettings;
            if (profile == null) return;
            if (profile.GetSettingOf("FOV") is float viewFov && profile.GetSettingOf("武器FOV") is float weaponFov)
                arena.ApplyFieldOfView(viewFov, weaponFov);
        }

        private void Update()
        {
            if (!arena.IsSpawned) return;
            pickup.Render();
            view.RenderSpectator(arena.LocalIsSpectator);
            view.RenderPrematch(arena.PrematchSeconds, arena.CompletedPrematches);
            state.SetResonance(arena.Resonance);
            state.SetCountdown(arena.RemainingSeconds);

            bool hasActor = arena.TryGetLocalCombatState(out var actor);
            view.CombatFeedback.Render(actor, arena, config);
            view.CameraFeedback.Render(actor, arena, config.cameraSwayEnabled);
            view.DamageIndicator.Render(hasActor ? actor : null, arena, config.hitDirectionIndicator);
            if ((arena.IsRoundFinished || arena.IsMatchFinished) && hasActor && !recordedRound)
            {
                recordedRound = true;
                var elapsed = Mathf.RoundToInt(Time.time - beganPlaying);
                summary?.Collect(actor, elapsed, GetRoundResult(actor) == RoundResult.Victory, config);
            }
            else if (!arena.IsRoundFinished && !arena.IsMatchFinished && recordedRound)
            {
                recordedRound = false;
                beganPlaying = Time.time;
            }
            if (arena.IsMatchFinished) summary?.Show();
            bool isDead = hasActor && actor.Health <= 0;
            view.RenderEquipment(hasActor && !isDead && !arena.IsMatchFinished && config.ShowWeaponEquipment ? actor : null, config);
            if (hasActor)
            {
                float fill = actor.Health / (float)FusionSandboxActor.MaximumHealth;
                state.SetHealth(new HealthHudValue(actor.Health, fill, arena.GetHealthColor(fill)));
                bool melee = actor.CurrentWeapon?.Ballistics == WeaponBallistics.Melee;
                state.SetWeapon(isDead ? null : new WeaponHudValue(actor.Magazine, actor.MagazineCapacity, actor.Reserve, false, melee,
                    actor.CurrentWeapon?.SelectableFireMode == true ? FormatFireMode(actor.SelectedFireMode) : string.Empty));
            }
            else
            {
                state.ClearPlayerValues();
            }

            string leader = arena.Mode == GameMode.FreeMatch ? GetLeaderName() : null;
            string waiting = arena.IsWaitingForPlayers && arena.RequiredPlayers > 1
                ? string.Format(GameTexts.ReadyPlayers, arena.RoomPlayerCount, arena.RequiredPlayers)
                : null;
            state.SetMatchStatus(new MatchStatusHudValue(arena.IsWaitingForPlayers, arena.Mode, arena.TeamOneScore,
                arena.TeamTwoScore, leader, waiting, hasActor ? actor.SpawnProtectionSecondsRemaining : 0,
                isDead, isDead ? actor.RespawnSecondsRemaining : 0, GetRoundResult(actor), arena.RoundBreakSeconds,
                hasActor && actor.IsAiming, arena.IsRoundFinished ? GetWinnerName() : null));
            if (isDead)
            {
                var killer = actor.Killer;
                var weapon = actor.DeathWeaponId < 0 ? null : config.GetWeapon(actor.DeathWeaponId);
                view.RenderDeath(killer != null ? killer.DisplayName : string.Empty,
                    killer != null ? killer.Health : (int?)null, weapon?.Name ?? string.Empty, weapon?.WeaponIcon,
                    actor.RespawnSecondsRemaining);
            }
            if (arena.IsMatchFinished) view.ShowMatchSummary();
        }

        private string GetLeaderName()
        {
            arena.CollectScoreboard(roster);
            FusionSandboxActor leader = null;
            foreach (var contender in roster)
                if (leader == null || contender.Kills > leader.Kills) leader = contender;
            return leader != null ? leader.DisplayName : string.Empty;
        }

        private static string FormatFireMode(FireModeOption mode) => mode switch
        {
            FireModeOption.Auto => GameTexts.FireTypeAuto,
            FireModeOption.Burst => GameTexts.FireTypeSemi,
            _ => GameTexts.FireTypeSingle
        };

        private string GetWinnerName()
        {
            if (arena.Mode == GameMode.FreeMatch)
                return arena.GetWinnerName();
            return arena.WinningTeam == 1 ? config.factions.Team1Name : config.factions.Team2Name;
        }

        private RoundResult GetRoundResult(FusionSandboxActor actor)
        {
            if (!arena.IsRoundFinished && !arena.IsMatchFinished) return RoundResult.Playing;
            if (arena.Mode != GameMode.FreeMatch)
            {
                if (arena.WinningTeam == 0) return RoundResult.Draw;
                return actor != null && actor.Team == arena.WinningTeam ? RoundResult.Victory : RoundResult.Defeat;
            }

            if (arena.BotWonRound) return RoundResult.BotVictory;
            if (arena.WinningPlayerId < 0) return RoundResult.Draw;
            return arena.IsWinningPlayer(actor) ? RoundResult.Victory : RoundResult.Defeat;
        }
    }
}
