using System;
using System.Collections.Generic;
using Resonance.Core;
using Resonance.Foundation;
using Resonance.Multiplayer.Fusion;
using UnityEngine;

namespace Resonance.UI
{
    public sealed class FusionMatchMarkers : MonoBehaviour
    {
        [Serializable]
        private struct Nameplate
        {
            public NameplateStyle style;
            public Vector3 anchor;
            public float distanceModifier;
            public float hideDistance;
        }

        [Serializable]
        private struct FlagMarker
        {
            public Texture2D icon;
            public Vector3 anchor;
            public Vector2 size;
        }

        [SerializeField] private Nameplate[] nameplates;
        [SerializeField] private FlagMarker[] flags;
        [SerializeField] private GameObject deathIcon;
        private readonly List<FusionSandboxActor> roster = new List<FusionSandboxActor>();
        private readonly Dictionary<FusionSandboxActor, int> deaths = new Dictionary<FusionSandboxActor, int>();
        private FusionSandboxArena arena;
        private ProjectConfigRoot config;

        internal void Bind(FusionSandboxArena match, ProjectConfigRoot projectConfig)
        {
            arena = match;
            config = projectConfig;
        }

        private void LateUpdate()
        {
            if (!arena.IsSpawned || arena.Mode == GameMode.FreeMatch ||
                !arena.TryGetLocalCombatState(out var local))
            {
                roster.Clear();
                return;
            }
            arena.CollectScoreboard(roster);
            foreach (var actor in roster)
            {
                if (actor == local || actor.Team != local.Team) continue;
                if (deaths.TryGetValue(actor, out int previous) && actor.Deaths > previous && config.deathIconsEnabled)
                    Instantiate(deathIcon, actor.transform.position, actor.transform.rotation, transform);
                deaths[actor] = actor.Deaths;
            }
        }

        private void OnGUI()
        {
            if (!arena.IsSpawned || Event.current.type != EventType.Repaint) return;
            Camera camera = arena.PresentationCamera;
            if (arena.Mode == GameMode.CaptureMatch)
            {
                DrawFlag(0, camera);
                DrawFlag(1, camera);
            }
            if (!arena.TryGetLocalCombatState(out var local) || local.Health <= 0 ||
                arena.LocalMenuOpen || arena.IsRoundFinished || arena.IsMatchFinished) return;
            foreach (var actor in roster)
                if (actor != local && actor.Health > 0 && actor.Team == local.Team) DrawNameplate(actor, camera);
        }

        private void DrawNameplate(FusionSandboxActor actor, Camera camera)
        {
            int team = actor.Team == (int)Team.Team2 ? 1 : 0;
            var nameplate = nameplates[actor.IsBot ? team + 2 : team];
            var style = nameplate.style;
            var point = camera.WorldToScreenPoint(actor.transform.TransformPoint(nameplate.anchor));
            if (point.z <= 0) return;
            float distance = Vector3.Distance(actor.transform.position, camera.transform.position);
            if (distance >= nameplate.hideDistance)
            {
                float size = style.IndicatorIconSize;
                GUI.DrawTexture(new Rect(point.x - size * 0.5f, Screen.height - point.y - size * 0.5f, size, size),
                    style.IndicatorIcon);
                return;
            }
            float y = Screen.height - point.y - Mathf.Clamp(distance - 0.1f, 1, 12) * nameplate.distanceModifier;
            GUI.Label(new Rect(point.x - 5, y - (config.allyHealthBars ? 15 : 10), 10, 11), actor.DisplayName, style.style);
            if (!config.allyHealthBars) return;
            var originalColor = GUI.color;
            GUI.color = style.HealthBackColor;
            GUI.DrawTexture(new Rect(point.x - 50, y, 100, style.HealthBarThickness), style.HealthBarTexture);
            GUI.color = style.HealthBarColor;
            GUI.DrawTexture(new Rect(point.x - 50, y, actor.Health, style.HealthBarThickness), style.HealthBarTexture);
            GUI.color = originalColor;
        }

        private void DrawFlag(int index, Camera camera)
        {
            if (arena.LocalCarriesFlag(index)) return;
            var marker = flags[index];
            var world = arena.GetFlagVisual(index).TransformPoint(marker.anchor);
            var point = camera.WorldToScreenPoint(world);
            if (point.z <= 0) return;
            var originalColor = GUI.color;
            GUI.color = ((Team)(index + 1)).GetTeamColor();
            GUI.DrawTexture(new Rect(point.x - 5, Screen.height - point.y - 7, 13 + marker.size.x, 13 + marker.size.y), marker.icon);
            GUI.color = originalColor;
        }
    }
}
