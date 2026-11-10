using System;

namespace ColdStorage.Inventory
{
    public class Pallet
    {
        public string PalletId { get; private set; }
        public string ProductSKU { get; private set; }
        public decimal ProductValue { get; private set; }
        public DateTime EntryTime { get; private set; }

        public Pallet(string id, string sku, decimal value)
        {
            PalletId = id;
            ProductSKU = sku;
            ProductValue = value;
            EntryTime = DateTime.Now;
        }
    }
}