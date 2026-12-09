import { InputNumber, Typography } from "antd";
import { formatTaka } from "../../common/format";
import { colors } from "../../theme";
import type { PriceInput } from "./priceRows";

// Small pieces used inside the price list table.

/** A taka amount box: two decimals, no spinner arrows. */
export function MoneyInput({ value, onChange }: { value: number | null; onChange: (value: number | null) => void }) {
  return (
    <InputNumber
      style={{ width: "100%" }}
      prefix="৳"
      min={0}
      precision={2}
      controls={false}
      value={value}
      onChange={onChange}
    />
  );
}

/** The grade A premium box: 0 to 100 percent. Empty means no premium. */
export function PercentInput({ value, onChange }: { value: number | null; onChange: (value: number | null) => void }) {
  return (
    <InputNumber
      style={{ width: "100%" }}
      min={0}
      max={100}
      precision={2}
      controls={false}
      placeholder="0"
      value={value}
      onChange={onChange}
    />
  );
}

/** What Fosol Hat keeps per unit (buyer − farmer price) and as a share of the buyer price. Red if negative. */
export function Margin({ input }: { input: PriceInput }) {
  if (input.farmerPrice === null || input.buyerPrice === null || input.buyerPrice <= 0) {
    return <Typography.Text type="secondary">–</Typography.Text>;
  }

  const margin = input.buyerPrice - input.farmerPrice;
  const percent = Math.round((margin / input.buyerPrice) * 100);
  const color = margin < 0 ? colors.danger : colors.textSecondary;

  return (
    <Typography.Text style={{ color: color }}>
      {formatTaka(margin)} ({percent}%)
    </Typography.Text>
  );
}
