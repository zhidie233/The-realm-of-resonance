using System.Collections.Generic;
using Resonance.Core;
using Resonance.Domain.Match;
using Resonance.Foundation;
using Resonance.Multiplayer.Fusion;
using UnityEngine;

namespace Resonance.UI
{
    public sealed class FusionKillFeed : MonoBehaviour
    {
        [SerializeField] private FusionKillFeedRow template;
        [SerializeField] private Transform panel;
        [SerializeField] private int rowCount;
        [SerializeField] private GameObject personalList;
        [SerializeField] private RectTransform personalPanel;
        [SerializeField] private FusionKillNotice personalTemplate;
        [SerializeField] private FusionKillNotice personalQueue;
        [SerializeField] private float personalDuration;
        [SerializeField] private bool showKillReport;
        private readonly Queue<(string Victim, string Weapon, bool Headshot)> queuedKills =
            new Queue<(string Victim, string Weapon, bool Headshot)>();
        private FusionKillFeedRow[] rows;
        private int nextRow;
        private FusionSandboxArena arena;
        private ProjectConfigRoot config;

        internal void Bind(FusionSandboxArena match, ProjectConfigRoot projectConfig)
        {
            arena = match;
            config = projectConfig;
            rows = new FusionKillFeedRow[rowCount];
            for (int index = 0; index < rows.Length; index++)
                rows[index] = Instantiate(template, panel, false);
            personalList.SetActive(config.personalKillFeedDisplay == KillNotice.List);
            arena.NoticeReceived += OnNotice;
        }

        private void OnDestroy()
        {
            if (arena != null) arena.NoticeReceived -= OnNotice;
        }

        private void OnNotice(MatchNotice notice, string player, string victim, int teamId, int detail, bool headshot)
        {
            var team = (Team)teamId;
            if (notice == MatchNotice.Kill)
            {
                arena.TryGetLocalCombatState(out var local);
                var weapon = config.GetWeapon(detail);
                if (showKillReport)
                    NextRow().ShowKill(player, victim, team, local?.DisplayName, weapon, headshot, config);
                if (local != null && local.DisplayName == player)
                    ShowLocalKill(victim, weapon.Name, headshot);
                return;
            }
            if (!showKillReport) return;
            string message = notice switch
            {
                MatchNotice.Join => arena.Mode == GameMode.FreeMatch
                    ? GameTexts.JoinedInMatch : string.Format("{0} {1}", GameTexts.JoinIn, team.GetTeamName()),
                MatchNotice.FlagPickup => string.Format(GameTexts.ObtainedFlag, ((Team)detail).GetTeamName()),
                MatchNotice.FlagCapture => GameTexts.CaptureTheFlag,
                MatchNotice.Fall => GameTexts.DeathByFall,
                MatchNotice.Suicide => GameTexts.CommittedSuicide,
                _ => throw new System.ArgumentOutOfRangeException(nameof(notice))
            };
            NextRow().ShowMessage(player, message, team);
        }

        private FusionKillFeedRow NextRow()
        {
            var row = rows[nextRow];
            nextRow = (nextRow + 1) % rows.Length;
            return row;
        }

        private void ShowLocalKill(string victim, string weapon, bool headshot)
        {
            if (config.personalKillFeedDisplay == KillNotice.List)
            {
                var entry = Instantiate(personalTemplate, personalPanel, false);
                entry.transform.SetAsFirstSibling();
                entry.ShowInList(victim, headshot, config);
            }
            else if (config.personalKillFeedDisplay == KillNotice.Queue)
            {
                queuedKills.Enqueue((victim, weapon, headshot));
                if (queuedKills.Count == 1) ShowNextLocalKill();
            }
        }

        private void ShowNextLocalKill()
        {
            var kill = queuedKills.Peek();
            personalQueue.ShowInQueue(kill.Victim, kill.Weapon, kill.Headshot, config, personalDuration, () =>
            {
                queuedKills.Dequeue();
                if (queuedKills.Count > 0) ShowNextLocalKill();
            });
        }
    }
}
