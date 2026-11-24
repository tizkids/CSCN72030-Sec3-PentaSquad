using System;

namespace ColdStorage.Inventory
{
    public class MovementEvent
    {
        public DateTime Timestamp { get; private set; }
        public string PalletId { get; private set; }
        public string FromZoneId { get; private set; }
        public string ToZoneId { get; private set; }

        public MovementEvent(string palletId, string fromZone, string toZone)
        {
            Timestamp = DateTime.Now;
            PalletId = palletId;
            FromZoneId = fromZone;
            ToZoneId = toZone;
        }
    }
}