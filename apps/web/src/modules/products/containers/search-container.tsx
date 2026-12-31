import { Suspense } from "react";
import { getTranslations } from "next-intl/server";
import { buttonVariants } from "@repo/components/ui/button";
import { Skeleton } from "@repo/components/ui/skeleton";
import { ProductGridSkeleton } from "../components/list/product-grid-skeleton";
import { SearchResultsContainer } from "./search-results-container";
import { PageHeader } from "@/components/common/page-header";
import { Link } from "@/i18n/navigation";
import { clientRoutes } from "@/routes/client-routes";

type Props = {
  query: string;
  page: number;
};

export async function SearchContainer({ query, page }: Props) {
  const t = await getTranslations("products.search");

  return (
    <div className="mx-auto max-w-[1280px] px-5 pt-6 pb-16">
      <div className="flex items-baseline justify-between gap-4">
        <PageHeader
          title={query ? t("resultsFor", { query }) : t("allProducts")}
        />
        {query && (
          <Link
            href={clientRoutes.storefront.search}
            className={buttonVariants({
              variant: "link",
              className: "h-auto shrink-0 px-0 font-semibold",
            })}
          >
            {t("clearSearch")}
          </Link>
        )}
      </div>
      <Suspense
        key={`${query}:${page}`}
        fallback={
          <>
            <Skeleton className="mb-5 h-5 w-24" />
            <ProductGridSkeleton />
          </>
        }
      >
        <SearchResultsContainer query={query} page={page} />
      </Suspense>
    </div>
  );
}
