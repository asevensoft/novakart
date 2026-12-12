using System.Globalization;
using System.Text;
using Mediator;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NovaKart.Application.Common;
using NovaKart.Application.Common.Caching;
using NovaKart.Application.Dtos.Products;
using NovaKart.Application.Dtos.Categories;
using NovaKart.Application.Dtos.ProductImage;
using NovaKart.Application.Features.Products.Query.GetProducts;
using NovaKart.Domain.Entities;
using NovaKart.Domain.Interfaces;
using NovaKart.Infraestructure.Caching;
using StackExchange.Redis;
using Xunit;

namespace NovaKart.WebApi.IntegrationTests;

public sealed class CacheTests
{
    private static readonly Guid ImageId = Guid.Parse("d0000000-0000-0000-0000-000000000001");
    private const string ImageUrl = "https://images.example.com/product.jpg";
    [Fact]
    public async Task MissMapsAndCaches_ThenHitSkipsRepository_IncludingEmptyResults()
    {
        foreach (var empty in new[] { false, true })
        {
            var repository = new Repository { Empty = empty };
            var cache = new Cache();
            var handler = new GetProductsHandler(repository, cache);
            var first = await handler.Handle(new(1, 20), default);
            var second = await handler.Handle(new(1, 20), default);
            Assert.Same(first.Value, second.Value);
            Assert.Equal(1, repository.Calls);
            Assert.Equal(TimeSpan.FromSeconds(30), cache.Lifetime);
            Assert.Equal(empty ? 0 : 1, first.Value.Products.Count());
            if (!empty)
            {
                var product = first.Value.Products.Single();
                Assert.Equal("Category", product.Category.Name);
                Assert.Equal(ImageId, product.ProductImage.Id);
                Assert.Equal(ImageUrl, product.ProductImage.Url);
                Assert.Equal("Product image", product.ProductImage.AltText);
            }
        }
    }

