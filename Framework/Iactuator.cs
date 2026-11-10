namespace ColdStorage.Framework
{
    public interface IActuator : IDevice
    {
        bool IsActive { get; }
        void Start();
        void Stop();
    }
}