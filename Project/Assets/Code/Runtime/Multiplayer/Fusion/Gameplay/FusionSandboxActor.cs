using System.Runtime.CompilerServices;
using Fusion;
using Resonance.Domain.Combat;
using Resonance.Domain.Actors;
using UnityEngine;
using BotKillPolicy = Resonance.Foundation.BotKillPolicy;

[assembly: InternalsVisibleTo("Resonance.Tests.PlayMode")]

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxActor : NetworkBehaviour
    {
        public const int MaximumHealth = 100;
        private FusionSandboxArena arena;
        private IFusionMatchRuntime runtime;
        private AttributeSet attributes;
        private int appliedClass = -1;
        [Networked] private int ShieldSpent { get; set; }
        [Networked] private TickTimer Regeneration { get; set; }
        [Networked] private TickTimer GroundFireInjury { get; set; }
        [Networked] private int GroundFireZone { get; set; }
        [Networked] private int GroundFireInjuryDamage { get; set; }
        private FusionSandboxArena Arena => arena != null ? arena : arena = ArenaObject.GetComponent<FusionSandboxArena>();

        [Networked] public int Health { get; private set; }
        [Networked] public int Kills { get; private set; }
        [Networked] private int ScoreboardOnlyKills { get; set; }
        public int SummaryKills => Kills - ScoreboardOnlyKills;
        [Networked] public int ScoringKills { get; private set; }
        [Networked] public int Headshots { get; private set; }
        [Networked] public int ScoringHeadshots { get; private set; }
        [Networked] public int ObjectiveScore { get; private set; }
        [Networked] public int Deaths { get; private set; }
        [Networked] internal int Suicides { get; private set; }
        [Networked, Capacity(64)] internal NetworkArray<FusionSandboxArena.RoundSnapshot> RoundSnapshots => default;
        [Networked] private NetworkString<_32> Nickname { get; set; }
        [Networked] private NetworkString<_32> ConnectionId { get; set; }
        internal string ResumeConnectionId => ConnectionId.ToString();
        [Networked] private NetworkObject LastAttacker { get; set; }
        [Networked] public int DeathWeaponId { get; private set; }
        [Networked] public NetworkBool DeathWasHeadshot { get; private set; }
        [Networked] public int DirectionalHits { get; private set; }
        [Networked] public int HealthHits { get; private set; }
        [Networked] public Vector3 LastHitOrigin { get; private set; }
        public string DisplayName => Nickname.Length == 0 ? IsBot ? "BOT" : $"Guest {Object.InputAuthority.PlayerId}" : Nickname.ToString();
        public FusionSandboxActor Killer => LastAttacker != null ? LastAttacker.GetComponent<FusionSandboxActor>() : null;
        [Networked] public int Team { get; private set; }
        [Networked] internal int TeamChanges { get; private set; }
        [Networked] public NetworkBool IsBot { get; private set; }
        [Networked] private NetworkObject ArenaObject { get; set; }
        [Networked] private TickTimer FireCooldown { get; set; }
        [Networked] private TickTimer RespawnTimer { get; set; }
        public int RespawnSecondsRemaining => Health > 0 ? 0 :
            Arena.RespawnsAfterRound ? -1 : Mathf.CeilToInt(RespawnTimer.RemainingTime(Runner) ?? Arena.RespawnDelaySeconds);
        [Networked] private float VerticalSpeed { get; set; }
        [Networked] private NetworkBool JumpHeld { get; set; }

        internal void Initialize(NetworkObject arena, bool bot, int team, string nickname = null)
        {
            ArenaObject = arena;
            IsBot = bot;
            Team = team;
            if (!bot && Runner.GameMode != GameMode.Single)
                ConnectionId = Runner.GetComponent<FusionRunnerMatchRules>().PlayerConnectionId(Runner, Object.InputAuthority);
            if (bot && Arena.UsesMap)
                BotWeaponIndex = UnityEngine.Random.Range(0, Arena.GetBotWeapons(team).Length);
            if (!string.IsNullOrEmpty(nickname)) Nickname = nickname;
            Health = MaximumHealth;
            ResetLoadout(0);
        }

        internal void RestoreArena(NetworkObject match)
        {
            ArenaObject = match;
            LastAttacker = null;
        }

        public override void Spawned()
        {
            runtime = Runner.GetComponent<FusionRunnerMatchRules>()?.Runtime;
            attributes = runtime?.AttachActor(gameObject) ?? new AttributeSet();
            if (HasStateAuthority && !Object.IsResume) StartSpawnProtection();
            if (Arena.UsesMap)
            {
                InitializeBodyHitboxes();
                UpdateBody();
                if (Runner.GameMode != GameMode.Server) InitializeAudio();
            }
            observedWeaponShots = WeaponShots;
            renderedShotTick = LastShotTick;
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            weaponRecoil.Reset();
            if (arena != null && HasStateAuthority) arena.RemoveMeleeBones(this);
            if (arena != null) arena.UnregisterLocalActor(this);
            runtime?.ReleaseActor(gameObject);
        }

        public override void FixedUpdateNetwork()
        {
            if (ArenaObject == null) return;
            if (Arena.UsesMap) UpdateBody();
            if (appliedClass != PlayerClassIndex)
            {
                appliedClass = PlayerClassIndex;
                Arena.ApplyClassPassive(appliedClass, attributes, Runner.SimulationTime);
            }
            if (Arena.UsesMap) UpdateGravityEffect();
            if (Health <= 0)
            {
                if (HasStateAuthority && Arena.UsesMap && !Arena.RespawnsAfterRound &&
                    (!IsBot || Arena.CanRespawnBot(Object))) ProcessRespawn();
                return;
            }
            if (HasStateAuthority && Arena.UsesMap)
            {
                ApplyGroundFire();
                if (Health == 0) return;
                ApplyHealthRecovery();
            }
            if (IsBot)
            {
                if (HasStateAuthority)
                {
                    if (Arena.UsesMap)
                    {
                        MoveBotOnMap();
                        return;
                    }
                    var sign = transform.position.x >= 2 ? -1 : transform.position.x <= -2 ? 1 : transform.forward.x;
                    if (Mathf.Abs(sign) < 0.1f) sign = 1;
                    MoveActor(new Vector2(sign * 0.2f, 0));
                    transform.rotation = Quaternion.LookRotation(new Vector3(sign, 0, 0));
                }
                return;
            }

            if (!GetInput<FusionSandboxInput>(out var input)) return;
            if (HasStateAuthority)
            {
                if (input.PlayerName.Length > 0 && input.PlayerName != Nickname) Nickname = input.PlayerName;
                if (input.Suicide && Arena.CanFight)
                {
                    Suicides++;
                    FlagDeath(null);
                    if (Arena.UsesMap) Arena.PublishNotice(MatchNotice.Suicide, this);
                    return;
                }
            }
            bool jumping = input.Jump && !JumpHeld;
            JumpHeld = input.Jump;
            var move = Vector2.ClampMagnitude(input.Move, 1);
            var aim = new Vector3(input.Aim.x, 0, input.Aim.y);
            if (!OnLadder && float.IsFinite(aim.x) && float.IsFinite(aim.z) && aim.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(aim);
            if (float.IsFinite(move.x) && float.IsFinite(move.y))
                MoveActor(move, jumping, input.Sprint && !input.AimDownSights, input.Crouch, input.Climb, input.Stealth);
            if (HasStateAuthority || HasInputAuthority) UpdateWeapon(input);
        }

        private void ApplyHealthRecovery()
        {
            if (IsBot || !Arena.AutoHealthRecovery || Health >= Arena.RegenerateUpTo ||
                !Regeneration.ExpiredOrNotRunning(Runner)) return;
            Health++;
            Regeneration = TickTimer.CreateFromSeconds(Runner, Arena.RecoveryInterval);
        }

        private void ApplyGroundFire()
        {
            int zone = Arena.FindGroundFire(this, out int damage);
            if (zone == 0)
            {
                GroundFireZone = 0;
                GroundFireInjury = TickTimer.None;
                return;
            }

            if (zone != GroundFireZone)
            {
                GroundFireZone = zone;
                GroundFireInjuryDamage = damage;
                GroundFireInjury = TickTimer.None;
            }
            if (!GroundFireInjury.ExpiredOrNotRunning(Runner)) return;
            ApplyDamage(GroundFireInjuryDamage);
            GroundFireInjury = TickTimer.CreateFromSeconds(Runner, 1f);
        }

        private void ProcessRespawn()
        {
            if (RespawnTimer.Expired(Runner))
            {
                ResetAfterDeath();
            }
            else if (!RespawnTimer.IsRunning)
            {
                RespawnTimer = TickTimer.CreateFromSeconds(Runner, Arena.RespawnDelaySeconds);
            }
        }

        internal bool TryApplySupply(int healing, int ammunition)
        {
            bool healed = healing > 0 && Health < MaximumHealth;
            bool changed = false;
            if (healed)
            {
                Health = Mathf.Min(MaximumHealth, Health + healing);
                changed = true;
            }
            if (ammunition > 0)
            {
                Reserve += ammunition;
                changed = true;
            }
            return changed;
        }

        internal void AddKill(bool scores, bool headshot, bool scoreboardOnly)
        {
            Kills++;
            if (scoreboardOnly) ScoreboardOnlyKills++;
            if (headshot) Headshots++;
            if (scores) ScoringKills++;
            if (scores && headshot) ScoringHeadshots++;
        }
        internal void AddObjectiveScore(int score) => ObjectiveScore += score;

        internal void SwitchTeam(int team)
        {
            Team = team;
            TeamChanges++;
            ResetAfterDeath();
        }

        internal void ResetForRound()
        {
            Kills = 0;
            ScoreboardOnlyKills = 0;
            ScoringKills = 0;
            Headshots = 0;
            ScoringHeadshots = 0;
            ObjectiveScore = 0;
            Deaths = 0;
            ResetAfterDeath();
        }

        private void ResetAfterDeath()
        {
            var pose = Arena.GetSpawnPose(Object.InputAuthority, IsBot, Team);
            GetComponent<NetworkTransform>().Teleport(pose.position, pose.rotation);
            VerticalSpeed = 0;
            ResetFall(pose.position.y - Arena.Movement.standingHeight);
            JumpHeld = false;
            LadderNumber = 0;
            LadderExitVelocity = Vector3.zero;
            JumpMomentum = Vector3.zero;
            IsStealth = false;
            CrouchedBody = false;
            CrouchHeld = false;
            SlideTimer = TickTimer.None;
            SlideCooldown = TickTimer.None;
            LadderCooldown = TickTimer.None;
            patrolCorners = System.Array.Empty<Vector3>();
            patrolRefresh = TickTimer.None;
            MovementMode = LocomotionMode.Grounded;
            Health = MaximumHealth;
            GroundFireZone = 0;
            GroundFireInjury = TickTimer.None;
            LastAttacker = null;
            DeathWeaponId = -1;
            DeathWasHeadshot = false;
            ShieldSpent = 0;
            ResetLoadout(PlayerClassIndex);
            RespawnTimer = TickTimer.None;
            Regeneration = TickTimer.None;
            ResetReload();
            Aiming = false;
            predictedAim = false;
            BurstRemaining = 0;
            TriggerCharge = TickTimer.None;
            ChargeReleased = false;
            FireHeldLastTick = false;
            FireModeHeld = false;
            FireCooldown = TickTimer.None;
            StartSpawnProtection();
            attributes.Remove(GameplayTag.Burning);
            attributes.SetBase(GameplayAttribute.PeriodicDamageTicks, 0);
        }

        private void FlagDeath(FusionSandboxActor attacker, int weaponId = -1)
        {
            if (WeaponPickupAt.IsRunning) FinishWeaponPickup();
            Arena.DropWeaponOnDeath(this);
            Health = 0;
            if (!Arena.UsesMap || IsBot || attacker == null || !attacker.IsBot ||
                Arena.BotKillCredit == BotKillPolicy.SameAsRealPlayers) Deaths++;
            LastAttacker = attacker != null ? attacker.Object : null;
            DeathWeaponId = weaponId;
        }

        private int ApplyDamage(int damage, FusionSandboxActor attacker = null, Vector3? directionOrigin = null,
            bool fall = false, int weaponId = -1)
        {
            attributes.Advance(Runner.SimulationTime);
            if (IsSpawnProtected) return 0;

            var multiplier = attributes.Evaluate(GameplayAttribute.DamageReceived, 1);
            int shield = Mathf.Max(0, Mathf.RoundToInt(attributes.Get(GameplayAttribute.Shield)) - ShieldSpent);
            var impact = DamageResolution.Apply(damage, Health, multiplier, shield);
            ShieldSpent += impact.ShieldDamage;
            Health -= impact.HealthDamage;
            if (impact.HealthDamage > 0)
            {
                LastHealthHitWasFall = fall;
                HealthHits++;
            }
            if (impact.HealthDamage > 0 && directionOrigin.HasValue)
            {
                LastHitOrigin = directionOrigin.Value;
                DirectionalHits++;
                if (IsBot && Health > 0 && Arena.UsesMap) ReactToBotHit(directionOrigin.Value);
            }
            if (impact.HealthDamage > 0 && Arena.AutoHealthRecovery)
                Regeneration = TickTimer.CreateFromSeconds(Runner, Arena.RecoveryDelay);
            if (impact.HealthDamage > 0 && Health == 0) FlagDeath(attacker, weaponId);
            return impact.HealthDamage;
        }
    }
}
