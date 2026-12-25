# NovaKart end-to-end tests

Run these commands from the repository root with a supported Node.js release (22, 24, or 26) and pnpm 9.

```sh
pnpm install --frozen-lockfile
pnpm --filter e2e exec playwright install chromium
pnpm test:e2e
```

For headless runs only, add `--only-shell` to the Chromium installation command. On Linux, add `--with-deps` if system libraries are missing. Playwright builds and starts Next.js on `127.0.0.1:3100`. Leave that port free and allow the build to reach Google Fonts. The storefront smoke test uses the catalog data bundled with the app and needs no API, database, or Redis setup.

Run `pnpm test:e2e --headed` to watch the test or `pnpm test:e2e --debug` to step through it. Open the latest HTML report with `pnpm --filter e2e exec playwright show-report`. Failed runs retain a trace and screenshot.

Put new specs in `tests/`. Use a fresh browser context for each scenario, locate elements by accessible roles and names, and use Playwright's retrying assertions. Extract fixtures or page objects when multiple tests share setup or interactions. [Playwright best practices](https://playwright.dev/docs/best-practices)
