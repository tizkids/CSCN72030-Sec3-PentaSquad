using Scada.Core.Message;

namespace ColdStorage.Zones
{
    public class ColdRoom : Zone
    {
        public string ZoneType { get; private set; }

        // Constructor 1: Without Bus
        public ColdRoom(string id, string name, double setpoint, string zoneType)
            : base(id, name, setpoint)
        {
            ZoneType = zoneType;
        }

        // Constructor 2: With Bus
        public ColdRoom(string id, string name, double setpoint, string zoneType, IMessageBus messageBus)
            : base(id, name, setpoint, messageBus)
        {
            ZoneType = zoneType;
        }
    }
}