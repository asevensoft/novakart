import { useFormatter } from "next-intl";
import { STORE_CURRENCY } from "@/lib/constants/store";

export function Money({ value }: { value: number }) {
  const format = useFormatter();
  return (
    <span>
      {format.number(value, { style: "currency", currency: STORE_CURRENCY })}
    </span>
  );
}
