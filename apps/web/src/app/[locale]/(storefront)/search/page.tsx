import type { Metadata } from "next";
import type { SearchParams } from "nuqs/server";
import { getTranslations, setRequestLocale } from "next-intl/server";
import { loadProductSearchParams } from "@/modules/products/constants/search-params";
import { SearchContainer } from "@/modules/products/containers/search-container";

type Props = {
  params: Promise<{ locale: string }>;
  searchParams: Promise<SearchParams>;
};

export async function generateMetadata({
  params,
  searchParams,
}: Props): Promise<Metadata> {
  const { locale } = await params;
  const { q } = await loadProductSearchParams(searchParams);
  const t = await getTranslations({ locale, namespace: "products.search" });

  return { title: q ? t("resultsFor", { query: q }) : t("allProducts") };
}

export default async function SearchPage({ params, searchParams }: Props) {
  const { locale } = await params;
  setRequestLocale(locale);

  const { q, page } = await loadProductSearchParams(searchParams);
  return <SearchContainer query={q} page={page} />;
}
