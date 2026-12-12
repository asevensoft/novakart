using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NovaKart.Application.Features.Products.Query.GetProducts;

public static class GetProductsCacheKey
{
    public static string Create(GetProductsQuery request)
    {
        var canonical = JsonSerializer.Serialize(new
        {
            request.PageNumber,
            request.PageSize,
            request.SearchTerm,
            CategoryId = request.CategoryId?.ToString("D"),
            MinPrice = request.MinPrice?.ToString("G29", CultureInfo.InvariantCulture),
            MaxPrice = request.MaxPrice?.ToString("G29", CultureInfo.InvariantCulture),
            request.IsActive
        });
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return $"products:list:v1:{Convert.ToHexString(hash)}";
    }
}
