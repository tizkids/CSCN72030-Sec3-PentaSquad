using System;
using System.Collections.Generic;

namespace ColdStorage.Storage
{
    public interface IEventStore
    {
        void Save(EventRecord record);

        /// <summary>Returns up to count events, newest first.</summary>
        List<EventRecord> GetRecent(int count);

        /// <summary>Returns events from start to end, newest first.</summary>
        List<EventRecord> GetHistory(DateTime start, DateTime end);
    }
}
