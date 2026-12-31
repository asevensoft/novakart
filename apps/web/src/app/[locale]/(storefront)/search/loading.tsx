import { ProductGridSkeleton } from "@/modules/products/components/list/product-grid-skeleton";

export default function SearchLoading() {
  return (
    <div className="mx-auto max-w-[1280px] px-5 pt-6 pb-16">
      <ProductGridSkeleton />
    </div>
  );
}
