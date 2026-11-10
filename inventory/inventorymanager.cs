using System.Collections.Generic;
using Scada.Core.Message; // <-- Your teammate's namespace

namespace ColdStorage.Inventory
{
    public class InventoryManager
    {
        private readonly Dictionary<string, List<Pallet>> _zoneInventory = new();

        // The Message Bus
        private readonly IMessageBus? _messageBus;

        // Default constructor (for unit tests)
        public InventoryManager() { }

        // Constructor with Bus
        public InventoryManager(IMessageBus messageBus)
        {
            _messageBus = messageBus;
        }

        public void RegisterZone(string zoneId)
        {
            if (!_zoneInventory.ContainsKey(zoneId))
            {
                _zoneInventory[zoneId] = new List<Pallet>();
            }
        }

        public bool AddPalletToZone(string zoneId, Pallet pallet)
        {
            if (!_zoneInventory.ContainsKey(zoneId)) return false;

            _zoneInventory[zoneId].Add(pallet);

            // Publish to teammate's bus using string event
            _messageBus?.Publish("PalletAdded", new { ZoneId = zoneId, Pallet = pallet });

            return true;
        }

        public int GetPalletCount(string zoneId)
        {
            return _zoneInventory.ContainsKey(zoneId) ? _zoneInventory[zoneId].Count : 0;
        }

        public List<Pallet> GetPalletsInZone(string zoneId)
        {
            return _zoneInventory.ContainsKey(zoneId)
                ? _zoneInventory[zoneId]
                : new List<Pallet>();
        }
    }
}