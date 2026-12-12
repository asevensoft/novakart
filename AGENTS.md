# Repository Guidelines

## Project Structure & Module Organization

NovaKart is a pnpm/Turborepo monorepo with a Next.js storefront and a .NET 10 API.

- `apps/web/src/app/`: locale-based routes and layouts; `src/modules/`: feature components, queries, and types. Translations live in `apps/web/messages/`.
- `packages/components/src/`: shared UI, form fields, hooks, and utilities. Shared ESLint and TypeScript configurations live alongside this package.
- `apps/api/`: `NovaKart.Domain`, `NovaKart.Application`, `NovaKart.Infraestructure` (retain this spelling), and `NovaKart.WebApi` projects.
- `apps/api/tests/NovaKart.WebApi.IntegrationTests/`: backend tests.
- `apps/docs/`: architecture, roadmap, and deployment documentation; `scripts/`: Git-hook validation scripts.

## Build, Test, and Development Commands

Run these from the repository root. Use pnpm 9 and the .NET 10 SDK.

- `pnpm install`: install workspace dependencies and initialize Husky hooks.
- `pnpm dev`: start development tasks; `pnpm --filter web dev` starts only the storefront on port 3000.
- `pnpm build`: build the frontend and API through Turborepo.
- `pnpm lint` and `pnpm check-types`: run configured workspace lint and TypeScript checks.
- `pnpm format`: format TypeScript, TSX, and Markdown with Prettier.
- `pnpm --filter web check-messages`: validate translation consistency.
- `dotnet test apps/api/NovaKart.slnx`: run backend tests; start Docker for PostgreSQL and Redis Testcontainers.

## Coding Style & Naming Conventions

Use two-space indentation in TypeScript/TSX, double quotes, and semicolons; let Prettier format files. Use kebab-case filenames, PascalCase React components, and camelCase functions. Import shared components through `@repo/components` and web source through `@/`.

Use four-space indentation and PascalCase types/methods in C#. Follow existing feature folders. Verify backend formatting with `dotnet format whitespace apps/api/NovaKart.slnx --verify-no-changes` and the equivalent `style` command. Production builds treat warnings as errors.

## Testing Guidelines

Backend tests use xUnit and ASP.NET Core testing utilities. Name classes `*Tests` and methods descriptively, following existing underscore-separated scenarios. Add regression tests for changed behavior. No coverage threshold or frontend test runner is configured; validate frontend changes with lint, type checks, builds, and manual UI checks.

## Commit & Pull Request Guidelines

Use scoped Conventional Commits, such as `feat(web): add product filters`. Commitlint requires a scope, lowercase subject, no trailing period, and a maximum 100-character header. Husky checks staged files before commits and affected builds before pushes.

PRs should describe behavior changes, link relevant issues, and report validation results. Include screenshots for UI changes and document configuration changes.

## Security & Configuration

Start from each app's `.env.example`; keep credentials in ignored local environment files. Consult `apps/docs/DEPLOYMENT.md` for deployment configuration.
