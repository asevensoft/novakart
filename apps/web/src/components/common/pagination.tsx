import { useTranslations } from "next-intl";
import { buttonVariants } from "@repo/components/ui/button";
import { Link } from "@/i18n/navigation";

type Props = {
  page: number;
  totalPages: number;
  href: (page: number) => string;
};

export function Pagination({ page, totalPages, href }: Props) {
  const t = useTranslations("common.pagination");
  if (totalPages <= 1) return null;

  const linkClass = buttonVariants({ variant: "outline" });

  return (
    <nav
      aria-label={t("label")}
      className="mt-8 flex items-center justify-center gap-4"
    >
      {page > 1 && (
        <Link href={href(page - 1)} className={linkClass}>
          {t("previous")}
        </Link>
      )}
      <span className="text-muted-foreground text-sm">
        {t("pageOf", { page, total: totalPages })}
      </span>
      {page < totalPages && (
        <Link href={href(page + 1)} className={linkClass}>
          {t("next")}
        </Link>
      )}
    </nav>
  );
}
