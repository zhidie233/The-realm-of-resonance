#if UNITY_EDITOR
using NUnit.Framework;
using Resonance.Foundation;
using UnityEngine.TestTools;

namespace Resonance.Tests.PlayMode
{
    [PrebuildSetup(typeof(EventBusTestSetup))]
    public sealed class EventBusPlayModeTests
    {
        [Test]
        public void EntryClearsEditModeSubscribersAndAcceptsPlayModeSubscribers()
        {
            EventBus.Publish(new EventBusStartupMessage());
            Assert.That(EventBusTestSetup.EditModeSubscriberCalled, Is.False);

            int received = 0;
            System.Action<EventBusStartupMessage> subscriber = _ => received++;
            EventBus.Subscribe(subscriber);
            try
            {
                EventBus.Publish(new EventBusStartupMessage());
                Assert.That(received, Is.EqualTo(1));
            }
            finally
            {
                EventBus.Unsubscribe(subscriber);
            }
        }
    }

    internal readonly struct EventBusStartupMessage { }

    public sealed class EventBusTestSetup : IPrebuildSetup
    {
        internal static bool EditModeSubscriberCalled { get; private set; }

        public void Setup()
        {
            EditModeSubscriberCalled = false;
            EventBus.Subscribe<EventBusStartupMessage>(MarkEditModeCall);
        }

        private static void MarkEditModeCall(EventBusStartupMessage _) => EditModeSubscriberCalled = true;
    }
}
#endif
