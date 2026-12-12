using System;
using R3;
using Resonance.Foundation;
using UnityEngine;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Resonance.Runtime")]
[assembly: InternalsVisibleTo("Resonance.UI")]
[assembly: InternalsVisibleTo("Resonance.Bootstrap")]
[assembly: InternalsVisibleTo("Resonance.Tests.PlayMode")]
[assembly: InternalsVisibleTo("Resonance.Legacy.MatchAssets")]

namespace Resonance.Core
{
    internal readonly struct WeaponHudValue
    {
        internal readonly int Magazine;
        internal readonly int MagazineSize;
        internal readonly int Reserve;
        internal readonly bool Infinite;
        internal readonly bool Melee;
        internal readonly string FireMode;

        internal WeaponHudValue(int magazine, int magazineSize, int reserve, bool infinite, bool melee, string fireMode)
        {
            Magazine = magazine;
            MagazineSize = magazineSize;
            Reserve = reserve;
            Infinite = infinite;
            Melee = melee;
            FireMode = fireMode;
        }
    }

    internal readonly struct HealthHudValue
    {
        internal readonly int Health;
        internal readonly float Fill;
        internal readonly Color Color;

        internal HealthHudValue(int health, float fill, Color color)
        {
            Health = health;
            Fill = fill;
            Color = color;
        }
    }

    internal enum RoundResult { Playing, Victory, Defeat, Draw, BotVictory }

    internal readonly struct MatchStatusHudValue
    {
        internal readonly bool IsWaiting;
        internal readonly GameMode Mode;
        internal readonly int FirstTeamScore;
        internal readonly int SecondTeamScore;
        internal readonly string LeaderName;
        internal readonly string WaitingMessage;
        internal readonly int SpawnProtection;
        internal readonly bool IsDead;
        internal readonly int RespawnSeconds;
        internal readonly RoundResult Result;
        internal readonly int RoundBreakSeconds;
        internal readonly bool IsAiming;
        internal readonly string WinnerName;

        internal MatchStatusHudValue(bool isWaiting, GameMode mode, int firstTeamScore, int secondTeamScore,
            string leaderName, string waitingMessage, int spawnProtection, bool isDead = false, int respawnSeconds = 0,
            RoundResult result = RoundResult.Playing, int roundBreakSeconds = 0, bool isAiming = false, string winnerName = null)
        {
            IsWaiting = isWaiting;
            Mode = mode;
            FirstTeamScore = firstTeamScore;
            SecondTeamScore = secondTeamScore;
            LeaderName = leaderName;
            WaitingMessage = waitingMessage;
            SpawnProtection = spawnProtection;
            IsDead = isDead;
            RespawnSeconds = respawnSeconds;
            Result = result;
            RoundBreakSeconds = roundBreakSeconds;
            IsAiming = isAiming;
            WinnerName = winnerName;
        }
    }

    internal sealed class MatchHudState : IDisposable
    {
        private readonly ReactiveProperty<WeaponHudValue?> weapon = new ReactiveProperty<WeaponHudValue?>(null);
        private readonly ReactiveProperty<HealthHudValue?> health = new ReactiveProperty<HealthHudValue?>(null);
        private readonly ReactiveProperty<float> resonance = new ReactiveProperty<float>(0);
        private readonly ReactiveProperty<int?> countdown = new ReactiveProperty<int?>(null);

        private readonly ReactiveProperty<MatchStatusHudValue?> matchStatus = new ReactiveProperty<MatchStatusHudValue?>(null);

        internal ReadOnlyReactiveProperty<MatchStatusHudValue?> MatchStatus => matchStatus;
        internal ReadOnlyReactiveProperty<WeaponHudValue?> Weapon => weapon;
        internal ReadOnlyReactiveProperty<HealthHudValue?> Health => health;
        internal ReadOnlyReactiveProperty<float> Resonance => resonance;
        internal ReadOnlyReactiveProperty<int?> Countdown => countdown;

        internal void SetWeapon(WeaponHudValue? value) => weapon.Value = value;
        internal void SetHealth(HealthHudValue value) => health.Value = value;
        internal void SetResonance(float value) => resonance.Value = value;
        internal void SetCountdown(int count) => countdown.Value = count;

        internal void SetMatchStatus(MatchStatusHudValue value) => matchStatus.Value = value;

        internal void ClearPlayerValues()
        {
            weapon.Value = null;
            health.Value = null;
        }

        internal void Reset()
        {
            ClearPlayerValues();
            resonance.Value = 0;
            countdown.Value = null;
            matchStatus.Value = null;
        }

        public void Dispose()
        {
            weapon.Dispose();
            health.Dispose();
            resonance.Dispose();
            countdown.Dispose();
            matchStatus.Dispose();
        }
    }
}
