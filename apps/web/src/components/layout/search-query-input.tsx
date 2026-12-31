"use client";

import type { ComponentProps } from "react";
import { useQueryState } from "nuqs";
import { InputGroupInput } from "@repo/components/ui/input-group";
import { QUERY_PARAMS } from "@/lib/constants/query-params";
import { productSearchParams } from "@/modules/products/constants/search-params";

export function SearchQueryInput(
  props: ComponentProps<typeof InputGroupInput>,
) {
  const [q] = useQueryState(QUERY_PARAMS.q, productSearchParams.q);
  return <InputGroupInput key={q} defaultValue={q} {...props} />;
}
