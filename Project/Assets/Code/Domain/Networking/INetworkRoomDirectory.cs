using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Resonance.Foundation;

namespace Resonance.Domain.Networking
{
    public readonly struct NetworkRoomSummary
    {
        public string Name { get; }
        public int Players { get; }
        public int Capacity { get; }
        public string Region { get; }
        public int SceneBuildIndex { get; }
        public GameMode? Mode { get; }
        public int? Goal { get; }
        public bool IsOpen { get; }
        public bool RequiresPassword { get; }
        public int? MaximumPing { get; }
        public bool CanJoin => IsOpen && Players < Capacity;

        public NetworkRoomSummary(string name, int players, int capacity, string region = null,
            int sceneBuildIndex = -1, GameMode? mode = null, int? goal = null, bool isOpen = true,
            bool requiresPassword = false, int? maximumPing = null)
        {
            Name = name;
            Players = players;
            Capacity = capacity;
            Region = region;
            SceneBuildIndex = sceneBuildIndex;
            Mode = mode;
            Goal = goal;
            IsOpen = isOpen;
            RequiresPassword = requiresPassword;
            MaximumPing = maximumPing;
        }
    }

    public interface INetworkRoomDirectory
    {
        Task<IReadOnlyList<NetworkRoomSummary>> ListAsync(string region, CancellationToken cancellationToken);
    }
}
