import { Suspense } from "react";
import Form from "next/form";
import { Search } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import {
  InputGroup,
  InputGroupAddon,
  InputGroupInput,
} from "@repo/components/ui/input-group";
import { cn } from "@repo/components/lib/utils";
import { getPathname } from "@/i18n/navigation";
import { clientRoutes } from "@/routes/client-routes";
import { QUERY_PARAMS } from "@/lib/constants/query-params";
import { SearchQueryInput } from "@/components/layout/search-query-input";

export function SearchBar({ className }: { className?: string }) {
  const t = useTranslations("navigation");
  const locale = useLocale();

  const inputProps = {
    type: "search",
    name: QUERY_PARAMS.q,
    required: true,
    pattern: ".*\\S.*",
    title: t("searchHint"),
    autoComplete: "off",
    placeholder: t("searchPlaceholder"),
    "aria-label": t("searchLabel"),
    className: "text-foreground h-full",
  } as const;

  return (
    <Form
      role="search"
      action={getPathname({ href: clientRoutes.storefront.search, locale })}
      className={cn("min-w-0", className)}
    >
      <InputGroup className="bg-card h-[42px] rounded-full border-transparent px-1 dark:bg-card">
        <InputGroupAddon>
          <Search className="text-muted-foreground" />
        </InputGroupAddon>
        <Suspense fallback={<InputGroupInput {...inputProps} />}>
          <SearchQueryInput {...inputProps} />
        </Suspense>
      </InputGroup>
    </Form>
  );
}
