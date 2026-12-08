using System;
using System.Collections.Generic;
using System.Linq;
using Scada.Core.Message;
using ColdStorage.Storage; // Teammate's SqliteEventStore

namespace ColdStorage.Inventory
{
    public class InventoryManager
    {
        private readonly Dictionary<string, List<Pallet>> _zoneInventory = new();
        private readonly IMessageBus? _messageBus;
        private readonly IEventStore? _eventStore;

        public InventoryManager() { }

        public InventoryManager(IMessageBus messageBus, IEventStore eventStore = null)
        {
            _messageBus = messageBus;
            _eventStore = eventStore;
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

            _eventStore?.Save(new EventRecord
            {
                EventType = "PalletAdded",
                Source = "InventoryManager",
                Details = $"{pallet.PalletId} ({pallet.ProductSKU}) added to {zoneId}",
                Timestamp = DateTime.UtcNow
            });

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

            _eventStore?.Save(new EventRecord
            {
                EventType = "PalletMoved",
                Source = "InventoryManager",
                Details = $"{palletId} moved from {fromZoneId} to {toZoneId}",
                Timestamp = DateTime.UtcNow
            });

            return true;
        }

        public void CheckStockLevels(string zoneId, int threshold)
        {
            int count = GetPalletCount(zoneId);

            if (count < threshold)
            {
                string msg = $"{zoneId} has {count} pallets (minimum {threshold}).";
                _messageBus?.Publish("LowStockAlarm", msg);

                _eventStore?.Save(new EventRecord
                {
                    EventType = "LowStockAlarm",
                    Source = "InventoryManager",
                    Details = msg,
                    Timestamp = DateTime.UtcNow
                });
            }
        }
    }
}