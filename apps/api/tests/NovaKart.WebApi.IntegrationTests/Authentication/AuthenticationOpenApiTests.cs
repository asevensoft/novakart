using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using Xunit;

namespace NovaKart.WebApi.IntegrationTests;

[Collection(ProductsApiCollection.Name)]
public sealed class AuthenticationOpenApiTests(ProductsApiFixture fixture)
{
    [Fact]
    public async Task OpenApi_DescribesBearerSecurityOnlyForProtectedProfile()
    {
        var document = await fixture.GetOpenApiDocumentAsync();
        Assert.Equal("bearer", document.Components!.SecuritySchemes!["Bearer"].Scheme);
        var me = document.Paths["/api/v1/auth/me"].Operations![HttpMethod.Get];
        Assert.NotEmpty(me.Security!);
        var signup = document.Paths["/api/v1/auth/signup"].Operations![HttpMethod.Post];
        Assert.True(signup.Security is null || signup.Security.Count == 0);
        Assert.True(document.Paths["/api/v1/products"].Operations![HttpMethod.Get].Security is null
            || document.Paths["/api/v1/products"].Operations![HttpMethod.Get].Security!.Count == 0);
        Assert.True(signup.Responses!.ContainsKey("201"));
    }
}
