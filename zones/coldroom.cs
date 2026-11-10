namespace ColdStorage.Zones
{
    public class ColdRoom : Zone
    {
        public string ZoneType { get; private set; } // "Frozen", "Chilled", "DeepFreeze"

        public ColdRoom(string id, string name, double setpoint, string zoneType)
            : base(id, name, setpoint)
        {
            ZoneType = zoneType;
        }
    }
}