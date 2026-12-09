/**
 * How amounts in taka are shown: "৳60" in English, "৬০৳" in Bangla, with decimals only when the amount has them (৳20.50).
 * Use with next-intl: format.number(price, takaFormat(price)).
 */
export function takaFormat(value: number) {
  return {
    style: "currency",
    currency: "BDT",
    currencyDisplay: "narrowSymbol",
    minimumFractionDigits: Number.isInteger(value) ? 0 : 2,
    maximumFractionDigits: 2,
  } as const;
}
