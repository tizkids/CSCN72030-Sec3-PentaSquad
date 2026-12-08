using Xunit;
using ColdStorage.Inventory;
using ColdStorage.Devices;
using ColdStorage.Storage;
using Microsoft.Data.Sqlite; // Add this
using System.IO;
using System.Linq;

namespace ColdStorage.Tests
{
    public class InventoryAndDevicesTests
    {
        [Fact]
        public void InventoryManager_MovePallet_SavesToDatabase()
        {
            var tempDb = Path.GetTempFileName();
            var store = new SqliteEventStore(tempDb);
            var manager = new InventoryManager(null, store);

            manager.RegisterZone("TRUCK-1");
            manager.RegisterZone("COLDROOM-1");
            manager.AddPalletToZone("TRUCK-1", new Pallet("P-100", "SKU-001", 100m));
            manager.MovePallet("P-100", "TRUCK-1", "COLDROOM-1");

            var events = store.GetRecent(10);
            Assert.Contains(events, e => e.EventType == "PalletMoved");

            // Clear SQLite pools so the file lock is released
            SqliteConnection.ClearAllPools();
            File.Delete(tempDb);
        }

        [Fact]
        public void UPS_Start_SavesToDatabase()
        {
            var tempDb = Path.GetTempFileName();
            var store = new SqliteEventStore(tempDb);
            var ups = new UPS("UPS-001", "Main UPS", null, store);

            ups.Start();

            var events = store.GetRecent(10);
            Assert.Contains(events, e => e.EventType == "UPSActivated");

            SqliteConnection.ClearAllPools();
            File.Delete(tempDb);
        }

        [Fact]
        public void Defrost_Start_SavesToDatabase()
        {
            var tempDb = Path.GetTempFileName();
            var store = new SqliteEventStore(tempDb);
            var defrost = new Defrost("DEF-001", "Room A", null, store);

            defrost.Start();

            var events = store.GetRecent(10);
            Assert.Contains(events, e => e.EventType == "DefrostStarted");

            SqliteConnection.ClearAllPools();
            File.Delete(tempDb);
        }
    }
}