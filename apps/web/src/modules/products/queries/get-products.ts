import "server-only";

import { fetcher } from "@/config/api/fetcher";
import type { Result } from "@/lib/types/result";
import { apiRoutes } from "@/routes/api-routes";
import { CacheTags } from "@/routes/cache-tags";
import type { GetProductsParams, GetProductsResponse } from "../types/product";

export async function getProducts(
  params: GetProductsParams = {},
): Promise<Result<GetProductsResponse>> {
  const query = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined) query.set(key, String(value));
  }

  return fetcher<GetProductsResponse>(`${apiRoutes.products.list}?${query}`, {
    next: { tags: [CacheTags.products.list] },
  });
}
