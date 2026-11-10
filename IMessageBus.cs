using system;

namespace Scada.Core.Message
{
    public interface IMessageBus
    {
        void Subscribe(string eventName, Action<object> listener);
        void Publish(string eventName, object data);
    }
}