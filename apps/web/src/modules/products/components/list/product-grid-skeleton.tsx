import { AspectRatio } from "@repo/components/ui/aspect-ratio";
import { Skeleton } from "@repo/components/ui/skeleton";

export function ProductGridSkeleton() {
  return (
    <div className="grid grid-cols-4 gap-5 max-[880px]:grid-cols-3 max-sm:grid-cols-2">
      {Array.from({ length: 8 }, (_, index) => (
        <div key={index} className="overflow-hidden rounded-2xl">
          <AspectRatio ratio={1}>
            <Skeleton className="size-full rounded-none" />
          </AspectRatio>
          <div className="flex flex-col gap-2 px-3.5 py-3.5">
            <Skeleton className="h-3 w-16" />
            <Skeleton className="h-4 w-32" />
            <Skeleton className="h-4 w-14" />
          </div>
        </div>
      ))}
    </div>
  );
}
