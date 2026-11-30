using System;
using System.Collections.Generic;

/// <summary>
/// This is the message bus for our SCADA HMI System
/// 
namespace Scada.Core.Message
{
    public class MessageBus : IMessageBus
    {
        private readonly Dictionary<string, Action<object>> _subscribers = new();
        private readonly object _lock = new(); // Lock object for thread safety
        

        public void Subscribe(string eventName, Action<object> listener)
        {
            lock (_lock)
            {
                if (!_subscribers.ContainsKey(eventName))// If the event is not already subscribed to 
                {
                    _subscribers[eventName] = delegate { };// Initialize with an empty delegate to avoid null checks later
                }
                _subscribers[eventName] += listener; // Add the listener to the event's invocation list 
            }
        }
        public void Publish(string eventName, object data) 
        {
            Delegate? handlers = null;

            lock (_lock)
            {
                if (_subscribers.TryGetValue(eventName, out var listener))
                {
                    handlers = listener;
                }
            }
            if (handlers == null) return;
            foreach(var handler in handlers.GetInvocationList())
            {
                try
                {
                    handler.DynamicInvoke(data);
                }
                catch(Exception ex)
                {
                    Console.WriteLine($"Subscriber error on '{eventName}': {ex.InnerException?.Message ?? ex.Message}");
                    
                }
            }
            
        }

        public void Unsubscribe(string eventName, Action<object> listener)
        {
            lock(_lock)
            {
                if(_subscribers.ContainsKey(eventName))
                {
                    _subscribers[eventName] -= listener;
                
                }
            }
        }
    }
}
