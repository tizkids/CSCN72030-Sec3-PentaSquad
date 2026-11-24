using System;
using System.Collections.Generic;
using System.Linq;
using Scada.Core.Message;

namespace ColdStorage.Inventory
{
    public class InventoryManager
    {
        private readonly Dictionary<string, List<Pallet>> _zoneInventory = new();
        private readonly IMessageBus? _messageBus;

        public InventoryManager() { }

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

        public bool MovePallet(string palletId, string fromZoneId, string toZoneId)
        {
            if (!_zoneInventory.ContainsKey(fromZoneId) || !_zoneInventory.ContainsKey(toZoneId))
                return false;

            var pallet = _zoneInventory[fromZoneId].FirstOrDefault(p => p.PalletId == palletId);
            if (pallet == null) return false;

            _zoneInventory[fromZoneId].Remove(pallet);
            _zoneInventory[toZoneId].Add(pallet);

            var movement = new MovementEvent(palletId, fromZoneId, toZoneId);
            _messageBus?.Publish("PalletMoved", movement);

            return true;
        }

        public void CheckStockLevels(string zoneId, int threshold)
        {
            int count = GetPalletCount(zoneId);

            if (count < threshold)
            {
                _messageBus?.Publish("LowStockAlarm", new
                {
                    ZoneId = zoneId,
                    CurrentCount = count,
                    Threshold = threshold
                });
            }
        }
    }
}