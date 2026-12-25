import type { ApiError, ProblemDetails } from "@/lib/types/result";

export async function toApiError(response: Response): Promise<ApiError> {
  const body: ProblemDetails | null = await response.json().catch(() => null);

  return {
    status: response.status,
    code: body?.code ?? "UNKNOWN_ERROR",
    message: body?.title ?? response.statusText,
    details: body?.errors,
  };
}

export function toNetworkError(cause: unknown): ApiError {
  return {
    status: 0,
    code: "NETWORK_ERROR",
    message: cause instanceof Error ? cause.message : "Network request failed",
  };
}

type TranslateFn = {
  (key: string): string;
  has: (key: string) => boolean;
};

export function translateApiError(t: TranslateFn, error: ApiError): string {
  const key = `errors.api.${error.code}`;
  return t.has(key) ? t(key) : error.message;
}