    [Fact]
    public async Task RepositoryFailureDoesNotPopulateCache()
    {
        var cache = new Cache();
        var handler = new GetProductsHandler(new Repository { Fail = true }, cache);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await handler.Handle(new(1, 20), default));
        Assert.Null(cache.Value);
    }

    [Fact]
    public void KeysIncludeEveryInput_AndAreCultureIndependent()
    {
        var query = new GetProductsQuery(1, 20, "a:b|c", Guid.NewGuid(), 1.25m, 9.5m, true);
        var key = GetProductsCacheKey.Create(query);
        GetProductsQuery[] variants = [query with { PageNumber = 2 }, query with { PageSize = 10 },
            query with { SearchTerm = "a:b|c " }, query with { CategoryId = null },
            query with { MinPrice = 2m }, query with { MaxPrice = null }, query with { IsActive = false }];
        Assert.All(variants, variant => Assert.NotEqual(key, GetProductsCacheKey.Create(variant)));
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Equal(key, GetProductsCacheKey.Create(query));
            Assert.Equal(key, GetProductsCacheKey.Create(query with { MinPrice = 1.250m }));
        }
        finally { CultureInfo.CurrentCulture = original; }
    }

    [Fact]
    public async Task AdapterRoundTripsDto_AndRemovesMalformedJson()
    {
        var storage = new Storage();
        var adapter = new RedisCacheService(storage, NullLogger<RedisCacheService>.Instance);
        var response = new GetProductsResponse(
            [new ProductDto(Guid.NewGuid(), "Product", "Description", 10m, 1, true,
                new ProductCategoryDto(Guid.NewGuid(), "Category"),
                new ProductImageDto(ImageId, ImageUrl, "Product image"))], 1, 1, 20);
        await adapter.SetAsync("key", response, TimeSpan.FromSeconds(30), default);
        Assert.Equal(30, storage.Options!.AbsoluteExpirationRelativeToNow!.Value.TotalSeconds);
        var read = await adapter.GetAsync<GetProductsResponse>("key", default);
        Assert.NotNull(read);
        Assert.Equal(response.Products.Single(), Assert.Single(read.Products));
        storage.Bytes = Encoding.UTF8.GetBytes("{broken");
        Assert.Null(await adapter.GetAsync<GetProductsResponse>("key", default));
        Assert.Equal(1, storage.Removals);
        Assert.Null(storage.Bytes);
        await adapter.SetAsync("key", response, TimeSpan.FromSeconds(30), default);
        Assert.NotNull(await adapter.GetAsync<GetProductsResponse>("key", default));
    }

    [Fact]
    public async Task ExpectedFailuresFallBack_ButCancellationAndProgrammingErrorsPropagate()
    {
        var storage = new Storage();
        var adapter = new RedisCacheService(storage, NullLogger<RedisCacheService>.Instance);
        foreach (var failure in new Exception[] { new TimeoutException(), new RedisConnectionException(ConnectionFailureType.UnableToConnect, "test") })
        {
            storage.Failure = failure;
            Assert.Null(await adapter.GetAsync<GetProductsResponse>("key", default));
            var result = await new GetProductsHandler(new Repository(), adapter).Handle(new(1, 20), default);
            Assert.True(result.IsSuccess);
            await adapter.RemoveAsync("key", default);
        }
        storage.Failure = new OperationCanceledException();
        await Assert.ThrowsAsync<OperationCanceledException>(() => adapter.GetAsync<GetProductsResponse>("key", default));
        storage.Failure = new InvalidOperationException();
        await Assert.ThrowsAsync<InvalidOperationException>(() => adapter.GetAsync<GetProductsResponse>("key", default));
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => adapter.GetAsync<GetProductsResponse>("key", cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => adapter.SetAsync("key", new object(), TimeSpan.FromSeconds(1), cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => adapter.RemoveAsync("key", cts.Token));
    }

    [Fact]
    public async Task InvalidQueryStopsBeforeCacheAccess()
    {
        var cache = new Cache();
        var services = new ServiceCollection();
        services.AddLogging();
        NovaKart.Application.DependencyInjection.AddApplication(services);
        services.AddSingleton<ICacheService>(cache);
        services.AddSingleton<IProductRepository>(new Repository());
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var result = await mediator.Send(new GetProductsQuery(0, 20));
        Assert.True(result.IsFailure);
        Assert.Equal(0, cache.Reads);
    }

    private sealed class Cache : ICacheService
    {
        public object? Value;
        public int Reads;
        public TimeSpan Lifetime;
        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken) where T : class
        { Reads++; return Task.FromResult(Value as T); }
        public Task SetAsync<T>(string key, T value, TimeSpan lifetime, CancellationToken cancellationToken) where T : class
        { Value = value; Lifetime = lifetime; return Task.CompletedTask; }
        public Task RemoveAsync(string key, CancellationToken cancellationToken) { Value = null; return Task.CompletedTask; }
    }

    private sealed class Repository : IProductRepository
    {
        public int Calls;
        public bool Empty, Fail;
        public Task<List<Product>> GetAllAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<Product?> GetProductByIdAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(List<Product> Items, int TotalCount)> GetPagedAsync(int pageNumber, int pageSize, CancellationToken cancellationToken,
            string? searchTerm = null, Guid? categoryId = null, decimal? minPrice = null, decimal? maxPrice = null, bool? isActive = null)
        {
            Calls++;
            if (Fail) throw new InvalidOperationException("database failure");
            List<Product> items = Empty ? [] : [new Product { Name = "Product", Category = new ProductCategory { Name = "Category" }, Image = new ProductImage { Id = ImageId, Url = ImageUrl, AltText = "Product image" } }];
            return Task.FromResult((items, items.Count));
        }
    }

    private sealed class Storage : IDistributedCache
    {
        public byte[]? Bytes;
        public Exception? Failure;
        public int Removals;
        public DistributedCacheEntryOptions? Options;
        public byte[]? Get(string key) => throw new NotSupportedException();
        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => throw new NotSupportedException();
        public void Refresh(string key) => throw new NotSupportedException();
        public void Remove(string key) => throw new NotSupportedException();
        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => Failure is null ? Task.FromResult(Bytes) : Task.FromException<byte[]?>(Failure);
        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
        { if (Failure is not null) return Task.FromException(Failure); Bytes = value; Options = options; return Task.CompletedTask; }
        public Task RemoveAsync(string key, CancellationToken token = default)
        { if (Failure is not null) return Task.FromException(Failure); Removals++; Bytes = null; return Task.CompletedTask; }
        public Task RefreshAsync(string key, CancellationToken token = default) => throw new NotSupportedException();
    }
}
