using System;
using System.Threading;
using System.Threading.Tasks;
using Resonance.Domain.Match;

namespace Resonance.Domain.Networking
{
    public enum NetworkSessionMode
    {
        Offline,
        Host,
        Client,
        DedicatedServer,
    }

    public readonly struct NetworkSessionOptions
    {
        public string Name { get; }
        public NetworkSessionMode Mode { get; }
        public int Capacity { get; }
        public int SceneBuildIndex { get; }
        public bool LocalMultiPeer { get; }
        public int SimulatedDelayMilliseconds { get; }
        public string Region { get; }
        public MatchSessionRules? MatchRules { get; }
        public bool IsPublic { get; }
        public bool WaitInReadyRoom { get; }
        public string RoomPassword { get; }
        public int? MaximumPing { get; }
        public bool AutoAssignTeams { get; }
        public string UserId { get; }

        public NetworkSessionOptions(string name, NetworkSessionMode mode, int capacity,
            int sceneBuildIndex = -1, bool localMultiPeer = false, int simulatedDelayMilliseconds = 0, string region = null,
            MatchSessionRules? matchRules = null, bool isPublic = false, bool waitInReadyRoom = false,
            string roomPassword = null, int? maximumPing = null, bool autoAssignTeams = true, string userId = null)
        {
            if (mode != NetworkSessionMode.Offline && string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("An online session needs a room name.", nameof(name));
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (simulatedDelayMilliseconds < 0)
                throw new ArgumentOutOfRangeException(nameof(simulatedDelayMilliseconds));

            Name = name;
            Mode = mode;
            Capacity = capacity;
            SceneBuildIndex = sceneBuildIndex;
            LocalMultiPeer = localMultiPeer;
            SimulatedDelayMilliseconds = simulatedDelayMilliseconds;
            Region = region;
            MatchRules = matchRules;
            IsPublic = isPublic;
            WaitInReadyRoom = waitInReadyRoom;
            RoomPassword = roomPassword;
            MaximumPing = maximumPing;
            AutoAssignTeams = autoAssignTeams;
            UserId = userId;
        }
    }

    public readonly struct NetworkSessionResult
    {
        public bool Succeeded { get; }
        public string Failure { get; }
        public bool ConnectionRefused { get; }

        public NetworkSessionResult(bool succeeded, string failure, bool connectionRefused = false)
        {
            Succeeded = succeeded;
            Failure = failure;
            ConnectionRefused = connectionRefused;
        }
    }

    public interface INetworkSession
    {
        bool IsOpen { get; }
        bool IsAuthority { get; }
        int ParticipantCount { get; }
        string Region { get; }

        Task<NetworkSessionResult> OpenAsync(NetworkSessionOptions options, CancellationToken cancellationToken);
        Task CloseAsync();
    }
}
