using System;
using System.Collections.Generic;
using VContainer;
using Resonance.Core;
using Resonance.Domain.Match;
using Resonance.Foundation;
using Resonance.Multiplayer.Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Resonance.UI
{
    public sealed class FusionPauseMenu : MonoBehaviour
    {
        [Serializable]
        private struct Window
        {
            public string name;
            public GameObject content;
            public Button button;
        }

        [SerializeField] private GameObject content;
        [SerializeField] private GameObject[] layoutRoots;
        [SerializeField] private Window[] windows;
        [SerializeField] private string firstWindow;
        [SerializeField] private ConfirmationWindow leaveConfirmation;
        [SerializeField] private TMP_Text roomName;
        [SerializeField] private TMP_Text modeName;
        [SerializeField] private TMP_Text capacity;
        [SerializeField] private GameObject changeTeam;
        [SerializeField] private GameObject spectator;
        [SerializeField] private Button resume;
        [SerializeField] private Button joinFree;
        [SerializeField] private Button joinFirst;
        [SerializeField] private Button joinSecond;
        [SerializeField] private bool leaveSpectatorWithEscape;
        [SerializeField] private GameObject freeTable;
        [SerializeField] private GameObject firstTable;
        [SerializeField] private GameObject secondTable;
        [SerializeField] private Transform freeRows;
        [SerializeField] private Transform firstRows;
        [SerializeField] private Transform secondRows;
        [SerializeField] private FusionScoreboardRow rowTemplate;
        private readonly List<FusionSandboxActor> roster = new List<FusionSandboxActor>();
        private readonly Dictionary<FusionSandboxActor, FusionScoreboardRow> rows = new Dictionary<FusionSandboxActor, FusionScoreboardRow>();
        private readonly List<FusionSandboxActor> departed = new List<FusionSandboxActor>();
        private FusionSandboxArena arena;
        private bool showingScoreboard;
        private int killReward;
        private Action leave;
        private bool scoreboardOnly;
        private ProjectConfigRoot config;
        private bool choosingTeam;
        private int? requestedTeam;

        internal bool IsOpen { get; private set; }

        internal void Bind(FusionSandboxArena matchArena, Action leaveRoom)
        {
            arena = matchArena;
            leave = leaveRoom;
            config = RuntimeScope.Root.Container.Resolve<ProjectConfigRoot>();
            killReward = config.matchScore.KillReward;
            Close();
        }

        internal void SetOpen(bool open)
        {
            if (arena == null) return;
            if (!open)
            {
                if (arena.LocalNeedsTeam) return;
                Close();
                return;
            }

            IsOpen = true;
            scoreboardOnly = false;
            arena.LocalMenuOpen = true;
            GameCursor.SetLocked(false);
            ShowLayouts(true);
            roomName.text = arena.RoomName.ToUpperInvariant();
            modeName.text = config.gameModeTable.Find(entry => entry.gameMode == arena.Mode).ModeName.ToUpperInvariant();
            bool free = arena.Mode == GameMode.FreeMatch;
            int versus = free ? arena.RoomCapacity - 1 : arena.RoomCapacity / 2;
            capacity.text = free ? $"1 VS {versus}" : $"{versus} VS {versus}";
            OpenWindow(firstWindow);
            UpdateTeamButtons();
        }

        internal void Toggle()
        {
            if (arena.LocalIsSpectator && leaveSpectatorWithEscape) LeaveSpectator();
            else SetOpen(!IsOpen);
        }

        internal void UpdateTeamSelection()
        {
            if (requestedTeam.HasValue && arena.TryGetLocalCombatState(out var actor) && actor.Team == requestedTeam)
                Close();
            if (arena.LocalNeedsTeam && !IsOpen) SetOpen(true);
        }

        private void UpdateTeamButtons()
        {
            bool free = arena.Mode == GameMode.FreeMatch;
            bool needsTeam = arena.LocalNeedsTeam;
            bool showJoin = needsTeam || (choosingTeam && arena.LocalCanSwitchTeam);
            changeTeam.SetActive(!choosingTeam && arena.LocalCanSwitchTeam);
            spectator.SetActive(needsTeam);
            resume.interactable = !needsTeam;
            joinFree.gameObject.SetActive(showJoin && free);
            joinFirst.gameObject.SetActive(showJoin && !free);
            joinSecond.gameObject.SetActive(showJoin && !free);
            if (!showJoin) return;
            bool joined = arena.TryGetLocalCombatState(out var actor);
            joinFirst.interactable = !joined || actor.Team != (int)Team.Team1;
            joinSecond.interactable = !joined || actor.Team != (int)Team.Team2;
        }

        public void ChangeTeam()
        {
            choosingTeam = true;
            OpenWindow("scoreboard");
            UpdateTeamButtons();
        }

        public void JoinTeam(int team)
        {
            requestedTeam = team == (int)Team.All ? 0 : team;
            arena.RequestTeam(team);
        }

        public void EnterSpectator()
        {
            arena.SetLocalSpectator(true);
            Close();
        }

        public void LeaveSpectator()
        {
            if (config.onLeaveSpectatorMode == LeaveSpectatorModeAction.ReturnToLobby)
            {
                GameCursor.SetLocked(false);
                leaveConfirmation.AskConfirmation(GameTexts.LeaveMatchWarning, leave, () => GameCursor.SetLocked(true));
                return;
            }
            arena.SetLocalSpectator(false);
            SetOpen(true);
        }

        internal void SetScoreboardVisible(bool show)
        {
            if (IsOpen || scoreboardOnly == show) return;
            scoreboardOnly = show;
            if (!show)
            {
                content.SetActive(false);
                return;
            }

            ShowLayouts(false);
            joinFree.gameObject.SetActive(false);
            joinFirst.gameObject.SetActive(false);
            joinSecond.gameObject.SetActive(false);
            OpenWindow("scoreboard");
        }

        public void OpenWindow(string name)
        {
            showingScoreboard = name == "scoreboard";
            foreach (var window in windows)
            {
                bool selected = window.name == name;
                if (window.content != null) window.content.SetActive(selected);
                if (window.button != null) window.button.interactable = !selected;
            }
            content.SetActive(true);
            if (showingScoreboard) RenderScoreboard();
        }

        private void LateUpdate()
        {
            if (IsOpen && arena.IsSpawned) UpdateTeamButtons();
            if (showingScoreboard && content.activeInHierarchy && arena.IsSpawned) RenderScoreboard();
        }

        private void RenderScoreboard()
        {
            if (arena == null || arena.Object == null || !arena.Object.IsValid || rowTemplate == null) return;
            bool free = arena.Mode == GameMode.FreeMatch;
            freeTable.SetActive(free);
            firstTable.SetActive(!free);
            secondTable.SetActive(!free);
            arena.CollectScoreboard(roster);
            arena.TryGetLocalCombatState(out var local);
            int headshotBonus = config.matchScore.HeadshotExtraReward;
            roster.Sort((left, right) => GetScore(right).CompareTo(GetScore(left)));
            foreach (var actor in roster)
            {
                var parent = free ? freeRows : actor.Team == 1 ? firstRows : secondRows;
                if (!rows.TryGetValue(actor, out var row))
                {
                    row = Instantiate(rowTemplate, parent, false);
                    rows.Add(actor, row);
                    row.gameObject.SetActive(true);
                }
                if (row.transform.parent != parent) row.transform.SetParent(parent, false);
                row.transform.SetAsLastSibling();
                row.Render(actor, actor == local, GetScore(actor));
            }

            departed.Clear();
            foreach (var entry in rows)
                if (!roster.Contains(entry.Key)) departed.Add(entry.Key);
            foreach (var actor in departed)
            {
                Destroy(rows[actor].gameObject);
                rows.Remove(actor);
            }

            int GetScore(FusionSandboxActor actor) => FusionScoreboardRow.GetScore(actor, killReward, headshotBonus);
        }

        public void Resume() => SetOpen(false);

        public void AskToLeave() => leaveConfirmation.AskConfirmation(GameTexts.LeaveMatchWarning, () => leave?.Invoke());

        public void Suicide()
        {
            if (arena == null) return;
            arena.RequestLocalSuicide();
            Close();
        }

        private void ShowLayouts(bool full)
        {
            for (int index = 0; index < layoutRoots.Length; index++)
                if (layoutRoots[index] != null) layoutRoots[index].SetActive(index == 1 || full);
        }

        private void Close()
        {
            content.SetActive(false);
            leaveConfirmation.content.SetActive(false);
            if (IsOpen && arena != null)
            {
                arena.LocalMenuOpen = false;
                GameCursor.SetLocked(true);
            }
            IsOpen = false;
            scoreboardOnly = false;
            choosingTeam = false;
            requestedTeam = null;
        }
    }
}
