namespace MotoShop.Models.Inputs
{
    // Input model for /catalog: each property is filled from the query string
    // (?brand=honda&minPrice=20000000&sort=price_desc&page=2)
    public class MotorbikeFilter
    {
        public const int PageSize = 4;

        public string? Brand { get; set; }          // brand code; null = all brands
        public decimal? MinPrice { get; set; }      // decimal?: may be absent
        public decimal? MaxPrice { get; set; }
        public bool InStockOnly { get; set; }       // ?inStockOnly=true
        public string Sort { get; set; } = "name";  // default when ?sort is missing
        public int Page { get; set; } = 1;
    }
}
