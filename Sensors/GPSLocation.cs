using System;

namespace ColdStorage.Sensors
{
    /// <summary>An immutable GPS reading with an optional complete cargo address.</summary>
    public sealed record GPSLocation
    {
        /// <summary>Creates a position in decimal degrees, optionally with a complete warehouse address.</summary>
        /// <param name="latitude">Finite latitude from -90 to 90, inclusive.</param>
        /// <param name="longitude">Finite longitude from -180 to 180, inclusive.</param>
        /// <param name="zone">Warehouse zone; required and nonblank if any address component is supplied.</param>
        /// <param name="aisle">Warehouse aisle; required and nonblank if any address component is supplied.</param>
        /// <param name="bin">Storage bin; required and nonblank if any address component is supplied.</param>
        public GPSLocation(double latitude, double longitude,
            string? zone = null, string? aisle = null, string? bin = null)
        {
            if (!double.IsFinite(latitude) || latitude < -90 || latitude > 90)
                throw new ArgumentOutOfRangeException(nameof(latitude), "Latitude must be finite and between -90 and 90.");
            if (!double.IsFinite(longitude) || longitude < -180 || longitude > 180)
                throw new ArgumentOutOfRangeException(nameof(longitude), "Longitude must be finite and between -180 and 180.");
            // An address is either entirely absent or complete; partial addresses are rejected.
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
