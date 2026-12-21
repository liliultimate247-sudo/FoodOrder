namespace FoodOrder.Services;

public static class DeliveryFeeCalculator
{
    public const decimal BaseFee = 15000m;
    public const double BaseDistanceKm = 2.0;
    public const decimal ExtraFeePerKm = 5000m;
    public const decimal MaxFee = 60000m;

    public static double CalculateDistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        if (Math.Abs(lat1) < 0.0001 && Math.Abs(lon1) < 0.0001) return 0;
        if (Math.Abs(lat2) < 0.0001 && Math.Abs(lon2) < 0.0001) return 0;

        const double R = 6371.0;
        var dLat = ToRadians(lat2 - lat1);
        var dLon = ToRadians(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2))
                * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return Math.Round(R * c, 2);
    }

    public static (decimal Fee, double DistanceKm) Estimate(double restLat, double restLng, double destLat, double destLng)
    {
        var km = CalculateDistanceKm(restLat, restLng, destLat, destLng);
        if (km <= 0 || km <= BaseDistanceKm)
        {
            return (BaseFee, km);
        }

        var extraKm = Math.Ceiling(km - BaseDistanceKm);
        var fee = BaseFee + (decimal)extraKm * ExtraFeePerKm;
        fee = Math.Min(MaxFee, Math.Max(BaseFee, fee));
        return (fee, km);
    }

    private static double ToRadians(double deg) => deg * Math.PI / 180.0;
}
