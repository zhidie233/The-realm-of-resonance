using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Resonance.Core;
using Resonance.Multiplayer;
using Resonance.Multiplayer.Fusion;
using Resonance.Domain.Networking;
using Resonance.Domain.Match;
using Resonance.Foundation;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

namespace Resonance.UI
{
    public sealed partial class FusionLobbyPanel : MonoBehaviour
    {
        private static readonly string[] ArenaPaths =
        {
            "Assets/Scenes/Test.unity", "Assets/Scenes/OldQuarter.unity", "Assets/Scenes/FusionSandbox.unity"
        };
        [SerializeField] private LobbyUI view;
        [SerializeField] private LobbyRoomList roomList;
        [SerializeField] private LobbyRoomCreatorUI creator;
        [SerializeField] private AudioSource backgroundMusic;
        private FusionReadyRoomView readyRoomView;
        private bool opening;
        private bool rememberNickname;
        private bool checkingNickname;
        private bool roomListVisible;
        private IReadOnlyList<NetworkRoomSummary> displayedRooms;
        private ProjectConfigRoot config;
        private CancellationTokenSource search;
        private NetworkRoomSummary? passwordRoom;

        private void OnEnable() => EventBus.Subscribe<GameSettingsChangedEvent>(OnAudioSettingsChanged);
        private void OnDisable()
        {
            EventBus.Unsubscribe<GameSettingsChangedEvent>(OnAudioSettingsChanged);
            search?.Cancel();
        }

        private void Start()
        {
            config = RuntimeScope.Root.Container.Resolve<ProjectConfigRoot>();
            readyRoomView = view.GetComponentInChildren<FusionReadyRoomView>(true);
            BindRoomOptions(config);
            view.InitializeFusion(this);
            BindPlayerName();
            if (FusionSandboxReturn.ConsumeKickMessage() is string kickMessage) view.ShowPopUpWindow(kickMessage);
            GameCursor.SetLocked(false);
            var settings = config.RuntimeSettings;
            view.LoadSettings();
            ApplyMusicVolume(settings);
            backgroundMusic.Play();
        }

        private void BindPlayerName()
        {
            var field = view.PlayerNameField;
            if (field == null) return;
            string remembered = PlayerPrefs.GetString(NetProtocol.GetUniqueKey("remembernick"));
            rememberNickname = !string.IsNullOrEmpty(remembered);
            if (rememberNickname)
            {
                field.SetTextWithoutNotify(remembered);
                view.ShowFusionLogin();
                ConfirmNickname(remembered);
                return;
            }

            var previous = config.persistNickname ? PlayerPrefs.GetString(NetProtocol.GetUniqueKey("playername")) : string.Empty;
            if (string.IsNullOrWhiteSpace(previous))
                previous = string.Format(config.visitorNameFormat, UnityEngine.Random.Range(1, 9999));
            field.SetTextWithoutNotify(previous);
            view.ShowFusionLogin();
        }

        internal void ConfirmNickname(string value) => ConfirmNicknameAsync(value).Forget();

        private async UniTask ConfirmNicknameAsync(string value)
        {
            string nickname = value.Replace("\n", string.Empty).Trim();
            if (nickname.Length == 0 || checkingNickname) return;
            if (nickname.Length > 32) nickname = nickname.Substring(0, 32);
            if (config.guardDuplicateSessions)
            {
                checkingNickname = true;
                view.SetFusionBusy(true);
                using var request = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
                request.CancelAfter(TimeSpan.FromSeconds(15));
                try
                {
                    if (await FusionLobbyStatisticsConnection.IsNicknameOnlineAsync(nickname, request.Token))
                    {
                        view.ShowFusionMessage(GameTexts.AnotherSessionOpen);
                        return;
                    }
                }
                catch (OperationCanceledException) when (this)
                {
                    view.ShowFusionMessage("查询昵称在线状态超时。");
                    return;
                }
                catch (Exception error) when (this)
                {
                    view.ShowFusionMessage(error.Message);
                    return;
                }
                finally
                {
                    checkingNickname = false;
                    if (this) view.SetFusionBusy(false);
                }
            }
            view.PlayerNameField.SetTextWithoutNotify(nickname);
            if (view.PlayerNameText != null) view.PlayerNameText.text = nickname;
            PlayerPrefs.SetString(NetProtocol.GetUniqueKey("playername"), nickname);
            if (rememberNickname) PlayerPrefs.SetString(NetProtocol.GetUniqueKey("remembernick"), nickname);
            view.ShowFusionHome(config.guardDuplicateSessions ? nickname : null);
        }

