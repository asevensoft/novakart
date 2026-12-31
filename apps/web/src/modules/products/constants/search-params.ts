import { createLoader, createSerializer, parseAsString } from "nuqs/server";
import { QUERY_PARAMS } from "@/lib/constants/query-params";
import { parseAsPage } from "@/lib/utils/search-params";

export const productSearchParams = {
  [QUERY_PARAMS.q]: parseAsString.withDefault(""),
  [QUERY_PARAMS.page]: parseAsPage.withDefault(1),
};

export const loadProductSearchParams = createLoader(productSearchParams);

export const serializeProductSearchParams =
  createSerializer(productSearchParams);
