using Cysharp.Threading.Tasks;
using Fusion;
using Resonance.Core;
using Resonance.Foundation;
using Resonance.Multiplayer;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Resonance.UI
{
    public sealed class FusionSandboxReturn : MonoBehaviour
    {
        private ScopedFusionNetworkSession match;
        private NetworkRunner watchedRunner;
        private FusionMatchHudSource hud;
        private int closeVersion;
        private float nextPingSample;
        private float highPingSince;
        private float lastInputTime;
        private bool wasWatchingIdle;
        private static string kickMessage;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetKickMessage() => kickMessage = null;

        internal static string ConsumeKickMessage()
        {
            string result = kickMessage;
            kickMessage = null;
            return result;
        }

        internal static void Watch(ScopedFusionNetworkSession session, FusionMatchHudSource hud = null)
        {
            var scope = RuntimeScope.Root;
            if (!scope.TryGetComponent<FusionSandboxReturn>(out var monitor))
                monitor = scope.gameObject.AddComponent<FusionSandboxReturn>();
            monitor.match = session;
            monitor.watchedRunner = session.Runner;
            monitor.hud = hud;
            monitor.closeVersion = session.CloseVersion;
            monitor.nextPingSample = 0;
            monitor.highPingSince = float.PositiveInfinity;
            monitor.lastInputTime = Time.time;
            monitor.wasWatchingIdle = false;
            monitor.hud?.PauseMenu.Bind(hud.Arena, monitor.Leave);
            monitor.hud?.BindSummary(monitor.Leave);
        }

        private void Update()
        {
            if (match == null) return;
            if (closeVersion != match.CloseVersion)
            {
                match = null;
                return;
            }

            if (match.IsMigrating) return;
            if (!match.IsOpen)
            {
                Leave();
                return;
            }

            if (watchedRunner != match.Runner)
            {
                if (!FusionLobbyPanel.TryFindArena(out var arena)) return;
                SceneManager.SetActiveScene(arena);
                Watch(match, arena.name == "FusionSandbox" ? null : FusionMatchHudSource.Attach(arena, match));
            }
            if (hud == null) return;
            UpdatePing();
            if (hud == null) return;
            UpdateIdle();
            if (hud == null) return;
            if (hud.Arena.LocalSuicideLimitReached)
            {
                Leave();
                return;
            }
            if (hud.Arena.LocalChatOpen) return;
            if (!hud.Arena.IsSpawned || hud.Arena.IsMatchFinished) return;
            var menu = hud.PauseMenu;
            menu.UpdateTeamSelection();
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                menu.Toggle();
            menu.SetScoreboardVisible(InputHandler.isButton("Scoreboard"));
        }

        private void UpdatePing()
        {
            float now = Time.unscaledTime;
            if (now >= nextPingSample)
            {
                nextPingSample = now + 5;
                int ping = match.Ping;
                if (match.MaximumPing is int limit && limit > 0 && ping >= limit)
                    highPingSince = Mathf.Min(now, highPingSince);
                else
                    highPingSince = float.PositiveInfinity;
                hud.RenderPing(ping, !float.IsPositiveInfinity(highPingSince));
            }

            if (now - highPingSince < 10) return;
            kickMessage = "ping kick";
            Leave();
        }

        private void UpdateIdle()
        {
            float now = Time.time;
            if (!hud.WatchesIdlePlayers)
            {
                lastInputTime = now;
                if (wasWatchingIdle) hud.RenderIdleWarning(float.PositiveInfinity);
                wasWatchingIdle = false;
                return;
            }
            wasWatchingIdle = true;
            var mouse = Mouse.current;
            if (Keyboard.current?.anyKey.isPressed == true ||
                (mouse != null && (mouse.delta.ReadValue() != Vector2.zero || mouse.scroll.ReadValue() != Vector2.zero ||
                    mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed ||
                    mouse.forwardButton.isPressed || mouse.backButton.isPressed)))
                lastInputTime = now;

            float remaining = hud.IdleLimit - (now - lastInputTime);
            hud.RenderIdleWarning(remaining);
            if (remaining > 0f) return;
            GameCursor.SetLocked(false);
            kickMessage = "afk kick";
            Leave();
        }

        private void Leave()
        {
            if (match == null) return;
            var session = match;
            match = null;
            hud = null;
            ReturnAsync(session).Forget();
        }

        private static async UniTask ReturnAsync(ScopedFusionNetworkSession session)
        {
            await session.CloseAsync();
            await SceneManager.LoadSceneAsync("MainMenu");
        }
    }
}