        internal void SetRememberNickname(bool value) => rememberNickname = value;

        internal void SignOut()
        {
            PlayerPrefs.SetString(NetProtocol.GetUniqueKey("remembernick"), string.Empty);
            BindPlayerName();
        }

        private void OnAudioSettingsChanged(GameSettingsChangedEvent _) =>
            ApplyMusicVolume(RuntimeScope.Root.Container.Resolve<ProjectConfigRoot>().RuntimeSettings);

        private void ApplyMusicVolume(RuntimeSettingsProfile settings) =>
            backgroundMusic.volume = (float)settings.GetSettingOf("音乐音量");

        internal void Host() => OpenRoomAsync(NetworkSessionMode.Host, creator.RoomName).Forget();
        private void Update()
        {
            if (roomListVisible && !opening) Refresh();
        }

        public void Refresh()
        {
            if (!roomListVisible) return;
            var rooms = view.FusionRooms;
            if (rooms == displayedRooms) return;
            displayedRooms = rooms;
            RenderRooms(rooms ?? Array.Empty<NetworkRoomSummary>());
        }

        internal void QuickPlay() => QuickPlayAsync().Forget();
        private void Join(NetworkRoomSummary room)
        {
            if (ExceedsPingLimit(room))
            {
                view.ShowPopUpWindow("max room ping");
                return;
            }
            if (!room.CanJoin) return;
            if (room.RequiresPassword)
            {
                passwordRoom = room;
                view.ShowRoomPassword();
                return;
            }
            OpenRoomAsync(NetworkSessionMode.Client, room.Name, room.Region).Forget();
        }

        private bool ExceedsPingLimit(NetworkRoomSummary room) =>
            room.MaximumPing is int maximum && maximum > 0 && view.FusionPing is int ping && ping >= maximum;

        internal void JoinWithPassword(string password)
        {
            if (!passwordRoom.HasValue) return;
            if (string.IsNullOrEmpty(password))
            {
                view.ShowWrongRoomPassword();
                return;
            }
            var room = passwordRoom.Value;
            if (ExceedsPingLimit(room))
            {
                view.ShowPopUpWindow("max room ping");
                return;
            }
            OpenRoomAsync(NetworkSessionMode.Client, room.Name, room.Region, password: password).Forget();
        }

        internal void SetRoomListVisible(bool visible)
        {
            roomListVisible = visible;
            if (visible)
                Refresh();
        }

        private async UniTask QuickPlayAsync()
        {
            if (opening || search != null) return;
            search?.Cancel();
            using var request = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            search = request;
            try
            {
                view.SeekingMatchUI.SetActive(true);
                await UniTask.Delay(TimeSpan.FromSeconds(3), cancellationToken: request.Token);
                var available = view.FusionRooms;
                if (available == null)
                {
                    var directory = RuntimeScope.Root.Container.Resolve<INetworkRoomDirectory>();
                    available = await directory.ListAsync(view.FusionRegion, request.Token);
                }
                if (!this || search != request || request.IsCancellationRequested) return;
                var rooms = available.Where(item => item.CanJoin && !item.RequiresPassword && !ExceedsPingLimit(item)).ToArray();
                view.SeekingMatchUI.SetActive(false);
                if (rooms.Length > 0)
                {
                    var room = rooms[UnityEngine.Random.Range(0, rooms.Length)];
                    await OpenRoomAsync(NetworkSessionMode.Client, room.Name, room.Region);
                }
                else
                {
                    var room = BuildRandomRoomInfo();
                    await OpenRoomAsync(NetworkSessionMode.Host, room.roomName, authoredRoom: room);
                }
            }
            catch (OperationCanceledException)
            {
                if (this && search == request && !request.IsCancellationRequested)
                    view.ShowFusionMessage("查找房间超时。");
            }
            catch (Exception error)
            {
                if (this && search == request && !request.IsCancellationRequested) view.ShowFusionMessage(error.Message);
            }
            finally
            {
                if (search == request)
                {
                    search = null;
                    if (this) view.SeekingMatchUI.SetActive(false);
                }
            }
        }

