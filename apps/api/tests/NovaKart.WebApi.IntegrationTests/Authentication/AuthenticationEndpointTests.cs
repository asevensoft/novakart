using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using NovaKart.Application.Dtos.Users;
using NovaKart.Domain.Entities;
using NovaKart.Domain.Enums;
using Xunit;

namespace NovaKart.WebApi.IntegrationTests;

[Collection(ProductsApiCollection.Name)]
public sealed class AuthenticationEndpointTests(ProductsApiFixture fixture)
{
    private const string SignupUrl = "/api/v1/auth/signup";
    private const string SigninUrl = "/api/v1/auth/signin";
    private const string MeUrl = "/api/v1/auth/me";
    private const string Password = "a-long-test-password";

    private static RegisterUserRequest NewAccount() => new(
        "user-" + Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N") + "@example.com", Password, "+1-555-1234");

    private async Task<AuthUserResponse> SignupAsync(HttpClient client, RegisterUserRequest account)
    {
        using var response = await client.PostAsJsonAsync(SignupUrl, account);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthUserResponse>())!;
    }

    private static async Task<AccessTokenResponse> SigninAsync(HttpClient client, RegisterUserRequest account)
    {
        using var response = await client.PostAsJsonAsync(SigninUrl, new LoginRequest(account.Email, account.Password));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AccessTokenResponse>())!;
    }

    [Fact]
    public async Task Signup_PersistsHashedPasswordAndProfile_AndAlwaysAssignsUser()
    {
        using var client = fixture.CreateClient();
        var account = NewAccount() with { Email = $"NewAccount-{Guid.NewGuid():N}@example.com" };
        using var response = await client.PostAsJsonAsync(SignupUrl, new
        {
            username = "  " + account.Username + "  ",
            email = "  " + account.Email + "  ",
            account.Password,
            account.Phone,
            role = "Admin"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("accessToken", json);
        var profile = JsonSerializer.Deserialize<AuthUserResponse>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal("user", profile.Role);
        Assert.Equal(account.Username, profile.Username);
        Assert.Equal(account.Email, profile.Email);
        Assert.Equal(account.Phone, profile.Phone);
        Assert.InRange(profile.CreatedAt, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(1));
        await fixture.WithDbContextAsync(async db =>
        {
            var user = await db.Users.SingleAsync(x => x.Id == profile.Id);
            Assert.Equal(UserRole.User, user.Role);
            Assert.Equal(1, await db.Database.SqlQuery<int>($"""
                SELECT "Role" AS "Value" FROM "Users" WHERE "Id" = {profile.Id}
                """).SingleAsync());
            Assert.NotEqual(Password, user.PasswordHash);
            Assert.Equal(PasswordVerificationResult.Success, new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, Password));
        });
    }

    [Fact]
    public async Task Signup_OptionalPhoneAndPasswordWhitespace_AreSupported()
    {
        using var client = fixture.CreateClient();
        var account = NewAccount() with { Phone = null, Password = "  " + Password + "  " };
        var profile = await SignupAsync(client, account);
        Assert.Null(profile.Phone);
        await SigninAsync(client, account);
        using var trimmedPassword = await client.PostAsJsonAsync(SigninUrl, new LoginRequest(account.Email, Password));
        Assert.Equal(HttpStatusCode.Unauthorized, trimmedPassword.StatusCode);
    }

    [Fact]
    public async Task Signup_FourCharacterPassword_WithoutPhone_CanSignIn()
    {
        using var client = fixture.CreateClient();
        var account = NewAccount() with { Phone = null, Password = "abcd" };
        var profile = await SignupAsync(client, account);
        Assert.Null(profile.Phone);
        await SigninAsync(client, account);
    }

    [Fact]
    public async Task Signup_SamePassword_UsesDifferentSaltedHashes()
    {
        using var client = fixture.CreateClient();
        var first = await SignupAsync(client, NewAccount());
        var second = await SignupAsync(client, NewAccount());
        await fixture.WithDbContextAsync(async db =>
        {
            var users = await db.Users.Where(x => x.Id == first.Id || x.Id == second.Id).ToListAsync();
            Assert.NotEqual(users[0].PasswordHash, users[1].PasswordHash);
        });
    }

    [Theory]
    [InlineData("username")]
    [InlineData("email")]
    [InlineData("password")]
    [InlineData("phone")]
    [InlineData("null-password")]
    [InlineData("null-email")]
    [InlineData("long-password")]
    [InlineData("long-username")]
    [InlineData("long-email")]
    [InlineData("null-username")]
    public async Task Signup_InvalidInput_ReturnsValidationProblem(string field)
    {
        using var client = fixture.CreateClient();
        var account = NewAccount();
        account = field switch
        {
            "username" => account with { Username = "   " },
            "email" => account with { Email = "invalid-email" },
            "password" => account with { Password = "abc" },
            "phone" => account with { Phone = new string('1', 21) },
            "null-password" => account with { Password = null! },
            "null-email" => account with { Email = null! },
            "null-username" => account with { Username = null! },
            "long-username" => account with { Username = new string('a', 51) },
            "long-email" => account with { Email = new string('a', 250) + "@example.com" },
            _ => account with { Password = new string('a', 129) }
        };
        using var response = await client.PostAsJsonAsync(SignupUrl, account);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(problem.RootElement.TryGetProperty("errors", out _));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Signup_DuplicateEmailOrUsername_ReturnsConflict(bool email)
    {
        using var client = fixture.CreateClient();
        var account = NewAccount();
        await SignupAsync(client, account);
        var duplicate = email
            ? NewAccount() with { Email = account.Email.ToUpperInvariant() }
            : NewAccount() with { Username = account.Username };
        using var response = await client.PostAsJsonAsync(SignupUrl, duplicate);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Signup_ConcurrentCaseVariantEmails_CreatesExactlyOneAccount()
    {
        using var firstClient = fixture.CreateClient();
        using var secondClient = fixture.CreateClient();
        var account = NewAccount();
        var competingAccount = NewAccount() with { Email = account.Email.ToUpperInvariant() };
        var responses = await Task.WhenAll(
            firstClient.PostAsJsonAsync(SignupUrl, account),
            secondClient.PostAsJsonAsync(SignupUrl, competingAccount));
        try
        {
            Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Created);
            Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Conflict);
            await fixture.WithDbContextAsync(async db => Assert.Equal(1,
                await db.Users.CountAsync(x => x.Username == account.Username || x.Username == competingAccount.Username)));
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task Signin_AfterSignup_ReturnsValidToken_AndMeReadsCurrentDatabaseProfile()
    {
        using var client = fixture.CreateClient();
        var account = NewAccount();
        var user = await SignupAsync(client, account);
        var token = await SigninAsync(client, account with { Email = "  " + account.Email.ToUpperInvariant() + "  " });
        Assert.Equal("Bearer", token.TokenType);
        Assert.Equal(900, token.ExpiresIn);
        var jwt = new JsonWebToken(token.AccessToken);
        Assert.Equal("RS256", jwt.Alg);
        Assert.Equal(user.Id.ToString(), jwt.Subject);
        Assert.Equal("user", jwt.GetClaim("role").Value);
        Assert.Equal(TestJwt.Issuer, jwt.Issuer);
        Assert.Contains(TestJwt.Audience, jwt.Audiences);
        Assert.NotEmpty(jwt.Id);
        Assert.Equal(TimeSpan.FromMinutes(15), jwt.ValidTo - jwt.IssuedAt);
        Assert.InRange(jwt.IssuedAt, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(1));
        Assert.False(jwt.TryGetClaim("email", out _));
        Assert.False(jwt.TryGetClaim("passwordHash", out _));
        var another = await SigninAsync(client, account);
        Assert.NotEqual(jwt.Id, new JsonWebToken(another.AccessToken).Id);

        await fixture.WithDbContextAsync(async db =>
        {
            var stored = await db.Users.SingleAsync(x => x.Id == user.Id);
            stored.Username = "updated-" + Guid.NewGuid().ToString("N");
            await db.SaveChangesAsync();
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        using var response = await client.GetAsync(MeUrl);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var profile = (await response.Content.ReadFromJsonAsync<AuthUserResponse>())!;
        Assert.Equal(user.Id, profile.Id);
        Assert.StartsWith("updated-", profile.Username);
        Assert.Equal(account.Email, profile.Email);
        Assert.Equal("user", profile.Role);
        Assert.Equal(account.Phone, profile.Phone);
        Assert.InRange((user.CreatedAt - profile.CreatedAt).Duration(), TimeSpan.Zero, TimeSpan.FromMicroseconds(1));
        Assert.DoesNotContain("password", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Signin_WrongPasswordAndUnknownEmail_ReturnSameUnauthorizedProblem()
    {
        using var client = fixture.CreateClient();
        var account = NewAccount();
        await SignupAsync(client, account);
        using var wrongPassword = await client.PostAsJsonAsync(SigninUrl, new LoginRequest(account.Email, "wrong-password"));
        using var missing = await client.PostAsJsonAsync(SigninUrl, new LoginRequest(NewAccount().Email, Password));
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(wrongPassword.StatusCode, missing.StatusCode);
        using var first = JsonDocument.Parse(await wrongPassword.Content.ReadAsStringAsync());
        using var second = JsonDocument.Parse(await missing.Content.ReadAsStringAsync());
        Assert.Equal(first.RootElement.GetProperty("title").GetString(), second.RootElement.GetProperty("title").GetString());
        Assert.Equal("Invalid email or password.", first.RootElement.GetProperty("title").GetString());
        Assert.Equal("Bearer", Assert.Single(wrongPassword.Headers.WwwAuthenticate).Scheme);
    }

    [Theory]
    [InlineData("", "password")]
    [InlineData("not-an-email", "password")]
    [InlineData("a@example.com", "")]
    [InlineData(null, null)]
    public async Task Signin_InvalidInput_ReturnsBadRequest(string? email, string? password)
    {
        using var client = fixture.CreateClient();
        using var response = await client.PostAsJsonAsync(SigninUrl, new LoginRequest(email!, password!));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("$2a$11$placeholderhash")]
    [InlineData("")]
    [InlineData("AQ==")]
    public async Task Signin_InvalidStoredHash_ReturnsUnauthorized(string hash)
    {
        using var client = fixture.CreateClient();
        var account = NewAccount();
        var profile = await SignupAsync(client, account);
        await fixture.WithDbContextAsync(async db =>
        {
            var user = await db.Users.SingleAsync(x => x.Id == profile.Id);
            user.PasswordHash = hash;
            await db.SaveChangesAsync();
        });
        using var response = await client.PostAsJsonAsync(SigninUrl, new LoginRequest(account.Email, Password));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Signin_LegacyIdentityHash_RehashesAfterSuccessfulVerification()
    {
        using var client = fixture.CreateClient();
        var account = NewAccount();
        var profile = await SignupAsync(client, account);
        string previousHash = "";
        await fixture.WithDbContextAsync(async db =>
        {
            var user = await db.Users.SingleAsync(x => x.Id == profile.Id);
            var legacy = new PasswordHasher<User>(Options.Create(new PasswordHasherOptions
            {
                CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2
            }));
            previousHash = user.PasswordHash = legacy.HashPassword(user, Password);
            await db.SaveChangesAsync();
        });
        await SigninAsync(client, account);
        await fixture.WithDbContextAsync(async db =>
        {
            var user = await db.Users.SingleAsync(x => x.Id == profile.Id);
            Assert.NotEqual(previousHash, user.PasswordHash);
            Assert.Equal(PasswordVerificationResult.Success, new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, Password));
        });
    }

    [Theory]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("signature")]
    [InlineData("algorithm")]
    [InlineData("expired")]
    [InlineData("future")]
    [InlineData("unsigned")]
    [InlineData("no-expiry")]
    [InlineData("invalid-subject")]
    [InlineData("malformed")]
    public async Task Me_InvalidToken_ReturnsUnauthorizedWithBearerChallenge(string scenario)
    {
        using var client = fixture.CreateClient();
        var profile = await SignupAsync(client, NewAccount());
        var token = scenario == "malformed" ? "invalid.token.value" : TestJwt.CreateToken(profile.Id, scenario);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.GetAsync(MeUrl);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer", Assert.Single(response.Headers.WwwAuthenticate).Scheme);
    }

    [Fact]
    public async Task Me_WithoutToken_ReturnsUnauthorized()
    {
        using var client = fixture.CreateClient();
        using var response = await client.GetAsync(MeUrl);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer", Assert.Single(response.Headers.WwwAuthenticate).Scheme);
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("no-role")]
    public async Task Me_WithoutUserRole_ReturnsForbidden(string scenario)
    {
        using var client = fixture.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwt.CreateToken(Guid.NewGuid(), scenario));
        using var response = await client.GetAsync(MeUrl);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Me_DeletedUser_ReturnsUnauthorized()
    {
        using var client = fixture.CreateClient();
        var account = NewAccount();
        var profile = await SignupAsync(client, account);
        var token = await SigninAsync(client, account);
        await fixture.WithDbContextAsync(db => db.Users.Where(x => x.Id == profile.Id).ExecuteDeleteAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        using var response = await client.GetAsync(MeUrl);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/products")]
    [InlineData("/health")]
    [InlineData("/health/live")]
    public async Task PublicEndpoints_WithoutToken_RemainAccessible(string path)
    {
        using var client = fixture.CreateClient();
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
