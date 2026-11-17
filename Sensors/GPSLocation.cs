using System;

namespace ColdStorage.Sensors
{
    /// <summary>An immutable GPS reading with an optional complete cargo address.</summary>
    public sealed record GPSLocation
    {
        public GPSLocation(double latitude, double longitude,
            string? zone = null, string? aisle = null, string? bin = null)
        {
            if (!double.IsFinite(latitude) || latitude < -90 || latitude > 90)
                throw new ArgumentOutOfRangeException(nameof(latitude), "Latitude must be finite and between -90 and 90.");
            if (!double.IsFinite(longitude) || longitude < -180 || longitude > 180)
                throw new ArgumentOutOfRangeException(nameof(longitude), "Longitude must be finite and between -180 and 180.");
            if (zone != null || aisle != null || bin != null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(zone);
                ArgumentException.ThrowIfNullOrWhiteSpace(aisle);
                ArgumentException.ThrowIfNullOrWhiteSpace(bin);
            }
            Latitude = latitude;
            Longitude = longitude;
            Zone = zone;
            Aisle = aisle;
            Bin = bin;
        }

        public double Latitude { get; }
        public double Longitude { get; }
        public string? Zone { get; }
        public string? Aisle { get; }
        public string? Bin { get; }
    }
}
