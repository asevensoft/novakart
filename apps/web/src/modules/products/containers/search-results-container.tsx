import { getTranslations } from "next-intl/server";
import { buttonVariants } from "@repo/components/ui/button";
import { getProducts } from "../queries/get-products";
import { ProductGrid } from "../components/list/product-grid";
import { serializeProductSearchParams } from "../constants/search-params";
import { EmptyState } from "@/components/common/empty-state";
import { ErrorState } from "@/components/common/error-state";
import { Pagination } from "@/components/common/pagination";
import { Link } from "@/i18n/navigation";
import { clientRoutes } from "@/routes/client-routes";

type Props = {
  query: string;
  page: number;
};

export async function SearchResultsContainer({ query, page }: Props) {
  const result = await getProducts({
    searchTerm: query || undefined,
    pageNumber: page,
  });
  if (!result.success) return <ErrorState error={result.error} />;

  const t = await getTranslations("products.search");
  const tPagination = await getTranslations("common.pagination");
  const { products, totalCount, pageNumber, pageSize } = result.data;
  const pageHref = (target: number) =>
    clientRoutes.storefront.search +
    serializeProductSearchParams({ q: query, page: target });

  if (products.length === 0 && totalCount > 0) {
    return (
      <EmptyState
        message={t("pageOutOfRange")}
        action={
          <Link
            href={pageHref(1)}
            className={buttonVariants({
              variant: "outline",
              className: "mt-2",
            })}
          >
            {tPagination("firstPage")}
          </Link>
        }
      />
    );
  }

  if (products.length === 0) {
    return (
      <EmptyState
        message={query ? t("noResults", { query }) : t("noProducts")}
      />
    );
  }

  return (
    <>
      <p className="text-muted-foreground mb-5 text-sm">
        {t("count", { count: totalCount })}
      </p>
      <ProductGrid products={products} />
      <Pagination
        page={pageNumber}
        totalPages={Math.ceil(totalCount / pageSize)}
        href={pageHref}
      />
    </>
  );
}
