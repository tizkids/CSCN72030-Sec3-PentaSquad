using System;

namespace Scada.Core.Message
{
    public interface IMessageBus
    {
        void Subscribe(string eventName, Action<object> listener);
        void Publish(string eventName, object data);

        void Unsubscribe(string eventName, Action<object> listener);
        

    }
}