using Mediator;
using NovaKart.Application.Common;
using NovaKart.Application.Common.Caching;
using NovaKart.Application.Dtos.Categories;
using NovaKart.Application.Dtos.ProductImage;
using NovaKart.Application.Dtos.Products;
using NovaKart.Domain.Interfaces;

namespace NovaKart.Application.Features.Products.Query.GetProducts;

public class GetProductsHandler(
    IProductRepository productRepository,
    ICacheService cache) : IRequestHandler<GetProductsQuery, Result<GetProductsResponse>>
{
    public async ValueTask<Result<GetProductsResponse>> Handle(
        GetProductsQuery request, CancellationToken cancellationToken)
    {
        var key = GetProductsCacheKey.Create(request);
        var cached = await cache.GetAsync<GetProductsResponse>(key, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var (items, totalCount) = await productRepository.GetPagedAsync(
            request.PageNumber, request.PageSize, cancellationToken,
            request.SearchTerm, request.CategoryId, request.MinPrice,
            request.MaxPrice, request.IsActive);

        var products = items.Select(p => new ProductDto(
            p.Id, p.Name, p.Description, p.Price, p.Stock, p.IsActive,
            new ProductCategoryDto(p.Category.Id, p.Category.Name),
            new ProductImageDto(p.Image.Id, p.Image.Url, p.Image.AltText))).ToList();


        var response = new GetProductsResponse(
            products, totalCount, request.PageNumber, request.PageSize);
        await cache.SetAsync(key, response, TimeSpan.FromSeconds(30), cancellationToken);
        return response;
    }
}
