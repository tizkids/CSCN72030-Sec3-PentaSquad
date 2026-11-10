using System.Collections.Generic;

namespace ColdStorage.Inventory
{
    public class InventoryManager
    {
        // Key = ZoneId, Value = List of Pallets in that zone
        private readonly Dictionary<string, List<Pallet>> _zoneInventory = new();

        /// <summary>
        /// Registers a new zone in the inventory system.
        /// </summary>
        public void RegisterZone(string zoneId)
        {
            if (!_zoneInventory.ContainsKey(zoneId))
            {
                _zoneInventory[zoneId] = new List<Pallet>();
            }
        }

        /// <summary>
        /// Adds a pallet to a specific zone.
        /// </summary>
        public bool AddPalletToZone(string zoneId, Pallet pallet)
        {
            if (!_zoneInventory.ContainsKey(zoneId)) return false;

            _zoneInventory[zoneId].Add(pallet);
            return true;
        }

        /// <summary>
        /// Gets the total number of pallets in a specific zone.
        /// </summary>
        public int GetPalletCount(string zoneId)
        {
            return _zoneInventory.ContainsKey(zoneId) ? _zoneInventory[zoneId].Count : 0;
        }

        /// <summary>
        /// Gets a list of all pallets in a zone.
        /// </summary>
        public List<Pallet> GetPalletsInZone(string zoneId)
        {
            return _zoneInventory.ContainsKey(zoneId)
                ? _zoneInventory[zoneId]
                : new List<Pallet>();
        }
    }
}