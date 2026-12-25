import "server-only";
import { cookies } from "next/headers";
import { getToken } from "next-auth/jwt";
import { getLocale } from "next-intl/server";
import { ok, fail, type Result } from "@/lib/types/result";
import { RETRY, TERMINAL_STATUSES, RETRYABLE_STATUSES } from "./retry";
import { toApiError, toNetworkError } from "./errors";

type FetcherOptions = RequestInit & {
  next?: { tags?: string[]; revalidate?: number | false };
  skipAuth?: boolean;
};

function sleep(ms: number): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

export async function fetcher<T>(
  url: string,
  options: FetcherOptions = {},
): Promise<Result<T>> {
  const headers = new Headers(options.headers);
  headers.set("Content-Type", "application/json");
  headers.set("Accept-Language", await getLocale());

  if (!options.skipAuth) {
    const cookieStore = await cookies();
    const secure = process.env.NODE_ENV === "production";
    const token = await getToken({
      req: { headers: new Headers({ cookie: cookieStore.toString() }) },
      secret: process.env.AUTH_SECRET,
      secureCookie: secure,
    });
    if (
      token &&
      typeof token.accessToken === "string" &&
      typeof token.expiresAt === "number" &&
      Date.now() < token.expiresAt
    )
      headers.set("Authorization", `Bearer ${token.accessToken}`);
  }
  const { skipAuth: _skipAuth, ...requestOptions } = options;
  void _skipAuth;
  const canRetry = !options.method || options.method.toUpperCase() === "GET";

  for (let attempt = 0; attempt <= RETRY.maxAttempts; attempt++) {
    try {
      const response = await fetch(url, {
        ...requestOptions,
        headers,
        ...(headers.has("Authorization")
          ? { cache: "no-store" as const, next: undefined }
          : {}),
      });

      if (response.ok) {
        return ok((await response.json()) as T);
      }

      if (TERMINAL_STATUSES.has(response.status)) {
        return fail(await toApiError(response));
      }

      if (
        canRetry &&
        attempt < RETRY.maxAttempts &&
        RETRYABLE_STATUSES.has(response.status)
      ) {
        await sleep(RETRY.baseDelayMs * RETRY.multiplier ** attempt);
        continue;
      }

      return fail(await toApiError(response));
    } catch (cause) {
      if (!canRetry || attempt >= RETRY.maxAttempts) {
        return fail(toNetworkError(cause));
      }
      await sleep(RETRY.baseDelayMs * RETRY.multiplier ** attempt);
    }
  }

  return fail({ status: 0, code: "UNKNOWN", message: "Unreachable" });
}
