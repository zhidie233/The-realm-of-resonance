using System;
using System.Collections.Generic;
using NUnit.Framework;
using Resonance.Domain.Match;
using Resonance.Domain.Networking;
using Resonance.Foundation;

namespace Resonance.Tests.EditMode
{
    public sealed class NetworkContractsTests
    {
        [Test]
        public void HostOptionsPreserveTheRoomAndMatchSettings()
        {
            var rules = new MatchSessionRules(GameMode.FreeMatch, 180, 12, 2, true);
            var options = new NetworkSessionOptions("arena", NetworkSessionMode.Host, 8, 3,
                localMultiPeer: true, simulatedDelayMilliseconds: 150, region: "us", matchRules: rules, isPublic: true);

            Assert.That(options.Name, Is.EqualTo("arena"));
            Assert.That(options.Mode, Is.EqualTo(NetworkSessionMode.Host));
            Assert.That(options.Capacity, Is.EqualTo(8));
            Assert.That(options.SceneBuildIndex, Is.EqualTo(3));
            Assert.That(options.LocalMultiPeer, Is.True);
            Assert.That(options.SimulatedDelayMilliseconds, Is.EqualTo(150));
            Assert.That(options.Region, Is.EqualTo("us"));
            Assert.That(options.IsPublic, Is.True);
            Assert.That(options.MatchRules.HasValue, Is.True);
            Assert.That(options.MatchRules.Value.DurationSeconds, Is.EqualTo(180));
            Assert.That(options.MatchRules.Value.MinimumPlayers, Is.EqualTo(2));
            Assert.That(options.MatchRules.Value.WithBots, Is.True);
        }

        [Test]
        public void OfflineOptionsCanStartWithoutARoomOrAnExplicitScene()
        {
            var options = new NetworkSessionOptions(null, NetworkSessionMode.Offline, 1);
            Assert.That(options.Name, Is.Null);
            Assert.That(options.SceneBuildIndex, Is.EqualTo(-1));
            Assert.That(options.IsPublic, Is.False);
            Assert.That(options.MatchRules, Is.Null);
        }

        [Test]
        public void InvalidSessionOptionsIdentifyTheRejectedArgument()
        {
            Assert.That(Assert.Throws<ArgumentException>(() =>
                new NetworkSessionOptions(" ", NetworkSessionMode.Client, 4)).ParamName, Is.EqualTo("name"));
            Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() =>
                new NetworkSessionOptions(null, NetworkSessionMode.Offline, 0)).ParamName, Is.EqualTo("capacity"));
            Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() =>
                new NetworkSessionOptions("arena", NetworkSessionMode.Host, 4, simulatedDelayMilliseconds: -1))
                .ParamName, Is.EqualTo("simulatedDelayMilliseconds"));
        }

        [Test]
        public void DirectoryAndConnectionResultsPreserveDataForTheRoomList()
        {
            var room = new NetworkRoomSummary("arena", 3, 4);
            var connected = new NetworkSessionResult(true, null);
            var disconnected = new NetworkSessionResult(false, "Room closed");
            Assert.That(room.Name, Is.EqualTo("arena"));
            Assert.That(room.Players, Is.EqualTo(3));
            Assert.That(room.Capacity, Is.EqualTo(4));
            Assert.That(connected.Succeeded, Is.True);
            Assert.That(connected.Failure, Is.Null);
            Assert.That(disconnected.Succeeded, Is.False);
            Assert.That(disconnected.Failure, Is.EqualTo("Room closed"));
        }

        [Test]
        public void NetworkEntityIdsCompareByValueAndReserveZeroForMissingActors()
        {
            var actor = new NetworkEntityId(uint.MaxValue);
            var actors = new Dictionary<NetworkEntityId, string> { [actor] = "actor" };
            Assert.That(actor.Value, Is.EqualTo(uint.MaxValue));
            Assert.That(actor.IsValid, Is.True);
            Assert.That(default(NetworkEntityId).IsValid, Is.False);
            Assert.That(actor.Equals((object)new NetworkEntityId(uint.MaxValue)), Is.True);
            Assert.That(actor.Equals((object)uint.MaxValue), Is.False);
            Assert.That(actors[new NetworkEntityId(uint.MaxValue)], Is.EqualTo("actor"));
            Assert.That(actors.ContainsKey(new NetworkEntityId(1)), Is.False);
        }
    }
}
