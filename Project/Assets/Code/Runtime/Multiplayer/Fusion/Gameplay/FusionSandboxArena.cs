using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using Resonance.Anomaly;
using Resonance.Combat;
using Resonance.Domain.Anomaly;
using Resonance.Domain.Match;
using BotKillPolicy = Resonance.Foundation.BotKillPolicy;
using MatchMode = Resonance.Foundation.GameMode;
using MatchTeam = Resonance.Foundation.Team;
using RoundStyle = Resonance.Foundation.RoundStyle;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena : NetworkBehaviour
    {
        [SerializeField] private NetworkObject actorPrefab;
        [SerializeField] private Camera arenaCamera;
        [SerializeField] private Camera spectatorCamera;
        [SerializeField] private Camera deathCamera;
        [SerializeField] private LayerMask deathCameraLayers;
        [SerializeField] private float deathOrbitDistance = 7f;
        [SerializeField] private Vector2 deathOrbitSpeed = new Vector2(45f, 45f);
        [SerializeField] private Vector2 deathOrbitPitch = new Vector2(5f, 60f);
        private ResonanceConfig resonanceRules;
        private GravityConfig gravityRules;
        private readonly ResonanceRuleEngine ruleEngine = new ResonanceRuleEngine();
        [SerializeField] private Transform[] spawnPoints = Array.Empty<Transform>();
        [SerializeField] private LayerMask worldCollision;
        [SerializeField, Min(1)] private int roundSeconds = 300;
        private WeaponDefinition primaryWeapon;
        internal WeaponDefinition PrimaryWeapon => primaryWeapon;
        internal List<LagCompensatedHit> BallisticHits { get; } = new List<LagCompensatedHit>();
        private NetworkEvents events;
        private float lookYaw;
        private float lookPitch;
        private bool hasLookDirection;
        private int lastPointerFrame = -1;
        private int lastRenderedResonance = int.MinValue;
        private int renderedGravityVersion = -1;

        [SerializeField, Min(0)] private float spawnProtectionSeconds;
        [SerializeField, Min(0.1f)] private float respawnDelaySeconds = 3f;
        [SerializeField] private bool autoHealthRecovery;
        [SerializeField] private int regenerateUpTo;
        [SerializeField] private float startRegenerateIn;
        [SerializeField] private float regenerationSpeed;
        [SerializeField] private Gradient healthGradient;
        internal bool AutoHealthRecovery => autoHealthRecovery;
        internal int RegenerateUpTo => regenerateUpTo;
        internal float RecoveryDelay => startRegenerateIn / 1.15f;
        public float DamageOverlayHold => startRegenerateIn;
        public bool LocalSuicideLimitReached => TryGetLocalCombatState(out var actor) && actor.Suicides > matchRuntime.SuicideLimit;
        internal float RecoveryInterval => 1f / Mathf.Max(1f, regenerationSpeed);
        public Color GetHealthColor(float healthRatio) => healthGradient?.Evaluate(Mathf.Clamp01(healthRatio)) ?? Color.white;
        internal float SpawnProtectionSeconds => UsesMap ? matchRuntime.SpawnProtectionSeconds : spawnProtectionSeconds;
        internal float RespawnDelaySeconds => UsesMap ? matchRuntime.RespawnDelay : respawnDelaySeconds;
        internal bool UsesMap => spawnPoints.Length > 0;
        internal int WorldCollision => worldCollision.value;
        internal float JumpSpeed => gravityRules != null ? gravityRules.jumpForce.Evaluate(Resonance) : 5f;
        internal float GravityScale => gravityRules != null ? Mathf.Max(0, gravityRules.gravityFactor.Evaluate(Resonance)) : 1f;

        [Networked] private float ResonanceValue { get; set; }
        public int Resonance => Mathf.RoundToInt(ResonanceValue);
        [Networked] private TickTimer RoundTimer { get; set; }
        [Networked] private TickTimer PrematchTimer { get; set; }
        [Networked] public int CompletedPrematches { get; private set; }
        [Networked] private TickTimer RoundBreak { get; set; }
        [Networked] public MatchMode Mode { get; private set; }
        [Networked] public int RequiredPlayers { get; private set; }
        [Networked] public int TeamOneScore { get; private set; }
        [Networked] public int TeamTwoScore { get; private set; }
        [Networked] public int WinningTeam { get; private set; }
        [Networked] public int WinningPlayerId { get; private set; }
        [Networked] public NetworkBool BotWonRound { get; private set; }
        [Networked] public NetworkBool IsMatchFinished { get; private set; }
        [Networked] private NetworkBool ClosedForFirstRound { get; set; }
        [Networked] private NetworkBool ListedBeforeFirstRound { get; set; }
        [Networked] private NetworkString<_32> WinningBotName { get; set; }
        public bool IsSpawned { get; private set; }
        public string RoomName => Runner.GameMode == GameMode.Single ? "Offline Room" : Runner.SessionInfo.Name;
        public int RoomCapacity => Runner.GameMode == GameMode.Single
            ? Runner.GetComponent<FusionRunnerMatchRules>().Options.Capacity : Runner.SessionInfo.MaxPlayers;
        public int RoomPlayerCount => Runner.GameMode == GameMode.Single
            ? Runner.CommittedPlayers.Count() : Runner.SessionInfo.PlayerCount;
        public Transform ViewTransform => arenaCamera.transform;
        public Camera PresentationCamera => arenaCamera.enabled ? arenaCamera :
            deathCamera.isActiveAndEnabled ? deathCamera : spectatorCamera;
        public int RoundBreakSeconds => Mathf.CeilToInt(RoundBreak.RemainingTime(Runner) ?? 0);
        public bool IsWaitingForPlayers => UsesMap && !IsMatchFinished &&
            !RoundTimer.IsRunning && !RoundBreak.IsRunning && !PrematchTimer.IsRunning;
        public int PrematchSeconds
        {
            get
            {
                if (!PrematchTimer.IsRunning) return -1;
                int remaining = Mathf.CeilToInt(PrematchTimer.RemainingTime(Runner) ?? 0);
                return remaining < matchRuntime.PrematchSeconds ? remaining : -1;
            }
        }
        public bool IsRoundFinished => RoundBreak.IsRunning;
        internal bool CanFight => !UsesMap || RoundTimer.IsRunning;
        internal bool RespawnsAfterRound => UsesMap && matchRuntime.RespawnsAfterRound(Mode);
        private MatchSessionRules rules;
        public int RemainingSeconds => Mathf.CeilToInt(RoundTimer.RemainingTime(Runner) ?? 0);
        public Func<FusionSandboxInput> InputSource { get; set; }
        private FusionSandboxActor localActor;
        private FusionReadyRoom readyRoom;
        private FusionRoomChat chat;
        private bool renderingDeath;
        private Vector2 deathOrbitAngles;
        [Networked] private PlayerRef HostPlayer { get; set; }
        private readonly Dictionary<string, (PlayerRef PreviousPlayer, NetworkObject Actor)> reconnecting = new();
        private TickTimer reconnectUntil;

        public override void Spawned()
        {
            BindConfigurations();
            var binding = Runner.GetComponent<FusionRunnerMatchRules>();
            readyRoom = binding.ReadyRoom;
            chat = binding.Chat;
            if (chat != null && HasStateAuthority) chat.ResolvePlayer = ResolveChatPlayer;
            ruleEngine.IsEnabled = matchRuntime?.ResonanceEnabled == true;
            if (HasStateAuthority)
            {
                binding.ResumeMatch = ResumeMatch;
                if (UsesMap) CreateMeleeScene();
                if (resonanceRules != null) ruleEngine.LoadRules(resonanceRules.EnumerateRules());
                rules = binding.Rules ??
                    new MatchSessionRules(MatchMode.FreeMatch, roundSeconds, 0, 1, true);
                Mode = rules.Mode;
                RequiredPlayers = rules.MinimumPlayers;
                AutoAssignTeams = binding.Options.AutoAssignTeams;
                ManualEntry = UsesMap && !AutoAssignTeams &&
                    (!binding.Options.WaitInReadyRoom || Runner.GameMode == GameMode.Single);
                if (!Runner.IsResume) ResetFlags();
            }
            if (arenaCamera != null && Runner.Config.PeerMode == NetworkProjectConfig.PeerModes.Single)
            {
                if (hipFieldOfView <= 0) hipFieldOfView = arenaCamera.fieldOfView;
                arenaCamera.enabled = Runner.GameMode != GameMode.Server;
                if (UsesMap && arenaCamera.enabled)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
            events = Runner.GetComponent<NetworkEvents>();
            events.OnInput.AddListener(CollectInput);
            events.PlayerLeft.AddListener(RemovePlayer);
            events.OnReliableData.AddListener(ReceiveMatchData);
            IsSpawned = true;
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            IsSpawned = false;
            ReleaseMeleeScene();
            if (UsesMap && arenaCamera != null && arenaCamera.enabled)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            if (events == null) return;
            if (chat != null && HasStateAuthority) chat.ResolvePlayer = null;
            events.OnInput.RemoveListener(CollectInput);
            events.PlayerLeft.RemoveListener(RemovePlayer);
            events.OnReliableData.RemoveListener(ReceiveMatchData);
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || !Runner.CanSpawn) return;
            if (Runner.GameMode == GameMode.Host) HostPlayer = Runner.LocalPlayer;
            if (reconnecting.Count > 0) ReconnectPlayers();
            if (IsMatchFinished) return;
            foreach (var player in Runner.CommittedPlayers)
            {
                if (!Runner.TryGetPlayerObject(player, out _))
                {
                    var readyTeam = readyRoom?.GetTeam(player);
                    if (readyTeam == MatchTeam.None || (ManualEntry && !readyTeam.HasValue) ||
                        (readyRoom != null && !readyTeam.HasValue && !reconnectUntil.ExpiredOrNotRunning(Runner)) ||
                        queuedTeams.ContainsKey(player)) continue;
                    int team = rules.UsesTeams && readyTeam is MatchTeam.Team1 or MatchTeam.Team2
                        ? (int)readyTeam.Value : SelectTeam();
                    var pose = GetSpawnPose(player, false, team);
                    Runner.SetPlayerObject(player, SpawnActor(player, pose, false, team));
                }
            }
            UpdateBots();

            if (!UsesMap) return;
            if (RoundTimer.Expired(Runner)) FinishRound();
            if (RoundBreak.Expired(Runner))
            {
                if (rules.RoundStyle == RoundStyle.Rounds)
                    ResetRound();
                else
                {
                    IsMatchFinished = true;
                    RoundBreak = TickTimer.None;
                    return;
                }
            }
            if (IsWaitingForPlayers && CanStartRound())
            {
                if (Runner.GameMode != GameMode.Single && !ClosedForFirstRound && matchRuntime.HideRoomAfterStart(Mode))
                {
                    ListedBeforeFirstRound = Runner.SessionInfo.IsVisible;
                    ClosedForFirstRound = true;
                    Runner.SessionInfo.IsOpen = false;
                    Runner.SessionInfo.IsVisible = false;
                }
                if (matchRuntime.PrematchSeconds > 0)
                    PrematchTimer = TickTimer.CreateFromSeconds(Runner, matchRuntime.PrematchSeconds);
                else
                    RoundTimer = TickTimer.CreateFromSeconds(Runner, rules.DurationSeconds);
            }
            if (PrematchTimer.Expired(Runner))
            {
                PrematchTimer = TickTimer.None;
                CompletedPrematches++;
                RoundTimer = TickTimer.CreateFromSeconds(Runner, rules.DurationSeconds);
            }
            if (CanFight && Mode == MatchMode.CaptureMatch) UpdateFlags();
            UpdateGroundFireZones();
            SpawnResonanceRobots();
            UpdateSupplies();
            UpdateDroppedWeapons();
            if (CanFight) UpdateScenePickups();
            UpdateMeteorite();
            if (CanFight) UpdateProjectiles();
        }

        private void ResumeMatch(NetworkRunner resumed)
        {
            foreach (var (current, snapshot) in resumed.GetResumeSnapshotNetworkSceneObjects())
                current.CopyStateFrom(snapshot);

            var departedHost = HostPlayer;
            var formerOwners = resumed.GetResumeSnapshotNetworkObjectPlayerObjects()
                .ToDictionary(pair => pair.Value, pair => pair.Key);
            var actorIds = new Dictionary<NetworkId, NetworkId>();
            for (int i = 0; i < BotCapacity; i++) RoomBots.Set(i, null);
            RetiringBots = 0;
            SandboxBot = null;
            int roomBots = 0;
            foreach (var snapshot in resumed.GetResumeSnapshotNetworkObjects())
            {
                formerOwners.TryGetValue(snapshot.Id, out var player);
                if (player != PlayerRef.None && player == departedHost) continue;
                var pose = snapshot.GetComponent<NetworkTransform>().Data;
                var actor = resumed.Spawn(snapshot, pose.Position, pose.Rotation, PlayerRef.None, (_, instance) =>
                {
                    instance.CopyStateFrom(snapshot);
                    instance.GetComponent<FusionSandboxActor>().RestoreArena(Object);
                });
                var body = actor.GetComponent<FusionSandboxActor>();
                actorIds.Add(snapshot.Id, actor.Id);
                if (!body.IsBot)
                    reconnecting.Add(body.ResumeConnectionId, (player, actor));
                else if (!UsesMap)
                    SandboxBot = actor;
                else if (body.Team == 3)
                    neutralRobots.Add(actor);
                else
                    RoomBots.Set(roomBots++, actor);
            }

            reconnectUntil = TickTimer.CreateFromSeconds(resumed, 15);
            if (!UsesMap) return;
            DropCarriedFlag(departedHost);
            ruleEngine.SetValue(ResonanceValue);
            supplyThreshold.SyncBaseline(ResonanceValue, supplyRules.supplyInterval);
            nextSupplyPack = Mathf.Max(0, supplyThreshold.LastTriggeredMultiple);
            supplySerial = SupplyDrops.Max(drop => drop.Serial);
            robotThreshold.SyncBaseline(ResonanceValue, robotRules.robotSpawnInterval);
            RestoreDroppedWeapons();
            RestoreProjectiles(actorIds);
            foreach (var id in actorIds.Values)
            {
                resumed.TryFindObject(id, out var actor);
                RestoreRounds(actor.GetComponent<FusionSandboxActor>());
            }
            RestoreMeteorites(actorIds);
        }

        private void ReconnectPlayers()
        {
            var binding = Runner.GetComponent<FusionRunnerMatchRules>();
            foreach (var player in Runner.CommittedPlayers)
            {
                if (Runner.TryGetPlayerObject(player, out _) ||
                    !reconnecting.Remove(binding.PlayerConnectionId(Runner, player), out var previous)) continue;
                previous.Actor.AssignInputAuthority(player);
                Runner.SetPlayerObject(player, previous.Actor);
                if (previous.PreviousPlayer != PlayerRef.None)
                {
                    TeamOneFlag = TransferFlagCarrier(TeamOneFlag, previous.PreviousPlayer, player);
                    TeamTwoFlag = TransferFlagCarrier(TeamTwoFlag, previous.PreviousPlayer, player);
                    if (WinningPlayerId == previous.PreviousPlayer.PlayerId) WinningPlayerId = player.PlayerId;
                }
            }
            if (!reconnectUntil.Expired(Runner)) return;
            foreach (var previous in reconnecting.Values)
            {
                DropCarriedFlag(previous.PreviousPlayer);
                Runner.Despawn(previous.Actor);
            }
            reconnecting.Clear();
        }

        private static FlagState TransferFlagCarrier(FlagState flag, PlayerRef previous, PlayerRef player)
        {
            if (flag.Carrier == previous) flag.Carrier = player;
            return flag;
        }

        private bool CanStartRound()
        {
            int count = 0;
            int firstTeam = 0;
            int secondTeam = 0;
            foreach (var player in Runner.CommittedPlayers)
            {
                if (!TryGetActor(player, out var actor)) continue;
                count++;
                if (actor.Team == 1) firstTeam++;
                if (actor.Team == 2) secondTeam++;
            }
            if (rules.UsesTeams)
            {
                int firstTeamBots = CountTeamBots(1);
                int secondTeamBots = CountTeamBots(2);
                count += firstTeamBots + secondTeamBots;
                firstTeam += firstTeamBots;
                secondTeam += secondTeamBots;
            }
            return MatchStartRules.Evaluate(count, rules.MinimumPlayers, rules.UsesTeams, firstTeam, secondTeam)
                == MatchReadiness.Ready;
        }

        private int SelectTeam()
        {
            if (!UsesMap || !rules.UsesTeams) return 0;
            int first = 0;
            int second = 0;
            foreach (var player in Runner.CommittedPlayers)
            {
                if (!TryGetActor(player, out var actor)) continue;
                if (actor.Team == 1) first++;
                if (actor.Team == 2) second++;
            }
            return first <= second ? 1 : 2;
        }

        private bool TryGetActor(PlayerRef player, out FusionSandboxActor actor)
        {
            actor = null;
            return Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent(out actor);
        }

        private (string Name, int Team) ResolveChatPlayer(PlayerRef player) =>
            TryGetActor(player, out var actor) ? (actor.DisplayName, actor.Team) : (null, 0);

        internal bool CanDamage(FusionSandboxActor attacker, FusionSandboxActor target) =>
            CanFight && (!UsesMap || rules.AllowsDamage(attacker.Team, target.Team));

        internal BotKillPolicy BotKillCredit => matchRuntime.BotKillCredit;

        internal void RecordKill(FusionSandboxActor attacker, FusionSandboxActor victim)
        {
            if (!HasStateAuthority || !UsesMap || (attacker.IsBot && !IsRoomBot(attacker))) return;
            PublishKill(attacker, victim);
            bool hostile = rules.AllowsDamage(attacker.Team, victim.Team);
            if (victim.IsBot && !hostile) return;
            var credit = victim.IsBot && !attacker.IsBot ? BotKillCredit : BotKillPolicy.SameAsRealPlayers;
            if (credit != BotKillPolicy.DoNotCountAtAll)
            {
                bool scoreboardOnly = credit == BotKillPolicy.OnlyAffectMatchScoreboard;
                attacker.AddKill(hostile && !scoreboardOnly, victim.DeathWasHeadshot && !scoreboardOnly, scoreboardOnly);
            }
            if (rules.Mode == MatchMode.TeamMatch)
            {
                if (attacker.Team == 1) TeamOneScore++;
                if (attacker.Team == 2) TeamTwoScore++;
                if (rules.ReachedGoal(Mathf.Max(TeamOneScore, TeamTwoScore))) FinishRound();
            }
            else if (rules.Mode == MatchMode.FreeMatch && rules.ReachedGoal(attacker.Kills))
            {
                FinishRound();
            }
        }

        private void FinishRound()
        {
            WinningTeam = TeamOneScore == TeamTwoScore ? 0 : TeamOneScore > TeamTwoScore ? 1 : 2;
            WinningPlayerId = -1;
            BotWonRound = false;
            WinningBotName = default;
            if (rules.Mode == MatchMode.FreeMatch) FindFreeMatchWinner();
            RoundTimer = TickTimer.None;
            RoundBreak = TickTimer.CreateFromSeconds(Runner, matchRuntime.EndMatchDelay);
        }

        private void FindFreeMatchWinner()
        {
            int best = 0;
            BotWonRound = false;
            foreach (var bot in GetRoomBots())
            {
                if (bot.Kills <= best) continue;
                best = bot.Kills;
                BotWonRound = true;
                WinningBotName = bot.DisplayName;
            }
            foreach (var player in Runner.CommittedPlayers)
            {
                if (!TryGetActor(player, out var actor) || actor.Kills <= 0 || actor.Kills < best) continue;
                BotWonRound = false;
                WinningPlayerId = actor.Kills == best ? -1 : player.PlayerId;
                best = actor.Kills;
            }
        }

        private void ResetRound()
        {
            if (Runner.GameMode != GameMode.Single && ClosedForFirstRound && !Runner.SessionInfo.IsOpen)
            {
                Runner.SessionInfo.IsVisible = ListedBeforeFirstRound;
                Runner.SessionInfo.IsOpen = true;
            }
            foreach (var bot in GetRoomBots()) bot.ResetForRound();
            foreach (var player in Runner.CommittedPlayers)
            {
                if (Runner.TryGetPlayerObject(player, out var actor))
                    actor.GetComponent<FusionSandboxActor>().ResetForRound();
            }
            foreach (var entry in queuedTeams) ApplyTeam(entry.Key, entry.Value);
            queuedTeams.Clear();
            ruleEngine.Reset();
            ResetFlags();
            ResetResonanceRobots();
            ResetSupplies();
            ResetScenePickups();
            ResetMeteorites();
            ResetProjectiles();
            ResonanceValue = 0;
            TeamOneScore = 0;
            TeamTwoScore = 0;
            WinningTeam = 0;
            WinningPlayerId = -1;
            BotWonRound = false;
            RoundBreak = TickTimer.None;
        }

        public string GetWinnerName()
        {
            if (BotWonRound) return WinningBotName.ToString();
            if (Mode != MatchMode.FreeMatch || WinningPlayerId < 0) return string.Empty;
            foreach (var player in Runner.CommittedPlayers)
                if (player.PlayerId == WinningPlayerId && TryGetActor(player, out var actor)) return actor.DisplayName;
            return string.Empty;
        }

        public void CollectScoreboard(System.Collections.Generic.List<FusionSandboxActor> rows)
        {
            rows.Clear();
            foreach (var player in Runner.CommittedPlayers)
                if (TryGetActor(player, out var actor)) rows.Add(actor);
            rows.AddRange(GetRoomBots());
        }

        public bool IsWinningPlayer(FusionSandboxActor actor) =>
            actor != null && actor.Object != null && actor.Object.InputAuthority.PlayerId == WinningPlayerId;

        public bool TryGetLocalCombatState(out FusionSandboxActor actor)
        {
            actor = localActor;
            return Object != null && Object.IsValid && actor != null && actor.Object.IsValid;
        }

        internal void RegisterLocalActor(FusionSandboxActor actor) => localActor = actor;

        internal void UnregisterLocalActor(FusionSandboxActor actor)
        {
            if (localActor == actor) localActor = null;
        }

        internal void RecordWeaponDamage(FusionSandboxActor attacker, FusionSandboxActor victim, int damage)
        {
            if (!HasStateAuthority) return;

            var contribution = ResonanceContributionRouter.RouteCombatDamage(
                attacker.Team, victim.Team, damage, !UsesMap || !rules.UsesTeams);
            if (contribution.IsValid) ApplyResonance(contribution.Trigger, contribution.Multiplier);
        }

        internal void ApplyResonance(ResonanceTrigger trigger, float multiplier = 1)
        {
            if (!HasStateAuthority) return;

            ruleEngine.SetValue(ResonanceValue);
            if (ruleEngine.TryApplyChange(trigger, multiplier, out float value))
                ResonanceValue = value;
        }

        internal Pose GetSpawnPose(PlayerRef player, bool bot, int team = 0)
        {
            if (!UsesMap)
            {
                var position = bot ? new Vector3(0, 1, 6) : new Vector3((player.PlayerId - 1) * 3, 1, -6);
                return new Pose(position, Quaternion.identity);
            }

            return ChooseAuthoredSpawn(team);
        }

        internal Vector3 GetPatrolPoint(int index) => spawnPoints[(int)((uint)index % (uint)spawnPoints.Length)].position;

        private NetworkObject SpawnActor(PlayerRef player, Pose pose, bool bot, int team, string nickname = null) =>
            Runner.Spawn(actorPrefab, pose.position, pose.rotation, player, (_, instance) =>
                instance.GetComponent<FusionSandboxActor>().Initialize(Object, bot, team, nickname));

        public override void Render()
        {
            RenderFlags();
            RenderGroundFire();
            RenderSupplies();
            RenderRoundVisuals();
            RenderScenePickups();
            RenderDroppedWeapons();
            RenderMeteorite();
            RenderProjectiles();
            if (gravityRules != null && (lastRenderedResonance != Resonance ||
                renderedGravityVersion != GravityFacility.RegistrationVersion))
            {
                lastRenderedResonance = Resonance;
                renderedGravityVersion = GravityFacility.RegistrationVersion;
                foreach (var facility in GravityFacility.ActiveIn(gameObject.scene))
                    facility.UpdateTransformBasedOnResonance(Resonance, gravityRules.GetMaxResonanceValue());
            }
            if (!UsesMap || arenaCamera == null || Runner.GameMode == GameMode.Server ||
                Runner.Config.PeerMode != NetworkProjectConfig.PeerModes.Single) return;
            bool hasActor = TryGetLocalCombatState(out var actor);
            bool dead = hasActor && actor.Health <= 0 && deathCamera != null;
            UpdateLocalCameras(dead, !hasActor);
            if (dead)
            {
                if (!renderingDeath)
                {
                    PositionDeathCamera(actor);
                    var angles = deathCamera.transform.eulerAngles;
                    deathOrbitAngles = new Vector2(angles.y, Mathf.DeltaAngle(0, angles.x));
                    firstPersonRig?.Equip(-1);
                }
                if (matchRuntime.DeathReplayMode == DeathCamType.OrbitTarget)
                    OrbitDeathTarget(actor.Killer != null ? actor.Killer : actor);
                renderingDeath = true;
                hasLookDirection = false;
                lookPitch = 0;
                return;
            }
            renderingDeath = false;
            if (!hasActor || LocalIsSpectator) return;
            UpdateFirstPersonRig(actor);
            RenderPlayerCamera(actor);
        }

        private void UpdateLocalCameras(bool dead, bool spectating)
        {
            bool play = !dead && !spectating;
            if (arenaCamera.enabled != play)
            {
                arenaCamera.enabled = play;
                if (arenaCamera.TryGetComponent<AudioListener>(out var listener)) listener.enabled = play;
            }
            if (deathCamera != null && deathCamera.gameObject.activeSelf != dead) deathCamera.gameObject.SetActive(dead);
            if (spectatorCamera != null && spectatorCamera.gameObject.activeSelf != spectating)
                spectatorCamera.gameObject.SetActive(spectating);
        }

        private void RenderPlayerCamera(FusionSandboxActor actor)
        {
            var viewTransform = playerViewRoot != null ? playerViewRoot : arenaCamera.transform;
            if (!hasLookDirection) lookYaw = actor.transform.eulerAngles.y;
            var rotation = Quaternion.Euler(0, lookYaw, 0) * cameraMotion * strideRotation *
                Quaternion.Euler(lookPitch - actor.WeaponKick, 0, 0) *
                Quaternion.Euler(blastCameraAngles + Vector3.forward * slideCameraRoll);
            viewTransform.SetPositionAndRotation(actor.EyePosition + Vector3.up * cameraHeightOffset, rotation);
        }

        private void PositionDeathCamera(FusionSandboxActor actor)
        {
            const float cameraDistance = 2.5f;
            var origin = actor.transform.position - Vector3.up * actor.BodyHalfHeight;
            var behind = -actor.transform.forward;
            var elevated = origin + Vector3.up * 1.5f;
            var position = elevated + behind * cameraDistance;
            var physics = Runner.GetPhysicsScene();
            if (physics.Raycast(origin, behind, out var hit, cameraDistance, deathCameraLayers.value, QueryTriggerInteraction.Ignore))
                position = Vector3.Lerp(hit.point, origin, 0.05f);
            var above = position + Vector3.up * cameraDistance;
            if (physics.Raycast(above, Vector3.down, out hit, cameraDistance, deathCameraLayers.value, QueryTriggerInteraction.Ignore))
                position = Vector3.Lerp(above, hit.point, 0.4f);
            deathCamera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(elevated + Vector3.up * 0.25f - position));
        }

        private void OrbitDeathTarget(FusionSandboxActor target)
        {
            var input = matchRuntime.DeathCameraInput;
            deathOrbitAngles.x += input.x * deathOrbitSpeed.x * deathOrbitDistance * 0.02f;
            deathOrbitAngles.y = Mathf.Clamp(deathOrbitAngles.y - input.y * deathOrbitSpeed.y * 0.02f,
                deathOrbitPitch.x, deathOrbitPitch.y);
            var rotation = Quaternion.Euler(deathOrbitAngles.y, deathOrbitAngles.x, 0);
            var pivot = target.transform.position + Vector3.up * (1f - target.BodyHalfHeight);
            var behind = rotation * Vector3.back;
            float distance = deathOrbitDistance;
            if (Runner.GetPhysicsScene().SphereCast(pivot, 0.2f, behind, out var hit,
                    deathOrbitDistance, deathCameraLayers, QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(0, hit.distance);
            deathCamera.transform.SetPositionAndRotation(pivot + behind * distance, rotation);
        }

        private void RemovePlayer(NetworkRunner runner, PlayerRef player)
        {
            queuedTeams.Remove(player);
            if (HasStateAuthority && runner.TryGetPlayerObject(player, out var actor))
                runner.Despawn(actor);
        }

    }
}