        private void RenderRooms(IReadOnlyList<NetworkRoomSummary> rooms)
        {
            roomList.Render(rooms.Select(room =>
            {
                string scene = room.SceneBuildIndex < 0 ? null :
                    Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(room.SceneBuildIndex));
                string map = string.IsNullOrEmpty(scene) ? "—" :
                    config.SceneTable.FirstOrDefault(item => item.RealSceneName == scene)?.ShowName ?? scene;
                var mode = config.gameModeTable.Find(item => item.gameMode == room.Mode);
                string goal = room.Goal.HasValue ? $"{room.Goal.Value} {mode?.GoalName}".TrimEnd() : string.Empty;
                string pingLimit = room.MaximumPing.HasValue ? $"{room.MaximumPing.Value} ms" : string.Empty;
                return new LobbyRoomRow(room, () => Join(room), map, mode?.ModeName, goal, pingLimit, room.RequiresPassword);
            }).ToArray());
        }

        private async UniTask OpenRoomAsync(NetworkSessionMode mode, string roomName, string roomRegion = null,
            GameRoomInfo? authoredRoom = null, string password = null)
        {
            if (opening) return;
            bool hosting = mode == NetworkSessionMode.Host;
            if (string.IsNullOrWhiteSpace(roomName))
            {
                view.ShowFusionMessage("请输入房间名称。");
                return;
            }
            var original = gameObject.scene;
            var room = hosting ? authoredRoom ?? creator.BuildRoomInfo() : default;
            int arenaIndex = hosting ? SceneUtility.GetBuildIndexByScenePath($"Assets/Scenes/{room.sceneName}.unity") : -1;
            int playerCapacity = hosting ? room.maxPlayers : 4;
            MatchSessionRules? rules = hosting
                ? new MatchSessionRules(room.gameMode, room.time, room.goal,
                    config.gameModeTable.Find(item => item.gameMode == room.gameMode).MinPlayersToStart,
                    room.withBots, room.roundStyle)
                : (MatchSessionRules?)null;
            var session = RuntimeScope.Root.Container.Resolve<INetworkSession>();
            var options = new NetworkSessionOptions(roomName.Trim(), mode, playerCapacity, arenaIndex,
                region: roomRegion ?? view.FusionRegion, matchRules: rules,
                isPublic: hosting, waitInReadyRoom: config.lobbyAccess == LobbyAccess.ReadyRoom,
                roomPassword: hosting ? room.password : password, maximumPing: hosting ? room.maxPing : (int?)null,
                autoAssignTeams: room.autoAssignTeams,
                userId: config.guardDuplicateSessions ? view.PlayerNameField.text : null);

            opening = true;
            search?.Cancel();
            view.SetFusionBusy(true);
            using var startup = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            startup.CancelAfter(TimeSpan.FromSeconds(30));
            bool entered = false;
            bool waiting = false;
            try
            {
                var result = await session.OpenAsync(options, startup.Token);
                if (!this) return;
                if (!result.Succeeded)
                {
                    if (password != null && result.ConnectionRefused) view.ShowWrongRoomPassword();
                    else view.ShowFusionMessage(result.Failure);
                    return;
                }
                view.EnterPasswordUI.SetActive(false);
                passwordRoom = null;

                if (session is ScopedFusionNetworkSession match && match.ReadyRoom is { IsWaiting: true } readyRoom)
                {
                    if (readyRoomView == null)
                        throw new InvalidOperationException("准备房缺少原有界面引用。");
                    waiting = true;
                    while (readyRoom is { IsWaiting: true })
                    {
                        await WaitInReadyRoomAsync(match, readyRoom, startup);
                        if (!match.IsMigrating && match.ReadyRoom == readyRoom) break;
                        await UniTask.WaitUntil(() => !match.IsMigrating, cancellationToken: startup.Token);
                        readyRoom = match.ReadyRoom;
                    }
                    if (!match.IsOpen) return;
                    startup.CancelAfter(TimeSpan.FromSeconds(30));
                }

                Scene arena = default;
                await UniTask.WaitUntil(() => TryFindArena(out arena) || !session.IsOpen,
                    cancellationToken: startup.Token);
                if (!arena.IsValid())
                {
                    view.ShowFusionMessage("房间在地图加载期间关闭。");
                    return;
                }

                SceneManager.SetActiveScene(arena);
                if (session is ScopedFusionNetworkSession scoped)
                {
                    var hud = arena.path != ArenaPaths[2] ? FusionMatchHudSource.Attach(arena, scoped) : null;
                    FusionSandboxReturn.Watch(scoped, hud);
                }
                entered = true;
                await SceneManager.UnloadSceneAsync(original);
            }
            catch (OperationCanceledException)
            {
                if (this) view.ShowFusionMessage("连接或加载超时。");
            }
            catch (Exception error)
            {
                if (this) view.ShowFusionMessage(error.Message);
                Debug.LogException(error, this);
            }
            finally
            {
                if (!entered && session.IsOpen) await session.CloseAsync();
                opening = false;
                if (this)
                {
                    if (waiting && !entered)
                    {
                        readyRoomView.HideRoom();
                        view.ShowFusionHome();
                        view.blackScreenFader.FadeOut(0.5f);
                    }
                    view.SetFusionBusy(false);
                    if (!entered) Refresh();
                }
            }
        }

