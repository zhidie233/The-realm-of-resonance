using Resonance.Foundation;

namespace Resonance.Core
{
    public struct GameLocalNotification
    {
        public string Message { get; private set; }

        public GameLocalNotification(string message)
        {
            Message = message;
            EventBus.Publish(new LocalNotificationEvent(this));
        }
    }
}
