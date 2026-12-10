import { DownloadOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, Button, Card, Col, DatePicker, Row, Statistic, Table, Tag, Typography, type TableColumnsType } from "antd";
import dayjs, { type Dayjs } from "dayjs";
import { useState } from "react";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatTaka } from "../../common/format";
import { PageHeader } from "../../layout/PageHeader";
import { downloadComplaintFarmersCsv, downloadComplaintProductsCsv } from "./complaintReportCsv";
import { ComplaintTrend } from "./ComplaintTrend";

type ProductRow = Schema<"ComplaintReportProductDto">;
type HubRow = Schema<"ComplaintReportHubDto">;
type FarmerRow = Schema<"ComplaintReportFarmerDto">;

const productColumns: TableColumnsType<ProductRow> = [
  {
    title: "Product",
    render: (_, row) => (
      <>
        <strong>{row.productNameEn}</strong> · {row.productNameBn}
      </>
    ),
  },
  { title: "Complaints", align: "right", dataIndex: "complaints" },
  { title: "Complained", align: "right", render: (_, row) => `${row.quantity} ${row.unit}` },
  { title: "Delivered", align: "right", render: (_, row) => `${row.deliveredQuantity} ${row.unit}` },
  { title: "Rate", align: "right", render: (_, row) => percent(row.complaintRatePercent) },
  {
    title: "Reasons",
    render: (_, row) => (
      <>
        {row.badQuality > 0 && <Tag>Bad quality {row.badQuality}</Tag>}
        {row.damaged > 0 && <Tag>Damaged {row.damaged}</Tag>}
        {row.shortWeight > 0 && <Tag>Short weight {row.shortWeight}</Tag>}
        {row.other > 0 && <Tag>Other {row.other}</Tag>}
      </>
    ),
  },
  { title: "Credited", align: "right", render: (_, row) => formatTaka(row.creditedAmount) },
];

const farmerColumns: TableColumnsType<FarmerRow> = [
  {
    title: "Farmer",
    render: (_, row) => (
      <>
        <strong>{row.farmerName}</strong>
        <div>
          <Typography.Text type="secondary">
            {row.village} · {row.farmerPhone}
          </Typography.Text>
        </div>
      </>
    ),
  },
  { title: "Hub", dataIndex: "hubName" },
  { title: "Products", render: (_, row) => row.products.join(", ") },
  {
    title: "Only source",
    align: "right",
    // Certain: the farmer was the only one who brought that product to the hub that week.
    render: (_, row) => (row.onlySource > 0 ? <Tag color="red">{row.onlySource}</Tag> : "0"),
  },
  { title: "Possible source", align: "right", dataIndex: "complaints" },
];

const hubColumns: TableColumnsType<HubRow> = [
  { title: "Hub", dataIndex: "hubName" },
  { title: "Deliveries", align: "right", dataIndex: "deliveries" },
  { title: "Complaints", align: "right", dataIndex: "complaints" },
  { title: "Per 100 deliveries", align: "right", render: (_, row) => percent(row.complaintRatePercent).replace("%", "") },
  { title: "Credited", align: "right", render: (_, row) => formatTaka(row.creditedAmount) },
];

// "4.4%", or "–" when there was nothing delivered to compare with.
function percent(value: number | null): string {
  return value === null ? "–" : `${value}%`;
}

/**
 * Complaints in a period per product, packing hub and farmer, to find quality problems at the source. Farmers are
 * traced through the week's harvest at the delivery's hub ("only source" = certain). Rejected complaints only count
 * in the totals.
 */
