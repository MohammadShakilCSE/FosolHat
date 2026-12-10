import { DownloadOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, Button, Card, Col, Flex, Row, Select, Statistic, Table, Tag, Typography, type TableColumnsType } from "antd";
import { useSearchParams } from "react-router";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatTaka } from "../../common/format";
import { PageHeader } from "../../layout/PageHeader";
import { cycleStatusColors } from "../cycles/cycleStatus";
import { cycleLabel } from "../price-lists/cycleLabel";
import { downloadProductsCsv } from "./reportCsv";

type ProductRow = Schema<"CycleReportProductDto">;

/**
 * What one cycle sold and bought: sales (what buyers accepted at the door), farmer purchases (what farmers earned
 * for the weighed harvest) and the gross margin, in total and per product. The cycle is in the address (?cycleId=…).
 */
export function ReportsPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const cycles = api.useQuery("get", "/admin/cycles");

  // No cycle in the address: the newest cycle.
  const cycleId = searchParams.get("cycleId") ?? cycles.data?.[0]?.id;

  const report = api.useQuery(
    "get",
    "/admin/reports/cycles/{cycleId}",
    { params: { path: { cycleId: cycleId ?? "" } } },
    { enabled: cycleId !== undefined },
  );
  const summary = report.data?.summary;

  const columns: TableColumnsType<ProductRow> = [
    {
      title: "Product",
      render: (_, row) => (
        <>
          <strong>{row.nameEn}</strong> · {row.nameBn}
        </>
      ),
    },
    { title: "Ordered", align: "right", render: (_, row) => quantity(row.orderedQuantity, row.unit) },
    { title: "Delivered", align: "right", render: (_, row) => quantity(row.deliveredQuantity, row.unit) },
    { title: "Sales", align: "right", render: (_, row) => formatTaka(row.sales) },
    {
      title: "Bought",
      align: "right",
      render: (_, row) => (
        <>
          {quantity(row.boughtQuantity, row.unit)}
          {row.rejectedQuantity > 0 && (
            <div>
              <Typography.Text type="secondary">{quantity(row.rejectedQuantity, row.unit)} rejected</Typography.Text>
            </div>
          )}
        </>
      ),
    },
    { title: "Paid to farmers", align: "right", render: (_, row) => formatTaka(row.farmerPurchases) },
    {
      title: "Gross margin",
      align: "right",
      render: (_, row) => <span style={{ color: marginColor(row.grossMargin) }}>{formatTaka(row.grossMargin)}</span>,
    },
  ];

  return (
    <>
      <PageHeader
        title="Reports"
        description="Sales and farmer purchases per cycle. Gross margin = sales − what farmers earned; delivery and packing costs are not included."
        extra={
          <Button
            icon={<DownloadOutlined />}
            disabled={report.data === undefined || report.data.products.length === 0}
            onClick={() => report.data && downloadProductsCsv(report.data)}
          >
            Download CSV
          </Button>
        }
      />

      <Select
        style={{ width: 420, marginBottom: 16 }}
        placeholder="Choose a cycle"
        loading={cycles.isLoading}
        value={cycleId}
        onChange={(value: string) => setSearchParams({ cycleId: value })}
        options={cycles.data?.map((c) => ({
          value: c.id,
          label: (
            <Flex justify="space-between" align="center" gap={8}>
              <span>{cycleLabel(c)}</span>
              <Tag color={cycleStatusColors[c.status]} style={{ marginInlineEnd: 0 }}>
                {c.status}
              </Tag>
            </Flex>
          ),
        }))}
      />

      {report.error && <Alert type="error" title={getErrorMessage(report.error)} style={{ marginBottom: 16 }} />}

      <Row gutter={[16, 16]} style={{ marginBottom: 16 }}>
        <Col xs={12} lg={6}>
          <Card size="small">
            <Statistic title="Sales" value={formatTaka(summary?.sales ?? 0)} loading={report.isLoading} />
            {summary && (
              <Typography.Text type="secondary">
                {summary.deliveriesDelivered} deliveries
                {summary.salesCharged < summary.sales && ` · ${formatTaka(summary.salesCharged)} charged so far`}
              </Typography.Text>
            )}
          </Card>
        </Col>
        <Col xs={12} lg={6}>
          <Card size="small">
            <Statistic title="Farmer purchases" value={formatTaka(summary?.farmerPurchases ?? 0)} loading={report.isLoading} />
            {summary && <PayoutNote summary={summary} />}
          </Card>
        </Col>
        <Col xs={12} lg={6}>
          <Card size="small">
            <Statistic
              title="Gross margin"
              value={formatTaka(summary?.grossMargin ?? 0)}
              styles={{ content: { color: marginColor(summary?.grossMargin ?? 0) } }}
              loading={report.isLoading}
            />
          </Card>
        </Col>
        <Col xs={12} lg={6}>
          <Card size="small">
            <Statistic
              title="Margin on sales"
              value={summary?.grossMarginPercent === null || summary === undefined ? "–" : `${summary.grossMarginPercent}%`}
              loading={report.isLoading}
            />
          </Card>
        </Col>
      </Row>

      <Table<ProductRow>
        rowKey="productId"
        size="small"
        loading={report.isLoading}
        dataSource={report.data?.products}
        columns={columns}
        pagination={false}
        locale={{ emptyText: "Nothing was ordered, delivered or bought in this cycle." }}
      />
    </>
  );
}

/** Whether farmers have been paid for this cycle, and whether the payout matches what they earned. */
function PayoutNote({ summary }: { summary: Schema<"CycleReportSummaryDto"> }) {
  if (summary.payoutStatus === null) {
    return <Typography.Text type="secondary">No payout batch yet</Typography.Text>;
  }
  if (summary.payoutStatus === "Draft") {
    return <Typography.Text type="secondary">Payout batch not paid yet</Typography.Text>;
  }
  if (summary.farmerPayoutsPaid !== summary.farmerPurchases) {
    // Weighings logged or corrected after the batch was built change what farmers earned, not what was paid.
    return <Typography.Text type="warning">Paid {formatTaka(summary.farmerPayoutsPaid)}: weighings changed after the payout</Typography.Text>;
  }
  return <Typography.Text type="success">Paid to farmers</Typography.Text>;
}

function quantity(value: number, unit: string): string {
  if (value === 0) {
    return "–";
  }
  return `${value} ${unit.toLowerCase()}`;
}

function marginColor(value: number): string | undefined {
  return value < 0 ? "#c0392b" : undefined;
}
