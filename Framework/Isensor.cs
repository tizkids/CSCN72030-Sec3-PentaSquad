namespace ColdStorage.Framework
{
    public interface ISensor : IDevice
    {
        double CurrentValue { get; }
        void Update();
    }
}