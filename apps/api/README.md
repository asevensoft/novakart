# NovaKart API authentication

The .NET 10 Minimal API exposes these JSON endpoints:

| Endpoint                   | Body / credentials                                | Success                                                      |
| -------------------------- | ------------------------------------------------- | ------------------------------------------------------------ |
| `POST /api/v1/auth/signup` | `username`, `email`, `password`, optional `phone` | `201` with profile                                           |
| `POST /api/v1/auth/signin` | `email`, `password`                               | `200` with `accessToken`, `tokenType`, `expiresIn` (seconds) |
| `GET /api/v1/auth/me`      | `Authorization: Bearer <accessToken>`             | `200` with current database profile                          |

Profiles include `id`, `username`, `email`, `role`, `phone`, and UTC `createdAt`. Password hashes are never returned. The frontend may derive display initials from `username` or `email` returned by `/me`.

Signup always persists role `User`; JWTs and authentication profiles expose `user`. Sending a `role` property cannot assign privileges. Signup does not issue tokens: call signin afterward. Passwords must be 12–128 characters. Usernames and emails are trimmed; emails are unique and matched without regard to case. Username uniqueness follows the existing PostgreSQL case-sensitive index.

Validation failures return `400` Problem Details. Duplicate email/username returns `409`. Unknown email and incorrect password return the same `401` response. Missing/invalid/expired tokens receive `401` with a bearer challenge. `/me` requires role `user`, so other roles receive `403`. Deleted users receive `401`. Products and health routes remain public.

## Configuration

Copy `.env.example` to an ignored local `.env` and configure PostgreSQL, Redis, and JWT settings. Dotenv is loaded only in Development. Hosted deployments must supply environment variables or configuration through the hosting platform.

| Environment variable   | Purpose                                                    |
| ---------------------- | ---------------------------------------------------------- |
| `Jwt__Issuer`          | Required expected token issuer                             |
| `Jwt__Audience`        | Required intended API audience                             |
| `Jwt__PrivateKeyPem`   | Required RSA private key in PEM format, at least 2048 bits |
| `Jwt__LifetimeMinutes` | Token lifetime, default 15; allowed range 1–60             |

Generate a private key locally with `openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -out jwt-private.pem`. Keep that file outside the repository. Inject its contents using a secret store or .NET user secrets. PEM values may contain real newlines or literal `\n` sequences. For dotenv, use a single quoted value with literal `\n` between PEM lines. Never commit keys, access tokens, or real credentials. All API instances must use the same configured key. Replacing the key invalidates existing tokens; overlapping key rotation is outside this implementation.

Startup rejects missing issuer/audience, invalid private keys, and invalid lifetimes. Tokens use RS256 and contain `sub`, `role`, `iss`, `aud`, `iat`, `nbf`, `exp`, and `jti`. The bearer handler validates signature, algorithm, issuer, audience, and lifetime with 30 seconds of clock skew. Auth responses carry `Cache-Control: no-store`; use HTTPS when transmitting credentials or tokens.

This implementation follows [ASP.NET Core Minimal API authentication and authorization](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/security?view=aspnetcore-10.0) for JWT validation and role policies. Local token issuance is an explicit project choice: [Microsoft recommends OAuth/OIDC providers for production token acquisition](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0). Built-in Identity API bearer tokens are not JWTs and are not used here. Refresh tokens, revocation, password reset, and email verification are outside this change. Reauthenticate after expiry.

## Database upgrade

Apply migrations through the usual deployment process before serving this version, or opt in with `Database__ApplyMigrationsOnStartup=true`. The role migration changes existing `Customer` strings to `User` and reverses them on rollback without replacing accounts or relationships. The following migration adds a computed normalized email and unique index. It aborts with an actionable message if case-insensitive duplicate emails already exist. Resolve those account conflicts before retrying; no accounts are automatically deleted or merged. Back up the database before migration.

Seed passwords are placeholders, not login credentials. Create a new account to test signin.

## Example flow

```http
POST /api/v1/auth/signup
Content-Type: application/json

{"username":"alex","email":"alex@example.com","password":"a-long-example-password","phone":null}
```

```http
POST /api/v1/auth/signin
Content-Type: application/json

{"email":"alex@example.com","password":"a-long-example-password"}
```

```http
GET /api/v1/auth/me
Authorization: Bearer <accessToken from signin>
```

## Validation

With Docker running, execute from the repository root:

```sh
dotnet test apps/api/NovaKart.slnx
dotnet build apps/api/NovaKart.slnx -c Release
dotnet format whitespace apps/api/NovaKart.slnx --verify-no-changes
dotnet format style apps/api/NovaKart.slnx --verify-no-changes
```

Tests generate ephemeral RSA keys and use PostgreSQL/Redis Testcontainers; production credentials are not required.