        private async UniTask WaitInReadyRoomAsync(ScopedFusionNetworkSession session, FusionReadyRoom room,
            CancellationTokenSource startup)
        {
            var cancellationToken = startup.Token;
            await UniTask.WaitUntil(() => !session.IsOpen || session.IsMigrating || room.LocalJoined,
                cancellationToken: cancellationToken);
            if (!session.IsOpen || session.IsMigrating) return;
            room.Join(view.PlayerNameField.text);
            startup.CancelAfter(Timeout.Infinite);
            view.HideAll();
            SetRoomListVisible(false);
            view.SetFusionBusy(false);
            await UniTask.Delay(500, cancellationToken: cancellationToken);
            if (!session.IsOpen || session.IsMigrating || TryFindArena(out _)) return;
            string sceneName = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(room.SceneBuildIndex));
            var map = config.SceneTable.Find(item => item.RealSceneName == sceneName);
            var mode = config.gameModeTable.Find(item => item.gameMode == room.Mode);
            readyRoomView.ShowRoom(room.RoomName, map, mode, room.Duration, room.Goal, room.WithBots, room.ToggleReady,
                () => room.Begin(), room.JoinAsSpectator, () => LeaveReadyRoomAsync(session).Forget());
            view.blackScreenFader.FadeOut(0.4f);
            while (session.IsOpen && !session.IsMigrating && !room.Starting && !TryFindArena(out _))
            {
                var players = room.Players;
                int count = session.ParticipantCount;
                readyRoomView.ShowPlayers(players, room.LocalPlayerId, room.IsHost, room.Capacity, count);
                await UniTask.WaitUntil(() => !session.IsOpen || session.IsMigrating || room.Starting || TryFindArena(out _) ||
                    players != room.Players || session.ParticipantCount != count, cancellationToken: cancellationToken);
            }

            if (!session.IsOpen || session.IsMigrating || !room.Starting) return;
            readyRoomView.ShowLoadingScreen(true);
            await UniTask.Delay(2000, cancellationToken: cancellationToken);
            await view.blackScreenFader.FadeInAsync(0.3f, cancellationToken);
            if (session.IsOpen && !session.IsMigrating && session.ReadyRoom == room && room.IsHost) room.LoadMap();
        }

        private async UniTask LeaveReadyRoomAsync(ScopedFusionNetworkSession session)
        {
            view.blackScreenFader.FadeIn(0.5f);
            await session.CloseAsync();
        }

        internal static bool TryFindArena(out Scene arena)
        {
            foreach (var path in ArenaPaths)
            {
                arena = SceneManager.GetSceneByPath(path);
                if (arena.IsValid() && arena.isLoaded) return true;
            }
            arena = default;
            return false;
        }
    }
}