export function ComplaintReportPage() {
  // The last 30 days, today included (the API's default too).
  const [period, setPeriod] = useState<[Dayjs, Dayjs]>(() => [dayjs().subtract(29, "day"), dayjs()]);

  const report = api.useQuery("get", "/admin/complaints/report", {
    params: { query: { from: period[0].format("YYYY-MM-DD"), to: period[1].format("YYYY-MM-DD") } },
  });
  const summary = report.data?.summary;

  return (
    <>
      <PageHeader
        title="Complaint report"
        description="Which products, hubs and farmers complaints point to. Rejected complaints are left out of the tables."
      />

      <DatePicker.RangePicker
        style={{ marginBottom: 16 }}
        allowClear={false}
        value={period}
        onChange={(dates) => {
          if (dates?.[0] && dates[1]) {
            setPeriod([dates[0], dates[1]]);
          }
        }}
        presets={[
          { label: "Last 7 days", value: [dayjs().subtract(6, "day"), dayjs()] },
          { label: "Last 30 days", value: [dayjs().subtract(29, "day"), dayjs()] },
          { label: "Last 90 days", value: [dayjs().subtract(89, "day"), dayjs()] },
        ]}
      />

      {report.error && <Alert type="error" title={getErrorMessage(report.error)} style={{ marginBottom: 16 }} />}

      <Row gutter={[16, 16]} style={{ marginBottom: 16 }}>
        <Col xs={12} lg={6}>
          <Card size="small">
            <Statistic title="Complaints" value={summary?.total ?? 0} loading={report.isLoading} />
            {summary && (
              <Typography.Text type="secondary">
                {summary.open} open · {summary.credited} credited · {summary.rejected} rejected
              </Typography.Text>
            )}
          </Card>
        </Col>
        <Col xs={12} lg={6}>
          <Card size="small">
            <Statistic title="Claimed" value={formatTaka(summary?.claimedAmount ?? 0)} loading={report.isLoading} />
          </Card>
        </Col>
        <Col xs={12} lg={6}>
          <Card size="small">
            <Statistic title="Credited" value={formatTaka(summary?.creditedAmount ?? 0)} loading={report.isLoading} />
          </Card>
        </Col>
        <Col xs={12} lg={6}>
          <Card size="small">
            <Statistic title="Not traced to a farmer" value={summary?.withoutKnownFarmer ?? 0} loading={report.isLoading} />
            <Typography.Text type="secondary">Nothing weighed at the hub, or no hub</Typography.Text>
          </Card>
        </Col>
      </Row>

      <Card title="Last 6 months" size="small" style={{ marginBottom: 16 }}>
        {report.data && <ComplaintTrend months={report.data.months} />}
      </Card>

      <Card
        title="Per product"
        size="small"
        style={{ marginBottom: 16 }}
        extra={
          <Button
            size="small"
            icon={<DownloadOutlined />}
            disabled={!report.data || report.data.products.length === 0}
            onClick={() => report.data && downloadComplaintProductsCsv(report.data)}
          >
            CSV
          </Button>
        }
      >
        <Typography.Paragraph type="secondary">
          Rate: the quantity complained about as a share of what buyers accepted in the period.
        </Typography.Paragraph>
        <Table<ProductRow>
          rowKey="productId"
          size="small"
          columns={productColumns}
          dataSource={report.data?.products}
          loading={report.isLoading}
          pagination={false}
        />
      </Card>

      <Card
        title="Per farmer"
        size="small"
        style={{ marginBottom: 16 }}
        extra={
          <Button
            size="small"
            icon={<DownloadOutlined />}
            disabled={!report.data || report.data.farmers.length === 0}
            onClick={() => report.data && downloadComplaintFarmersCsv(report.data)}
          >
            CSV
          </Button>
        }
      >
        <Typography.Paragraph type="secondary">
          Only source: the farmer was the only one who brought that product to the hub that week, so the complaint is about
          their produce. Possible source: one of several farmers.
        </Typography.Paragraph>
        <Table<FarmerRow>
          rowKey="farmerId"
          size="small"
          columns={farmerColumns}
          dataSource={report.data?.farmers}
          loading={report.isLoading}
          pagination={false}
        />
      </Card>

      <Card title="Per packing hub" size="small">
        <Table<HubRow>
          rowKey={(row) => row.hubId ?? "none"}
          size="small"
          columns={hubColumns}
          dataSource={report.data?.hubs}
          loading={report.isLoading}
          pagination={false}
        />
      </Card>
    </>
  );
}
