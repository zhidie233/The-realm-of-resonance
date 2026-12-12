using System;

namespace Resonance.Domain.Networking
{
    public readonly struct NetworkEntityId : IEquatable<NetworkEntityId>
    {
        public uint Value { get; }
        public bool IsValid => Value != 0;

        public NetworkEntityId(uint value) => Value = value;

        public bool Equals(NetworkEntityId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is NetworkEntityId other && Equals(other);
        public override int GetHashCode() => unchecked((int)Value);
    }
}
