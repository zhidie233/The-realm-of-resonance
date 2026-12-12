using Fusion;
using Resonance.Combat;
using Resonance.Domain.Actors;
using Resonance.Domain.Combat;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    internal enum SplitReloadPhase : byte
    {
        None, Opening, Inserting, Closing,
    }

    public sealed partial class FusionSandboxActor
    {
        private const int DefaultMagazineCapacity = 30;
        private const int InitialReserve = 90;
        private const int ShotDamage = 20;
        private const float Range = 30f;
        private const int SlotCount = 4;
        private readonly FusionWeaponAmmo ammo = new FusionWeaponAmmo();
        private readonly AmmoInventoryModel pickupAmmo = new AmmoInventoryModel();
        private readonly SpreadRecoilModel spread = new SpreadRecoilModel();

        private struct SlotAmmo : INetworkStruct
        {
            public int PickedWeapon;
            public int Magazine;
            public int Reserve;
            public FireModeOption Mode;
            public float Spread;
            public TickTimer ThrowCooldown;
        }

        [Networked] private NetworkBool ClassSelected { get; set; }
        [Networked] private NetworkBool FireHeldLastTick { get; set; }
        [Networked] private NetworkBool FireModeHeld { get; set; }
        [Networked] public FireModeOption SelectedFireMode { get; private set; }
        [Networked] private NetworkBool ChargeReleased { get; set; }
        [Networked] private TickTimer TriggerCharge { get; set; }
        [Networked] private int BurstRemaining { get; set; }
        [Networked] private float CurrentSpread { get; set; }
        [Networked] private TickTimer SpreadPulse { get; set; }
        [Networked] private TickTimer ThrowRelease { get; set; }
        [Networked] private TickTimer AutoReloadAt { get; set; }
        [Networked] private TickTimer QuickDraw { get; set; }
        [Networked] private TickTimer QuickReturn { get; set; }
        [Networked] private int PreviousWeaponSlot { get; set; }
        [Networked] internal int ThrowStarts { get; private set; }
        internal bool IsQuickAction => QuickReturn.IsRunning;
        internal bool IsFiring { get; private set; }
        [Networked] public int PlayerClassIndex { get; private set; }
        [Networked] public int WeaponSlot { get; private set; }
        [Networked, Capacity(SlotCount)] private NetworkArray<SlotAmmo> CachedAmmo => default;
        public WeaponDefinition CurrentWeapon => IsBot && Arena.UsesMap
            ? Arena.GetBotWeapon(BotWeapon.definition) : WeaponForSlot(WeaponSlot);
        [Networked] private TickTimer WeaponPickupAt { get; set; }
        [Networked] private SlotAmmo PickupAmmo { get; set; }
        [Networked] private int PickupSlot { get; set; }
        [Networked] internal int PickupStarts { get; private set; }
        [Networked] public int Magazine { get; private set; }
        [Networked] public int Reserve { get; private set; }
        [Networked] private TickTimer ReloadTimer { get; set; }
        public bool IsReloading => ReloadTimer.IsRunning;
        [Networked] internal SplitReloadPhase ReloadPhase { get; private set; }
        [Networked] private NetworkBool EndSplitReload { get; set; }
        [Networked] private int SplitRoundsRemaining { get; set; }
        [Networked] private NetworkBool Aiming { get; set; }
        private bool predictedAim;
        public bool IsAiming => Health > 0 && !WeaponsHiddenOnLadder && !IsReloading &&
            (HasInputAuthority ? predictedAim : (bool)Aiming);
        public int MagazineCapacity => IsBot && Arena.UsesMap ? BotWeapon.magazine :
            CurrentWeapon?.MagazineCapacity ?? DefaultMagazineCapacity;
        private AmmoStorageMode AmmoMode => Arena.UsesMap ? Arena.MatchRuntime.AmmoMode : AmmoStorageMode.Bullets;
        internal int ReserveClips => AmmoMode == AmmoStorageMode.Clips ? Reserve : Reserve / MagazineCapacity;
        private float ShotRange => CurrentWeapon?.Range ?? Range;
        private int Damage => CurrentWeapon?.Damage ?? ShotDamage;

        private void ResetLoadout(int playerClass)
        {
            PlayerClassIndex = playerClass;
            WeaponSlot = 0;
            PreviousWeaponSlot = 0;
            QuickDraw = TickTimer.None;
            QuickReturn = TickTimer.None;
            WeaponPickupAt = TickTimer.None;
            if (IsBot && Arena.UsesMap)
            {
                Magazine = BotWeapon.magazine;
                BotFollowingShots = 0;
                ResetBotTactics();
                return;
            }
            for (int index = 0; index < SlotCount; index++)
            {
                var weapon = Arena.GetWeapon(PlayerClassIndex, index);
                CachedAmmo.Set(index, new SlotAmmo
                {
                    Magazine = weapon?.MagazineCapacity ?? 0,
                    Reserve = InitialReserveFor(weapon),
                    Mode = InitialMode(weapon),
                    Spread = weapon?.InitialSpread ?? 0,
                });
            }
            Magazine = MagazineCapacity;
            Reserve = Arena.UsesMap ? CachedAmmo[0].Reserve : InitialReserve;
            SelectedFireMode = CachedAmmo[0].Mode;
            CurrentSpread = CachedAmmo[0].Spread;
            SpreadPulse = TickTimer.None;
            ThrowRelease = TickTimer.None;
            AutoReloadAt = TickTimer.None;
        }

        private int InitialReserveFor(WeaponDefinition weapon)
        {
            if (weapon == null) return 0;
            return AmmoMode == AmmoStorageMode.Clips
                ? weapon.ReserveAmmunition / weapon.MagazineCapacity : weapon.ReserveAmmunition;
        }

        private void SelectWeapon(int slot)
        {
            if (slot < 0 || slot >= SlotCount || slot == WeaponSlot) return;
            var weapon = WeaponForSlot(slot);
            if (weapon == null) return;
            var selected = CachedAmmo[slot];
            if (!weapon.CanBeTakenWhenEmpty && selected.Magazine == 0 && selected.Reserve == 0) return;
            CacheEquippedAmmo();
            PreviousWeaponSlot = WeaponSlot;
            WeaponSlot = slot;
            EquipSlotAmmo(selected, 0.3f);
        }

        public WeaponDefinition WeaponForSlot(int slot)
        {
            int picked = CachedAmmo[slot].PickedWeapon;
            return picked > 0 ? Arena.MatchRuntime.Weapon(picked - 1) : Arena.GetWeapon(PlayerClassIndex, slot);
        }

        private void CacheEquippedAmmo()
        {
            var ammoState = CachedAmmo[WeaponSlot];
            ammoState.Magazine = Magazine;
            ammoState.Reserve = Reserve;
            ammoState.Mode = SelectedFireMode;
            ammoState.Spread = CurrentSpread;
            CachedAmmo.Set(WeaponSlot, ammoState);
        }

        private void EquipSlotAmmo(SlotAmmo selected, float drawDelay)
        {
            Magazine = selected.Magazine;
            Reserve = selected.Reserve;
            SelectedFireMode = selected.Mode;
            CurrentSpread = selected.Spread;
            SpreadPulse = TickTimer.None;
            ThrowRelease = TickTimer.None;
            AutoReloadAt = TickTimer.None;
            ResetReload();
            BurstRemaining = 0;
            TriggerCharge = TickTimer.None;
            ChargeReleased = false;
            FireCooldown = TickTimer.CreateFromSeconds(Runner, drawDelay);
        }

        private void UpdateWeapon(FusionSandboxInput input)
        {
            if (Arena.UsesMap && !ClassSelected)
            {
                ClassSelected = true;
                ResetLoadout(Arena.GetPlayerClass(input.PlayerClass));
            }

            if (Arena.UsesMap)
            {
                if (WeaponsHiddenOnLadder)
                {
                    UpdateAim(input);
                    FireHeldLastTick = input.Fire;
                    FireModeHeld = input.SwitchFireMode;
                    BurstRemaining = 0;
                    TriggerCharge = TickTimer.None;
                    ChargeReleased = false;
                    return;
                }
                if (WeaponPickupAt.IsRunning)
                {
                    if (WeaponPickupAt.Expired(Runner)) FinishWeaponPickup();
                    FireHeldLastTick = input.Fire;
                    return;
                }
                ReleaseThrow(input.LookPitch);
                if (IsQuickAction)
                {
                    UpdateQuickAction();
                    FireHeldLastTick = input.Fire;
                    return;
                }
                if (HasStateAuthority && input.WeaponPickupSerial != 0)
                {
                    Arena.CollectDroppedWeapon(this, ShotPitch(input.LookPitch), input.WeaponPickupSerial);
                    if (WeaponPickupAt.IsRunning) return;
                }
                if (input.WeaponSlot != 0) SelectWeapon(input.WeaponSlot - 1);
                if (Arena.CanFight && (input.QuickMelee || input.QuickThrow) &&
                    StartQuickAction(input.QuickMelee ? 3 : 2, input.LookPitch))
                {
                    FireHeldLastTick = input.Fire;
                    return;
                }
                if (input.WeaponCycle is 1 or -1)
                    SelectWeapon((WeaponSlot + input.WeaponCycle + SlotCount) % SlotCount);
            }
            var weapon = Arena.UsesMap ? CurrentWeapon : null;
            bool autoReload = AutoReloadAt.Expired(Runner);
            if (autoReload)
            {
                AutoReloadAt = TickTimer.None;
                if (Magazine == 0 && Reserve == 0 && weapon.Ballistics == WeaponBallistics.Throwable)
                {
                    SelectWeapon(PreviousWeaponSlot);
                    return;
                }
            }
            if (weapon?.ReloadsPerRound == true)
                UpdateSplitReload(weapon, autoReload || input.Reload, input.Fire && !FireHeldLastTick);
            else
            {
                var reload = ammo.StepReload(Runner, AmmoMode, Magazine, Reserve, MagazineCapacity, ReloadTimer,
                    autoReload || (Arena.UsesMap && input.Reload && !ThrowRelease.IsRunning),
                    weapon?.ReloadSeconds ?? 2.5f);
                Magazine = reload.Magazine;
                Reserve = reload.Reserve;
                ReloadTimer = reload.Timer;
            }

            UpdateAim(input);
            if (input.SwitchFireMode && !FireModeHeld && weapon?.SelectableFireMode == true)
            {
                SelectedFireMode = FireModeSelector.CycleNextMode(SelectedFireMode, weapon.CanAuto, weapon.CanBurst, weapon.CanSingle);
                BurstRemaining = 0;
            }
            FireModeHeld = input.SwitchFireMode;
            bool pressed = input.Fire && !FireHeldLastTick;
            FireHeldLastTick = input.Fire;
            var triggerMode = ResolveTrigger(weapon);
            var trigger = FusionWeaponTrigger.For(triggerMode);
            var triggerState = new TriggerState
            {
                BurstRemaining = BurstRemaining,
                Charge = TriggerCharge,
                ChargeReleased = ChargeReleased
            };
            bool needsShot = trigger.WantsShot(weapon, input.Fire, pressed, Runner, ref triggerState);

            var ballistics = FusionWeaponBallistics.For(weapon?.Ballistics ?? WeaponBallistics.StandardRound);
            bool canFire = Arena.CanFight && (!Arena.UsesMap || !sprinting || Arena.MatchRuntime.FireWhileSprinting);
            if (canFire && needsShot && !ThrowRelease.IsRunning && !AutoReloadAt.IsRunning && !ReloadTimer.IsRunning &&
                FireCooldown.ExpiredOrNotRunning(Runner) &&
                (weapon?.Ballistics != WeaponBallistics.Throwable || CachedAmmo[WeaponSlot].ThrowCooldown.ExpiredOrNotRunning(Runner)))
            {
                if (FusionWeaponAmmo.TrySpendRound(Magazine, Arena.UsesMap && ballistics.UsesAmmunition, out int remaining))
                {
                    FireRound(weapon, ballistics, input.LookPitch, remaining, trigger, ref triggerState);
                    if (pressed && triggerMode != WeaponTrigger.Automatic)
                        SpreadPulse = TickTimer.CreateFromSeconds(Runner, 0.12f);
                }
                else if (pressed)
                    DryFires++;
            }

            BurstRemaining = triggerState.BurstRemaining;
            TriggerCharge = triggerState.Charge;
            ChargeReleased = triggerState.ChargeReleased;
            if (Arena.UsesMap)
            {
                IsFiring = triggerMode == WeaponTrigger.Automatic
                    ? input.Fire && canFire && !IsReloading && Magazine > 0
                    : !SpreadPulse.ExpiredOrNotRunning(Runner);
                PrepareSpread(weapon);
                CurrentSpread = spread.Step(IsFiring, MovementMode == LocomotionMode.Crouch,
                    weapon.SpreadGrowth, weapon.SpreadRecovery, 0);
            }
        }

        internal bool TakeDroppedWeapon(int id, int magazine, int clips, Vector3 direction)
        {
            var runtime = Arena.MatchRuntime;
            var weapon = runtime.Weapon(id);
            int empty = -1;
            int allowed = -1;
            for (int i = 0; i < SlotCount; i++)
            {
                var owned = WeaponForSlot(i);
                if (owned != null && owned.PresentationId == id)
                {
                    AddDroppedAmmo(i, weapon, magazine * clips);
                    return true;
                }
                if (!runtime.AllowsWeaponInSlot(id, i)) continue;
                if (allowed < 0) allowed = i;
                if (empty < 0 && owned == null) empty = i;
            }
            int slot = empty >= 0 ? empty : runtime.AllowsWeaponInSlot(id, WeaponSlot) ? WeaponSlot : allowed;
            if (slot < 0) return false;
            CacheEquippedAmmo();
            var previous = WeaponForSlot(slot);
            var previousAmmo = CachedAmmo[slot];
            if (previous != null && !Arena.DropWeapon(previous.PresentationId, previousAmmo.Magazine,
                    AmmoMode == AmmoStorageMode.Clips ? previousAmmo.Reserve : previousAmmo.Reserve / previous.MagazineCapacity,
                    EyePosition + direction * 0.55f, direction, this, false))
                return false;

            bool grenade = weapon.Ballistics == WeaponBallistics.Throwable;
            var next = new SlotAmmo
            {
                PickedWeapon = id + 1,
                Magazine = grenade ? 1 : magazine,
                Reserve = grenade ? 1 : AmmoMode == AmmoStorageMode.Clips ? clips : clips * weapon.MagazineCapacity,
                Mode = InitialMode(weapon),
                Spread = weapon.InitialSpread
            };
            if (slot == WeaponSlot || runtime.EquipPickedWeapon(previous != null))
            {
                PickupSlot = slot;
                PickupAmmo = next;
                WeaponPickupAt = TickTimer.CreateFromSeconds(Runner, runtime.WeaponPickupRules.switchDelay);
                PickupStarts++;
                return true;
            }
            CachedAmmo.Set(slot, next);
            return true;
        }

        private void AddDroppedAmmo(int slot, WeaponDefinition weapon, int bullets)
        {
            var stored = CachedAmmo[slot];
            pickupAmmo.Configure(AmmoMode, weapon.MagazineCapacity, 0, true);
            pickupAmmo.ReserveCount = slot == WeaponSlot ? Reserve : stored.Reserve;
            var result = pickupAmmo.TryPickUpAmmo(bullets, 1, weapon.PresentationId, weapon.PresentationId,
                weapon.Ballistics == WeaponBallistics.Melee, weapon.Ballistics == WeaponBallistics.Throwable,
                weapon.MagazineCapacity, weapon.MaximumClips);
            if (!result.Consumed) return;
            if (slot == WeaponSlot) Reserve = pickupAmmo.ReserveCount;
            else
            {
                stored.Reserve = pickupAmmo.ReserveCount;
                CachedAmmo.Set(slot, stored);
            }
        }

        private void FinishWeaponPickup()
        {
            WeaponPickupAt = TickTimer.None;
            if (PickupSlot != WeaponSlot) CacheEquippedAmmo();
            PreviousWeaponSlot = WeaponSlot;
            WeaponSlot = PickupSlot;
            var picked = PickupAmmo;
            CachedAmmo.Set(WeaponSlot, picked);
            EquipSlotAmmo(picked, CurrentWeapon.DrawAnimation.length / CurrentWeapon.DrawAnimationSpeed);
        }

        private void ReleaseThrow(float pitch)
        {
            if (!ThrowRelease.Expired(Runner)) return;
            ThrowRelease = TickTimer.None;
            if (!Arena.CanFight) return;
            Magazine--;
            var weapon = CurrentWeapon;
            TryFire(weapon, FusionWeaponBallistics.For(weapon.Ballistics), ShotPitch(pitch));
        }

        private bool StartQuickAction(int slot, float pitch)
        {
            if (WeaponSlot == slot || ThrowRelease.IsRunning) return false;
            var weapon = WeaponForSlot(slot);
            if (weapon == null || weapon.QuickFireAnimation == null) return false;
            bool throwable = weapon.Ballistics == WeaponBallistics.Throwable;
            var saved = CachedAmmo[slot];
            if (throwable && (saved.Magazine == 0 || !saved.ThrowCooldown.ExpiredOrNotRunning(Runner))) return false;

            SelectWeapon(slot);
            if (throwable)
            {
                float draw = weapon.DrawAnimation.length / weapon.DrawAnimationSpeed;
                QuickDraw = TickTimer.CreateFromSeconds(Runner, draw);
                QuickReturn = TickTimer.CreateFromSeconds(Runner, draw + weapon.AimFireAnimation.length / weapon.FireAnimationSpeed);
                BeginThrow(weapon, draw);
            }
            else
            {
                QuickReturn = TickTimer.CreateFromSeconds(Runner, weapon.QuickFireAnimation.length / weapon.FireAnimationSpeed);
                TryFire(weapon, FusionWeaponBallistics.For(weapon.Ballistics), ShotPitch(pitch));
            }
            return true;
        }

        private void UpdateQuickAction()
        {
            if (QuickDraw.Expired(Runner))
            {
                QuickDraw = TickTimer.None;
                ThrowStarts++;
            }
            if (!QuickReturn.Expired(Runner)) return;
            QuickReturn = TickTimer.None;
            if (CurrentWeapon.Ballistics == WeaponBallistics.Throwable && Magazine < MagazineCapacity && Reserve > 0)
            {
                Magazine++;
                Reserve--;
            }
            SelectWeapon(PreviousWeaponSlot);
        }

        private void PrepareSpread(WeaponDefinition weapon)
        {
            spread.SetBaseRange(weapon.SpreadRange.x, weapon.SpreadRange.y);
            spread.ApplyAimState(IsAiming, weapon.AimSpreadMultiplier);
            spread.CurrentSpread = CurrentSpread;
        }

        internal float ShotSpread(WeaponDefinition weapon)
        {
            PrepareSpread(weapon);
            spread.ComputeInaccuracy(weapon.Ballistics == WeaponBallistics.PrecisionRound, IsAiming,
                out float amount, out float maximum);
            return amount * maximum;
        }

        private void ResetReload()
        {
            ReloadTimer = TickTimer.None;
            ReloadPhase = SplitReloadPhase.None;
            EndSplitReload = false;
            SplitRoundsRemaining = 0;
        }

        private void UpdateSplitReload(WeaponDefinition weapon, bool reload, bool firePressed)
        {
            if (ReloadPhase == SplitReloadPhase.None)
            {
                if (reload && Magazine < MagazineCapacity && Reserve > 0)
                {
                    ReloadPhase = SplitReloadPhase.Opening;
                    SplitRoundsRemaining = Mathf.Min(MagazineCapacity - Magazine, Reserve);
                    ReloadTimer = TickTimer.CreateFromSeconds(Runner, weapon.StartReloadAnimation.length);
                }
                return;
            }

            if (firePressed && Magazine > 0) EndSplitReload = true;
            if (!ReloadTimer.Expired(Runner)) return;
            if (ReloadPhase == SplitReloadPhase.Closing)
            {
                if (AmmoMode == AmmoStorageMode.Clips) Reserve--;
                ResetReload();
                return;
            }

            if (ReloadPhase == SplitReloadPhase.Inserting && Magazine < MagazineCapacity && Reserve > 0)
            {
                Magazine++;
                SplitRoundsRemaining--;
                if (AmmoMode == AmmoStorageMode.Bullets) Reserve--;
            }
            if (Magazine >= MagazineCapacity || Reserve <= 0 || SplitRoundsRemaining <= 0 ||
                (ReloadPhase == SplitReloadPhase.Inserting && EndSplitReload))
            {
                ReloadPhase = SplitReloadPhase.Closing;
                ReloadTimer = TickTimer.CreateFromSeconds(Runner, weapon.FinishReloadAnimation.length);
                return;
            }

            ReloadPhase = SplitReloadPhase.Inserting;
            ReloadTimer = TickTimer.CreateFromSeconds(Runner, weapon.InsertReloadSeconds);
        }

        private static FireModeOption InitialMode(WeaponDefinition weapon)
        {
            var preferred = weapon?.Trigger switch
            {
                WeaponTrigger.Automatic => FireModeOption.Auto,
                WeaponTrigger.Burst => FireModeOption.Burst,
                _ => FireModeOption.Single
            };
            return weapon?.SelectableFireMode == true
                ? FireModeSelector.ResolveInitialMode(preferred, weapon.CanAuto, weapon.CanBurst, weapon.CanSingle)
                : preferred;
        }

        private WeaponTrigger ResolveTrigger(WeaponDefinition weapon)
        {
            if (weapon == null) return WeaponTrigger.Automatic;
            if (!weapon.SelectableFireMode) return weapon.Trigger;
            return SelectedFireMode switch
            {
                FireModeOption.Auto => WeaponTrigger.Automatic,
                FireModeOption.Burst => WeaponTrigger.Burst,
                _ => WeaponTrigger.Single
            };
        }

        private void UpdateAim(FusionSandboxInput input)
        {
            bool active = input.AimDownSights && !WeaponsHiddenOnLadder && !IsReloading && CurrentWeapon?.CanAim == true;
            if (HasInputAuthority) predictedAim = active;
            if (HasStateAuthority) Aiming = active;
        }

        private void FireRound(WeaponDefinition weapon, IBallisticsModule ballistics, float lookPitch,
            int remaining, ITriggerModule trigger, ref TriggerState triggerState)
        {
            trigger.CommitShot(ref triggerState);
            float interval = FusionWeaponTrigger.GetShotInterval(weapon?.FireInterval ?? 0.3f,
                attributes.Evaluate(GameplayAttribute.FireRate, 1f));
            FireCooldown = TickTimer.CreateFromSeconds(Runner, interval);
            if (weapon?.Ballistics == WeaponBallistics.Throwable)
            {
                BeginThrow(weapon, 0);
                ThrowStarts++;
                if (weapon.AutoReload)
                    AutoReloadAt = TickTimer.CreateFromSeconds(Runner, weapon.EmptyReloadDelay);
                return;
            }
            Magazine = remaining;
            TryFire(weapon, ballistics, ShotPitch(lookPitch));
            if (remaining == 0)
            {
                triggerState.BurstRemaining = 0;
                if (Reserve > 0 && weapon?.AutoReload == true)
                {
                    float delay = trigger == FusionWeaponTrigger.For(WeaponTrigger.Burst) ? interval : weapon.EmptyReloadDelay;
                    AutoReloadAt = TickTimer.CreateFromSeconds(Runner, delay);
                }
            }
        }

        private void BeginThrow(WeaponDefinition weapon, float draw)
        {
            ThrowRelease = TickTimer.CreateFromSeconds(Runner, draw + weapon.Projectile.releaseDelay);
            var slot = CachedAmmo[WeaponSlot];
            slot.ThrowCooldown = TickTimer.CreateFromSeconds(Runner, weapon.FireInterval * 2);
            CachedAmmo.Set(WeaponSlot, slot);
        }

        private static float ShotPitch(float pitch) => float.IsFinite(pitch) ? Mathf.Clamp(pitch, -80, 80) : 0;

        private void TryFire(WeaponDefinition weapon, IBallisticsModule ballistics, float pitch)
        {
            var direction = Arena.UsesMap ? Quaternion.AngleAxis(pitch, transform.right) * transform.forward : transform.forward;
            TryFire(weapon, ballistics, transform.position, direction);
        }

        private void TryFire(WeaponDefinition weapon, IBallisticsModule ballistics, Vector3 origin, Vector3 direction)
        {
            if (weapon != null)
            {
                LastFiredWeapon = weapon.PresentationId;
                LastShotTick = Runner.Tick.Raw;
                WeaponShots++;
            }
            if (HasStateAuthority)
                FusionWeaponBallistics.Fire(ballistics, this, Arena, weapon, origin, direction, ShotRange, Damage);
        }

        internal bool TryCollectAuthoredAmmo(int bullets, int projectiles, int weaponId, Vector3 position)
        {
            var weapon = CurrentWeapon;
            if (weapon == null) return false;
            pickupAmmo.Configure(AmmoMode, MagazineCapacity, 0, true);
            pickupAmmo.ReserveCount = Reserve;
            var result = pickupAmmo.TryPickUpAmmo(bullets, projectiles, weaponId, weapon.PresentationId,
                weapon.Ballistics == WeaponBallistics.Melee, weapon.Ballistics == WeaponBallistics.Throwable,
                MagazineCapacity, weapon.MaximumClips);
            if (!result.Consumed) return false;
            Reserve = pickupAmmo.ReserveCount;
            LastSupplyPosition = position;
            SupplyPickups++;
            return true;
        }

        internal void TakeWeaponDamage(int damage, FusionSandboxActor attacker, Vector3 directionOrigin, int weaponId,
            float multiplier = 1, bool headshot = false)
        {
            if (attacker != null) Arena.RecordWeaponDamage(attacker, this, damage);
            int applied = ApplyDamage(Mathf.FloorToInt(damage * multiplier), attacker, directionOrigin, weaponId: weaponId);
            if (applied == 0 || attacker == null) return;
            attacker.RecordHitSound();
            if (Health == 0)
            {
                DeathWasHeadshot = headshot;
                Arena.RecordKill(attacker, this);
            }
        }

        internal void TakeProjectileDamage(int damage, FusionSandboxActor attacker, Vector3 origin, int weaponId,
            bool countResonance)
        {
            if (damage <= 0) return;
            if (countResonance && attacker != null) Arena.RecordWeaponDamage(attacker, this, damage);
            if (ApplyDamage(damage, attacker, origin, weaponId: weaponId) == 0 || Health > 0) return;
            if (attacker != null) Arena.RecordKill(attacker, this);
        }
    }
}
