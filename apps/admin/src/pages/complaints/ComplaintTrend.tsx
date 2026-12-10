import type { Schema } from "@fosolhat/api-client";
import { Flex, Tooltip, Typography } from "antd";
import dayjs from "dayjs";
import { formatTaka } from "../../common/format";
import { colors } from "../../theme";

type Month = Schema<"ComplaintReportMonthDto">;

// The tallest bar; the others are scaled to it.
const PlotHeight = 120;

/**
 * Complaints per month as columns (one series, so no legend): open and credited complaints, the ones that count.
 * Hovering a month shows its numbers; only the latest month is labelled on the chart.
 */
export function ComplaintTrend({ months }: { months: Month[] }) {
  const highest = Math.max(1, ...months.map((month) => month.complaints));
  const monthName = (month: Month) => dayjs(new Date(month.year, month.month - 1, 1)).format("MMM YYYY");

  // Screen readers get every number in one sentence instead of the picture.
  const description = months.map((month) => `${monthName(month)}: ${month.complaints}`).join(", ");

  return (
    <div role="img" aria-label={`Complaints per month. ${description}`}>
      <Flex align="flex-end" gap={2} style={{ height: PlotHeight + 20, borderBottom: `1px solid ${colors.border}` }}>
        {months.map((month, index) => {
          const isLatest = index === months.length - 1;
          const height = (month.complaints / highest) * PlotHeight;
          return (
            <Tooltip
              key={`${month.year}-${month.month}`}
              title={
                <>
                  <div>
                    <strong>{monthName(month)}</strong>
                  </div>
                  <div>{month.complaints} complaints</div>
                  <div>{month.rejected} rejected</div>
                  <div>{formatTaka(month.creditedAmount)} credited</div>
                </>
              }
            >
              {/* The whole column is the hover target, not only the bar, so short bars are easy to point at. */}
              <Flex vertical justify="flex-end" align="center" style={{ flex: 1, height: "100%", cursor: "default" }}>
                {isLatest && (
                  <Typography.Text style={{ fontSize: 12, marginBottom: 2 }}>{month.complaints}</Typography.Text>
                )}
                <div
                  style={{
                    width: 24,
                    height: Math.max(height, month.complaints > 0 ? 2 : 0),
                    background: colors.primaryBright,
                    borderRadius: "4px 4px 0 0",
                  }}
                />
              </Flex>
            </Tooltip>
          );
        })}
      </Flex>
      <Flex gap={2} style={{ marginTop: 4 }}>
        {months.map((month) => (
          <Typography.Text
            key={`${month.year}-${month.month}`}
            type="secondary"
            style={{ flex: 1, textAlign: "center", fontSize: 12 }}
          >
            {dayjs(new Date(month.year, month.month - 1, 1)).format("MMM")}
          </Typography.Text>
        ))}
      </Flex>
    </div>
  );
}
