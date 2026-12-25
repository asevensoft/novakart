# JWT authentication implementation walkthrough

This document explains the backend work on `feat/add-jwt-auth`: what changed, how each request moves through the code, and how the implementation was verified. Follow the relative source links to inspect the corresponding classes and methods. The [API quickstart](../../api/README.md) provides a shorter operational reference.

## Contents

- [Implemented behavior](#implemented-behavior)
- [Architecture and startup](#architecture-and-startup)
- [Signup walkthrough](#signup-walkthrough)
- [Signin walkthrough](#signin-walkthrough)
- [Current-user endpoint and frontend usage](#current-user-endpoint-and-frontend-usage)
- [JWT issuance and validation](#jwt-issuance-and-validation)
- [Database changes and migrations](#database-changes-and-migrations)
- [HTTP errors and OpenAPI](#http-errors-and-openapi)
- [Configuration and dependencies](#configuration-and-dependencies)
- [Tests and verification](#tests-and-verification)
- [Commits and delivery status](#commits-and-delivery-status)
- [Implementation boundaries](#implementation-boundaries)
- [Complete changed-file index](#complete-changed-file-index)

## Implemented behavior

NovaKart now supports email/password registration and signin with JWT access tokens. Account details remain in the existing PostgreSQL `Users` table, represented by the [User entity](../../api/NovaKart.Domain/Entities/User.cs) and exposed through the existing [ApplicationDbContext](../../api/NovaKart.Infraestructure/Persistence/Context/ApplicationDbContext.cs). No separate Identity user table was introduced.

All three routes are registered in [AuthenticationEndpoints.MapAuthenticationEndpoints](../../api/NovaKart.WebApi/Endpoints/v1/Authentication/AuthenticationEndpoints.cs).

| Endpoint                   | Access                              | Successful result                                |
| -------------------------- | ----------------------------------- | ------------------------------------------------ |
| `POST /api/v1/auth/signup` | Anonymous                           | `201 Created` with the new user's public profile |
| `POST /api/v1/auth/signin` | Anonymous                           | `200 OK` with a signed access token              |
| `GET /api/v1/auth/me`      | Valid bearer token with role `user` | `200 OK` with the current database profile       |

New registrations always receive the `User` enum role; the authentication API and tokens expose its lowercase string, `user`. Existing `Customer` records are migrated to `User`. Product listing and health endpoints remain public. No frontend source was changed.

## Architecture and startup

The implementation follows the existing separation between HTTP endpoints, application use cases, domain persistence contracts, and infrastructure adapters.

```mermaid
flowchart TD
    Client[API client or frontend] --> Endpoints[Minimal API auth endpoints]
    Endpoints --> Mediator[Mediator and validation pipeline]
    Mediator --> Signup[SignupHandler]
    Mediator --> Signin[SigninHandler]
    Mediator --> Me[GetMeHandler]
    Signup --> Passwords[IPasswordService / PasswordService]
    Signin --> Passwords
    Signup --> Users[IUserRepository / UsersRepository]
    Signin --> Users
    Me --> Users
    Users --> Database[(PostgreSQL Users table)]
    Signin --> Issuer[IAccessTokenIssuer / JwtTokenIssuer]
    Issuer --> Token[RS256 JWT access token]
    Token --> Bearer[Bearer authentication and user policy]
    Bearer -->|protects GET /auth/me| Endpoints
```

[Program.cs](../../api/NovaKart.WebApi/Program.cs) remains the composition root. It registers application services, infrastructure, JWT authentication, authorization, and the OpenAPI transformer. It explicitly calls `UseAuthentication()` before `UseAuthorization()` and maps the authentication endpoints alongside products and health checks.

The existing [application dependency registration](../../api/NovaKart.Application/DependencyInjection.cs) discovers Mediator handlers and FluentValidation validators. Its [ValidationBehavior](../../api/NovaKart.Application/Common/Behaviors/ValidationBehavior.cs) validates a command before running the handler and returns a failed `Result` when validation fails. Authentication adds commands and validators to that existing pipeline.

The updated [infrastructure registration](../../api/NovaKart.Infraestructure/DependencyInjection.cs) supplies scoped user repositories, the ASP.NET Core password hasher, and its application-facing adapter. It also registers `TimeProvider.System` so signup and token creation use UTC through an injectable clock. [AuthenticationConfiguration](../../api/NovaKart.WebApi/Authentication/AuthenticationConfiguration.cs) registers the signing credentials, token issuer, bearer scheme, and `User` authorization policy.

## Signup walkthrough

### Request and validation

The endpoint binds the existing [RegisterUserRequest](../../api/NovaKart.Application/Dtos/Users/RegisterUserRequest.cs), which contains `Username`, `Email`, `Password`, and optional `Phone`. Its contract has no role field.

[AuthenticationEndpoints](../../api/NovaKart.WebApi/Endpoints/v1/Authentication/AuthenticationEndpoints.cs) trims username and email and sends a [SignupCommand](../../api/NovaKart.Application/Features/Authentication/Signup/SignupCommand.cs). It leaves the password unchanged, including leading or trailing spaces.

[SignupValidator](../../api/NovaKart.Application/Features/Authentication/Signup/SignupValidator.cs) applies these rules:

| Field    | Validation                                                          |
| -------- | ------------------------------------------------------------------- |
| Username | Required, at most 50 characters after endpoint trimming             |
| Email    | Required, valid email format, at most 256 characters after trimming |
| Password | Required, between 12 and 128 characters                             |
| Phone    | Optional, at most 20 characters                                     |

Invalid input returns `400` with validation Problem Details before user creation.

### Hashing and persistence

[SignupHandler.Handle](../../api/NovaKart.Application/Features/Authentication/Signup/SignupHandler.cs) creates a `User` with a new GUID, UTC creation time, submitted profile fields, and an explicit `Role = UserRole.User`. A submitted extra JSON role property cannot change that assignment.

The handler calls [IPasswordService.Hash](../../api/NovaKart.Application/Common/Authentication/IPasswordService.cs). [PasswordService](../../api/NovaKart.Infraestructure/Authentication/PasswordService.cs) delegates to ASP.NET Core `PasswordHasher<User>` and stores only its salted hash in `User.PasswordHash`. Equal passwords can produce different stored hashes. The implementation uses the framework hasher without adding a full Identity account store.

The handler persists through [IUserRepository.TryAddAsync](../../api/NovaKart.Domain/Interfaces/Repositories/IUserRepository.cs). [UsersRepository.TryAddAsync](../../api/NovaKart.Infraestructure/Persistence/Repositories/UsersRepository.cs) inserts and saves the account. If PostgreSQL reports a recognized username or email unique-constraint violation, the repository detaches the failed entity and returns `false`. The handler maps that result to `409 Conflict` with code `Users.Duplicate`.

The database unique index is authoritative. Two concurrent requests for the same email cannot both create an account, even when the submitted casing differs. Username uniqueness keeps the existing case-sensitive database behavior.

### Response

[AuthUserResponse.FromUser](../../api/NovaKart.Application/Dtos/Users/AuthUserResponse.cs) explicitly selects profile fields and converts the role to lowercase. The endpoint returns `201`; signup does not issue a token. The client signs in separately.

Example request:

```json
{
  "username": "alex",
  "email": "alex@example.com",
  "password": "a-long-example-password",
  "phone": null
}
```

## Signin walkthrough

[AuthenticationEndpoints](../../api/NovaKart.WebApi/Endpoints/v1/Authentication/AuthenticationEndpoints.cs) accepts the existing [LoginRequest](../../api/NovaKart.Application/Dtos/Users/LoginRequest.cs), trims the email, and sends a [SigninCommand](../../api/NovaKart.Application/Features/Authentication/Signin/SigninCommand.cs).

[SigninValidator](../../api/NovaKart.Application/Features/Authentication/Signin/SigninValidator.cs) requires a valid email of at most 256 characters and a nonempty password of at most 128 characters. It does not impose signup's new minimum length on an existing account's password.

[SigninHandler.Handle](../../api/NovaKart.Application/Features/Authentication/Signin/SigninHandler.cs) performs the following steps:

1. Look up the account through `IUserRepository.GetByEmailAsync`. The repository compares the normalized email to the lowercase submitted email.
2. For a missing account, perform password-hashing work and return the generic `Auth.InvalidCredentials` error. This avoids a simple immediate-return path for unknown accounts; it is not a guarantee of identical request timings.
3. For an existing account, verify the submitted password through `IPasswordService.Verify`. A failed verification returns the same `401` message: `Invalid email or password.`
4. If the framework reports `SuccessRehashNeeded`, compute a new hash and save it before issuing the token. This supports upgrading older ASP.NET Core Identity hashes on successful signin.
5. Call [IAccessTokenIssuer.Issue](../../api/NovaKart.Application/Common/Authentication/IAccessTokenIssuer.cs) and return the token response.

[PasswordService.Verify](../../api/NovaKart.Infraestructure/Authentication/PasswordService.cs) also catches malformed Base64 hash formats and treats them as verification failures. Seed placeholder hashes do not become working credentials.

[AccessTokenResponse](../../api/NovaKart.Application/Dtos/Users/AccessTokenResponse.cs) defines the successful JSON contract:

```json
{
  "accessToken": "<signed JWT>",
  "tokenType": "Bearer",
  "expiresIn": 900
}
```

`expiresIn` is a duration in seconds; `900` corresponds to the default 15-minute lifetime. Profile details are retrieved separately through `/auth/me`.

## Current-user endpoint and frontend usage

The `/me` endpoint applies the `User` policy declared in [AuthenticationConfiguration](../../api/NovaKart.WebApi/Authentication/AuthenticationConfiguration.cs). The policy requires an authenticated principal and the exact role claim `user`. A token containing only `admin` does not satisfy this policy; there is no automatic administrator override.

After authorization, [AuthenticationEndpoints](../../api/NovaKart.WebApi/Endpoints/v1/Authentication/AuthenticationEndpoints.cs) reads `sub`, parses it as a GUID, and sends a [GetMeQuery](../../api/NovaKart.Application/Features/Authentication/GetMe/GetMeQuery.cs). Invalid subject values receive a bearer challenge.

[GetMeHandler](../../api/NovaKart.Application/Features/Authentication/GetMe/GetMeHandler.cs) loads the current user by ID from PostgreSQL. A deleted account returns `Auth.UserNotFound` with `401`. Otherwise it maps the record through `AuthUserResponse`:

```json
{
  "id": "b1000000-0000-0000-0000-000000000003",
  "username": "alex",
  "email": "alex@example.com",
  "role": "user",
  "phone": null,
  "createdAt": "2026-12-24T12:00:00Z"
}
```

This example is illustrative. Passwords and password hashes are excluded from the response. Profile changes made after signin are visible on the next `/me` request because profile values come from the database rather than a token snapshot.

The frontend can use the email or username for an account menu or avatar initials. For example, in a frontend server function or an environment with an appropriately configured API connection:

```ts
const response = await fetch(`${apiBaseUrl}/api/v1/auth/me`, {
  headers: { Authorization: `Bearer ${accessToken}` },
  cache: "no-store",
});

if (!response.ok) {
  throw new Error(`Profile request failed: ${response.status}`);
}

const profile = await response.json();
const initials = profile.email.split("@")[0].slice(0, 2).toUpperCase();
```

For `alex@example.com`, this display rule produces `AL`. The frontend owns the presentation rule and its session/token storage. This snippet is documentation; no frontend integration or cross-origin policy was added by this backend work.

A `401` means the frontend needs to obtain a valid signin session again; a `403` means the authenticated token lacks the required role.

## JWT issuance and validation

### Issuance

[JwtTokenIssuer.Issue](../../api/NovaKart.WebApi/Authentication/JwtTokenIssuer.cs) uses `JsonWebTokenHandler` with a `SecurityTokenDescriptor`. It signs tokens with RS256 using the configured RSA private key.

| Claim  | Meaning                 | Source                                    |
| ------ | ----------------------- | ----------------------------------------- |
| `sub`  | User identity           | `User.Id`, serialized as a GUID string    |
| `role` | Authorization role      | Lowercase string from the stored role     |
| `iss`  | Issuer                  | `JwtSettings.Issuer`                      |
| `aud`  | Intended audience       | `JwtSettings.Audience`                    |
| `iat`  | Time of issue           | Current UTC clock                         |
| `nbf`  | Earliest validity time  | Current UTC clock                         |
| `exp`  | Expiry time             | Current UTC time plus configured lifetime |
| `jti`  | Unique token identifier | New GUID for each token                   |

Profile fields and password hashes are not embedded in these tokens. RS256 signs the token; it does not encrypt its payload. The unique `jti` is not backed by a revocation store in this implementation.

### Validation and policies

[AuthenticationConfiguration.AddNovaKartAuthentication](../../api/NovaKart.WebApi/Authentication/AuthenticationConfiguration.cs) registers the standard ASP.NET Core bearer handler as the default authentication scheme. It derives the public validation key from the configured private key and configures:

- Signature validation and an allowed algorithm of RS256.
- Required signed tokens and an expiration time.
- Issuer, audience, and token lifetime validation.
- Thirty seconds of clock skew for time-based validation.
- `MapInboundClaims = false`, keeping JWT claim names intact.
- `NameClaimType = "sub"` and `RoleClaimType = "role"`.
- Suppressed detailed bearer error descriptions through `IncludeErrorDetails = false`.

Bearer authentication validates the token. The `User` policy then checks authentication and the role claim; the `/me` handler subsequently checks that the database user exists. Role authorization uses the role in the presented token, not a fresh database role check. Changing a database role does not rewrite or immediately revoke an already issued JWT.

## Database changes and migrations

### Customer becomes User

[UserRole](../../api/NovaKart.Domain/Enums/UserRole.cs) now declares `User = 0` and `Admin = 1`, preserving the existing numeric values. [UserConfiguration](../../api/NovaKart.Infraestructure/Configurations/UserConfiguration.cs) continues to store role names as strings.

[RenameCustomerRoleToUser](../../api/NovaKart.Infraestructure/Persistence/Migrations/20261224000100_RenameCustomerRoleToUser.cs) updates `Customer` strings to `User`. Its `Down` method converts `User` back to `Customer`. It does not replace user records or alter their IDs and relationships. The [seed script](../../api/NovaKart.Infraestructure/SeedData/seed.sql) was updated to use `User` as well; administrator seed roles remain `Admin`.

### Case-insensitive email uniqueness

[UserConfiguration](../../api/NovaKart.Infraestructure/Configurations/UserConfiguration.cs) adds an EF shadow property named `NormalizedEmail`. PostgreSQL calculates its stored value with `lower(btrim("Email"))`; the domain entity does not need another public property for that computed value.

[AddNormalizedUserEmail](../../api/NovaKart.Infraestructure/Persistence/Migrations/20261224232228_AddNormalizedUserEmail.cs) first checks for existing normalized-email duplicates. If it finds any, it raises an actionable error before adding the new index. It does not merge or delete accounts.

For a valid dataset, the migration replaces the original exact-email unique index with the computed column and unique `IX_Users_NormalizedEmail` index. Its rollback removes that column/index and restores `IX_Users_Email`.

[UsersRepository.GetByEmailAsync](../../api/NovaKart.Infraestructure/Persistence/Repositories/UsersRepository.cs) queries the shadow property using a lowercase lookup value. The same database normalization underpins duplicate prevention, including concurrent signup requests.

The [generated migration designer](../../api/NovaKart.Infraestructure/Persistence/Migrations/20261224232228_AddNormalizedUserEmail.Designer.cs) records the migration's target EF model; the [model snapshot](../../api/NovaKart.Infraestructure/Persistence/Migrations/ApplicationDbContextModelSnapshot.cs) records the current model for future migration generation. They are EF metadata, not separate request-handling logic.

### Applying and reversing migrations

Apply pending migrations before serving the new application version. The existing startup switch `Database__ApplyMigrationsOnStartup=true` is handled by [Program.cs](../../api/NovaKart.WebApi/Program.cs); a migration failure stops startup. A deliberate deployment migration step can also be used.

Resolve reported email collisions before retrying the normalized-email migration. For rollback, coordinate database migration rollback with the corresponding application version because the role names differ. See the [quickstart's database upgrade notes](../../api/README.md#database-upgrade) for the operational context.

## HTTP errors and OpenAPI

The handlers reuse the existing [Result types](../../api/NovaKart.Application/Common/Result.cs) and [Error factories](../../api/NovaKart.Application/Common/Error.cs). [ResultExtensions](../../api/NovaKart.WebApi/Common/ResultExtensions.cs) maps expected failures to HTTP Problem Details.

| Condition                                          | Status | How it is handled                                   |
| -------------------------------------------------- | ------ | --------------------------------------------------- |
| Signup or signin validation fails                  | `400`  | Validation pipeline returns field errors            |
| Username or email already exists                   | `409`  | Repository reports a recognized uniqueness conflict |
| Unknown email or wrong password                    | `401`  | Same generic credential error                       |
| Missing, invalid, or expired bearer token on `/me` | `401`  | Bearer authentication challenge                     |
| Valid token lacks role `user`                      | `403`  | Authorization policy rejects the role               |
| Invalid user GUID in `sub`                         | `401`  | Endpoint returns a challenge                        |
| User was deleted after signin                      | `401`  | Profile handler returns an unauthorized result      |

[AuthenticationEndpoints](../../api/NovaKart.WebApi/Endpoints/v1/Authentication/AuthenticationEndpoints.cs) adds `WWW-Authenticate: Bearer` to handler-level unauthorized responses; middleware supplies its own challenges when token authentication fails. Validation/conflict/credential failures use the existing Problem Details mapping. Middleware challenges are not promised to have the same JSON body as handler failures.

The auth route group's endpoint filter adds `Cache-Control: no-store` to responses that execute the endpoint pipeline. An authorization rejection can occur before the filter runs, so this is not a blanket guarantee about every middleware-generated error response.

[BearerSecurityTransformer](../../api/NovaKart.WebApi/Authentication/BearerSecurityTransformer.cs) declares the HTTP bearer scheme and adds a security requirement only to endpoints carrying authorization metadata without anonymous metadata. Endpoint declarations also describe success and error response types. [Program.cs](../../api/NovaKart.WebApi/Program.cs) exposes OpenAPI and Scalar in Development.

## Configuration and dependencies

[JwtSettings](../../api/NovaKart.WebApi/Authentication/JwtSettings.cs) is bound from the `Jwt` configuration section. The [environment template](../../api/.env.example) documents the corresponding environment variable names.

| Variable               | Meaning                                    | Default / validation                            |
| ---------------------- | ------------------------------------------ | ----------------------------------------------- |
| `Jwt__Issuer`          | Issuer written into and expected in tokens | Required, nonblank                              |
| `Jwt__Audience`        | Intended API audience                      | Required, nonblank                              |
| `Jwt__PrivateKeyPem`   | RSA private signing key                    | Required, valid private PEM, at least 2048 bits |
| `Jwt__LifetimeMinutes` | Access-token lifetime                      | Defaults to 15; allowed range 1–60              |

Startup checks run while authentication services are registered. Missing settings, invalid keys, and out-of-range lifetimes stop startup. Literal `\n` sequences in PEM configuration are converted to newlines before import. The [quickstart](../../api/README.md#configuration) explains key provisioning; actual keys and credentials are not committed.

[Program.cs](../../api/NovaKart.WebApi/Program.cs) loads dotenv only in Development and refreshes environment-variable configuration afterward. Hosted environments must supply their own configuration. Existing PostgreSQL and Redis configuration requirements still apply.

Two project files changed:

- [NovaKart.Infraestructure.csproj](../../api/NovaKart.Infraestructure/NovaKart.Infraestructure.csproj) adds a `Microsoft.AspNetCore.App` framework reference to use the framework password hasher.
- [NovaKart.WebApi.csproj](../../api/NovaKart.WebApi/NovaKart.WebApi.csproj) adds `Microsoft.AspNetCore.Authentication.JwtBearer` version `10.0.11`. It also pins `Microsoft.Bcl.Cryptography` to `10.0.16` to replace the vulnerable transitive version reported by NuGet during implementation; the project comment references [GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg).

The bearer setup follows [Microsoft's .NET 10 Minimal API authentication and authorization documentation](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/security?view=aspnetcore-10.0). Direct local JWT issuance was the selected project approach; [Microsoft's JWT guidance](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0) recommends OAuth/OIDC for production token acquisition. This implementation does not describe local token issuance as that recommended provider architecture.

## Tests and verification

The implementation was verified with **128 passing backend tests in Release**, including both the new authentication tests and pre-existing tests. This is the recorded result from implementation, not a claim that 128 new tests were added. Debug compilation and repository whitespace/style checks also passed.

| Source                                                                                                                                  | What it verifies                                                                                                                                                                                                                                                                      |
| --------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [AuthenticationEndpointTests](../../api/tests/NovaKart.WebApi.IntegrationTests/Authentication/AuthenticationEndpointTests.cs)           | Signup persistence, hashing/salting, fixed role, optional phone, password whitespace, validation, duplicate/concurrent emails, signin, token claims, current profile data, rehashing, malformed stored hashes, bearer failures, missing/wrong roles, deleted users, and public routes |
| [AuthenticationConfigurationTests](../../api/tests/NovaKart.WebApi.IntegrationTests/Authentication/AuthenticationConfigurationTests.cs) | Invalid issuer/audience/key/lifetime configuration, escaped PEM support, and default lifetime                                                                                                                                                                                         |
| [AuthenticationOpenApiTests](../../api/tests/NovaKart.WebApi.IntegrationTests/Authentication/AuthenticationOpenApiTests.cs)             | Generated bearer scheme, `/me` security metadata, public signup/products, and signup's `201` response metadata                                                                                                                                                                        |
| [UserMigrationTests](../../api/tests/NovaKart.WebApi.IntegrationTests/Authentication/UserMigrationTests.cs)                             | Role upgrade/rollback, preserved accounts/admins/cart relationships, duplicate-email migration failure without account deletion, and successful retry after conflict resolution                                                                                                       |
| [TestJwt](../../api/tests/NovaKart.WebApi.IntegrationTests/Authentication/TestJwt.cs)                                                   | Ephemeral test RSA keys and test tokens with controlled issuer, audience, signature, algorithm, times, subject, and role                                                                                                                                                              |
| [ProductsApiFixture](../../api/tests/NovaKart.WebApi.IntegrationTests/ProductsApiFixture.cs)                                            | Shared PostgreSQL Testcontainer and real API test host, explicit test JWT settings, database inspection, and generated OpenAPI document retrieval                                                                                                                                     |

The authentication HTTP tests use `WebApplicationFactory` and the actual JWT bearer handler. They do not replace authentication with a fake principal. PostgreSQL applies the real migrations and unique constraints. The shared API fixture substitutes a no-op cache so these authentication tests do not need a live Redis connection; the complete backend suite also retains its existing Redis integration tests.

Token rejection scenarios cover wrong issuer, audience, signature, and algorithm; expired and not-yet-valid tokens; unsigned tokens; missing expiry; invalid subjects; and malformed token text. Separate tests check missing tokens, missing roles, and the `admin`-only case.

The end-to-end profile test updates a username in PostgreSQL after signin and checks that `/me` returns the new value. Its timestamp comparison permits PostgreSQL's microsecond precision when round-tripping a .NET timestamp.

To reproduce the backend checks from the repository root with .NET 10 and Docker available:

```sh
dotnet test apps/api/NovaKart.slnx -c Release --nologo -v minimal
dotnet format whitespace apps/api/NovaKart.slnx --verify-no-changes
dotnet format style apps/api/NovaKart.slnx --verify-no-changes
```

The Release test command builds the solution before executing tests, including production projects where warnings are treated as errors.

## Commits and delivery status

The implementation was split into the four requested local commits:

| Commit    | Subject                                                 | Contents                                                                                                             |
| --------- | ------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------- |
| `7c638a8` | `refactor(api): rename customer role to user`           | Enum rename, role migration, and seed updates                                                                        |
| `3b20706` | `feat(api): add signup endpoint`                        | Signup command/handler/validation, password adapter, persistence, profile mapping, and email normalization migration |
| `bb529fc` | `feat(api): add jwt signin and authorized user profile` | Signin, JWT issuance/validation, role policy, `/me`, OpenAPI, configuration, and quickstart                          |
| `0b31765` | `test(api): cover signup signin and jwt authorization`  | Authentication/migration tests and test fixture configuration                                                        |

At implementation handoff, the branch existed locally as `feat/add-jwt-auth`. Publishing to `upstream` (`asevensoft/novakart`) was blocked: HTTPS Git credentials were unavailable, SSH authentication failed, and the connected GitHub account lacked repository write permission. The implementation was not reported as pushed.

After configuring an account with write access, the intended command is:

```sh
git push -u upstream feat/add-jwt-auth
```

This walkthrough and its README link are a subsequent documentation change, left uncommitted to preserve the existing four-commit history.

## Implementation boundaries

- There are no refresh tokens, logout/revocation endpoint, password reset, email verification, or multi-factor flows in this change. Users sign in again after expiry.
- JWT role claims remain valid until token expiry under the current validation rules; role changes are not immediately reflected in an already issued token's authorization claim.
- `/me` is limited to the `user` role, as requested. It is not a general admin profile endpoint.
- The private key is supplied by configuration. Overlapping key rotation and a public key discovery/JWKS endpoint were not implemented.
- No frontend session storage, UI components, or new cross-origin configuration was implemented. The frontend example above illustrates consumption only.
- Seed password strings remain placeholders. New registrations use ASP.NET Core hashing; there is no bcrypt-password migration in this work.

## Complete changed-file index

The following index covers every backend file changed by the four implementation commits. Existing supporting files linked in the walkthrough are identified as existing when discussed; they are not counted as new implementation changes.

### API host and HTTP authentication

| File                                                                                                                                                       | Responsibility                                                                                     |
| ---------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------- |
| [NovaKart.WebApi/Program.cs](../../api/NovaKart.WebApi/Program.cs)                                                                                         | Composes services, orders authentication/authorization middleware, and maps routes.                |
| [NovaKart.WebApi/Authentication/AuthenticationConfiguration.cs](../../api/NovaKart.WebApi/Authentication/AuthenticationConfiguration.cs)                   | Validates settings and configures signing credentials, bearer authentication, and the user policy. |
| [NovaKart.WebApi/Authentication/BearerSecurityTransformer.cs](../../api/NovaKart.WebApi/Authentication/BearerSecurityTransformer.cs)                       | Adds the bearer scheme and security requirements to OpenAPI.                                       |
| [NovaKart.WebApi/Authentication/JwtSettings.cs](../../api/NovaKart.WebApi/Authentication/JwtSettings.cs)                                                   | Defines JWT issuer, audience, private key, and lifetime configuration.                             |
| [NovaKart.WebApi/Authentication/JwtTokenIssuer.cs](../../api/NovaKart.WebApi/Authentication/JwtTokenIssuer.cs)                                             | Creates signed access tokens and returns their lifetime.                                           |
| [NovaKart.WebApi/Endpoints/v1/Authentication/AuthenticationEndpoints.cs](../../api/NovaKart.WebApi/Endpoints/v1/Authentication/AuthenticationEndpoints.cs) | Maps signup, signin, and me; handles HTTP binding, status codes, challenges, and cache headers.    |
| [NovaKart.WebApi/NovaKart.WebApi.csproj](../../api/NovaKart.WebApi/NovaKart.WebApi.csproj)                                                                 | Adds JWT bearer authentication and pins the patched transitive cryptography package.               |

### Application use cases and contracts

| File                                                                                                                                                       | Responsibility                                                                     |
| ---------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------- |
| [NovaKart.Application/Common/Authentication/IAccessTokenIssuer.cs](../../api/NovaKart.Application/Common/Authentication/IAccessTokenIssuer.cs)             | Abstracts access-token creation for application handlers.                          |
| [NovaKart.Application/Common/Authentication/IPasswordService.cs](../../api/NovaKart.Application/Common/Authentication/IPasswordService.cs)                 | Abstracts password hashing, verification, and rehash signaling.                    |
| [NovaKart.Application/Dtos/Users/AccessTokenResponse.cs](../../api/NovaKart.Application/Dtos/Users/AccessTokenResponse.cs)                                 | Defines accessToken, tokenType, and expiresIn.                                     |
| [NovaKart.Application/Dtos/Users/AuthUserResponse.cs](../../api/NovaKart.Application/Dtos/Users/AuthUserResponse.cs)                                       | Maps a User into the public authentication profile and lowercase role.             |
| [NovaKart.Application/Features/Authentication/GetMe/GetMeQuery.cs](../../api/NovaKart.Application/Features/Authentication/GetMe/GetMeQuery.cs)             | Carries the authenticated user ID to the profile use case.                         |
| [NovaKart.Application/Features/Authentication/GetMe/GetMeHandler.cs](../../api/NovaKart.Application/Features/Authentication/GetMe/GetMeHandler.cs)         | Loads the current profile or returns an unauthorized result for a missing account. |
| [NovaKart.Application/Features/Authentication/Signin/SigninCommand.cs](../../api/NovaKart.Application/Features/Authentication/Signin/SigninCommand.cs)     | Carries email and password to the signin use case.                                 |
| [NovaKart.Application/Features/Authentication/Signin/SigninValidator.cs](../../api/NovaKart.Application/Features/Authentication/Signin/SigninValidator.cs) | Checks signin input before credential verification.                                |
| [NovaKart.Application/Features/Authentication/Signin/SigninHandler.cs](../../api/NovaKart.Application/Features/Authentication/Signin/SigninHandler.cs)     | Verifies credentials, upgrades hashes when needed, and requests an access token.   |
| [NovaKart.Application/Features/Authentication/Signup/SignupCommand.cs](../../api/NovaKart.Application/Features/Authentication/Signup/SignupCommand.cs)     | Carries registration fields to the signup use case.                                |
| [NovaKart.Application/Features/Authentication/Signup/SignupValidator.cs](../../api/NovaKart.Application/Features/Authentication/Signup/SignupValidator.cs) | Checks registration input against required fields and length limits.               |
| [NovaKart.Application/Features/Authentication/Signup/SignupHandler.cs](../../api/NovaKart.Application/Features/Authentication/Signup/SignupHandler.cs)     | Creates a User-role account, hashes the password, saves it, and maps conflicts.    |

### Domain contracts

| File                                                                                                                               | Responsibility                                            |
| ---------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------- |
| [NovaKart.Domain/Enums/UserRole.cs](../../api/NovaKart.Domain/Enums/UserRole.cs)                                                   | Renames Customer to User while preserving numeric values. |
| [NovaKart.Domain/Interfaces/Repositories/IUserRepository.cs](../../api/NovaKart.Domain/Interfaces/Repositories/IUserRepository.cs) | Defines account lookups, insertion, and saving changes.   |

### Infrastructure and database

| File                                                                                                                                                                                               | Responsibility                                                                   |
| -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------- |
| [NovaKart.Infraestructure/Authentication/PasswordService.cs](../../api/NovaKart.Infraestructure/Authentication/PasswordService.cs)                                                                 | Adapts ASP.NET Core PasswordHasher to IPasswordService.                          |
| [NovaKart.Infraestructure/Configurations/UserConfiguration.cs](../../api/NovaKart.Infraestructure/Configurations/UserConfiguration.cs)                                                             | Configures the computed normalized email and unique index.                       |
| [NovaKart.Infraestructure/DependencyInjection.cs](../../api/NovaKart.Infraestructure/DependencyInjection.cs)                                                                                       | Registers the repository, hasher, password adapter, and UTC clock.               |
| [NovaKart.Infraestructure/NovaKart.Infraestructure.csproj](../../api/NovaKart.Infraestructure/NovaKart.Infraestructure.csproj)                                                                     | References the ASP.NET Core shared framework for password hashing.               |
| [NovaKart.Infraestructure/Persistence/Repositories/UsersRepository.cs](../../api/NovaKart.Infraestructure/Persistence/Repositories/UsersRepository.cs)                                             | Implements account lookup, persistence, and recognized unique-conflict handling. |
| [NovaKart.Infraestructure/Persistence/Migrations/20261224000100_RenameCustomerRoleToUser.cs](../../api/NovaKart.Infraestructure/Persistence/Migrations/20261224000100_RenameCustomerRoleToUser.cs) | Reversibly updates persisted role names.                                         |
| [NovaKart.Infraestructure/Persistence/Migrations/20261224232228_AddNormalizedUserEmail.cs](../../api/NovaKart.Infraestructure/Persistence/Migrations/20261224232228_AddNormalizedUserEmail.cs)     | Checks email collisions and installs the normalized-email unique index.          |
| [NovaKart.Infraestructure/SeedData/seed.sql](../../api/NovaKart.Infraestructure/SeedData/seed.sql)                                                                                                 | Updates seeded customer roles to User.                                           |

### Generated EF metadata

| File                                                                                                                                                                                                             | Responsibility                                                         |
| ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------- |
| [NovaKart.Infraestructure/Persistence/Migrations/20261224232228_AddNormalizedUserEmail.Designer.cs](../../api/NovaKart.Infraestructure/Persistence/Migrations/20261224232228_AddNormalizedUserEmail.Designer.cs) | Generated target model associated with the normalized-email migration. |
| [NovaKart.Infraestructure/Persistence/Migrations/ApplicationDbContextModelSnapshot.cs](../../api/NovaKart.Infraestructure/Persistence/Migrations/ApplicationDbContextModelSnapshot.cs)                           | Updated model snapshot used for future EF migration comparisons.       |

### Tests and test infrastructure

| File                                                                                                                                                                                             | Responsibility                                                                     |
| ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------- |
| [tests/NovaKart.WebApi.IntegrationTests/Authentication/AuthenticationConfigurationTests.cs](../../api/tests/NovaKart.WebApi.IntegrationTests/Authentication/AuthenticationConfigurationTests.cs) | Tests configuration rejection, escaped PEM input, and default expiry.              |
| [tests/NovaKart.WebApi.IntegrationTests/Authentication/AuthenticationEndpointTests.cs](../../api/tests/NovaKart.WebApi.IntegrationTests/Authentication/AuthenticationEndpointTests.cs)           | Exercises registration, signin, profile retrieval, and authorization through HTTP. |
| [tests/NovaKart.WebApi.IntegrationTests/Authentication/AuthenticationOpenApiTests.cs](../../api/tests/NovaKart.WebApi.IntegrationTests/Authentication/AuthenticationOpenApiTests.cs)             | Checks generated authentication documentation metadata.                            |
| [tests/NovaKart.WebApi.IntegrationTests/Authentication/TestJwt.cs](../../api/tests/NovaKart.WebApi.IntegrationTests/Authentication/TestJwt.cs)                                                   | Generates ephemeral keys and controlled token fixtures.                            |
| [tests/NovaKart.WebApi.IntegrationTests/Authentication/UserMigrationTests.cs](../../api/tests/NovaKart.WebApi.IntegrationTests/Authentication/UserMigrationTests.cs)                             | Tests role migration rollback and email-collision migration handling.              |
| [tests/NovaKart.WebApi.IntegrationTests/ProductsApiFixture.cs](../../api/tests/NovaKart.WebApi.IntegrationTests/ProductsApiFixture.cs)                                                           | Adds JWT settings and OpenAPI retrieval to the existing PostgreSQL API fixture.    |

### Configuration and quickstart

| File                                   | Responsibility                                                                            |
| -------------------------------------- | ----------------------------------------------------------------------------------------- |
| [.env.example](../../api/.env.example) | Documents the JWT environment variables without real signing material.                    |
| [README.md](../../api/README.md)       | Provides API contracts, operational configuration, migration notes, and example requests. |
