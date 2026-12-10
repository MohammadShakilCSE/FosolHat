import type { Schema } from "@fosolhat/api-client";
import { Alert, Card, Flex, Segmented, Select, Space, Table, Tag, Typography, type TableColumnsType } from "antd";
import { useSearchParams } from "react-router";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime, formatTaka } from "../../common/format";
import { PageHeader } from "../../layout/PageHeader";
import { cycleStatusColors } from "../cycles/cycleStatus";
import { cycleLabel } from "../price-lists/cycleLabel";
import { HeldOrderActions } from "./HeldOrderActions";
import { OrderLines } from "./OrderLines";
import { orderStatusColors, orderStatusLabels, orderStatuses } from "./orderStatus";

type OrderSummary = Schema<"AdminOrderSummaryDto">;
type ProductDemand = Schema<"ProductDemandDto">;
type OrderStatus = Schema<"OrderStatus">;

// "All" is not a status: it means "no status filter".
type StatusFilter = OrderStatus | "All";

const demandColumns: TableColumnsType<ProductDemand> = [
  { title: "Product", render: (_, row) => `${row.productNameEn} · ${row.productNameBn}` },
  { title: "Total quantity", align: "right", render: (_, row) => `${row.totalQuantity} ${row.unit}` },
  { title: "Orders", dataIndex: "orderCount", align: "right" },
  { title: "Buyers pay", align: "right", render: (_, row) => formatTaka(row.totalAmount) },
];

const orderColumns: TableColumnsType<OrderSummary> = [
  { title: "Buyer", render: (_, order) => order.organizationName ?? "Unknown organization" },
  { title: "Market", dataIndex: "market" },
  {
    title: "Status",
    render: (_, order) => (
      <Space size={4}>
        <Tag color={orderStatusColors[order.status]}>{orderStatusLabels[order.status]}</Tag>
        {/* Filled in automatically from the buyer's standing order (they may have changed it since). */}
        {order.fromStandingOrder && <Tag>Standing</Tag>}
        {order.fromFarmBox && <Tag color="lime">Farm box</Tag>}
      </Space>
    ),
  },
  {
    title: "Waiting for payment",
    render: (_, order) => order.status === "OnHold" && <HeldOrderActions order={order} />,
  },
  { title: "Products", dataIndex: "lineCount", align: "right" },
  { title: "Total", align: "right", render: (_, order) => formatTaka(order.total) },
  { title: "Last change", render: (_, order) => formatDateTime(order.updatedAt) },
];

/**
 * Buyers' weekly orders: pick a cycle to see how much of each product was ordered (what to buy from farmers),
 * and every order. Open an order to see its products. The cycle is in the address (?cycleId=…).
 */
export function OrdersPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const cycles = api.useQuery("get", "/admin/cycles");
  const currentCycles = api.useQuery("get", "/cycles/current");

  // No cycle in the address: the cycle taking orders with the earliest cut-off, else the newest cycle.
  const cycleId = searchParams.get("cycleId") ?? currentCycles.data?.[0]?.id ?? cycles.data?.[0]?.id;
  const cycle = cycles.data?.find((c) => c.id === cycleId);

  const statusParam = searchParams.get("status");
  const status: StatusFilter = orderStatuses.find((s) => s === statusParam) ?? "All";

  const demand = api.useQuery(
    "get",
    "/admin/orders/demand",
    { params: { query: { cycleId: cycleId ?? "" } } },
    { enabled: cycleId !== undefined },
  );

  const orders = api.useQuery(
    "get",
    "/admin/orders",
    { params: { query: { cycleId, status: status === "All" ? undefined : status } } },
    { enabled: cycleId !== undefined },
  );

  function choose(nextCycleId: string | undefined, nextStatus: StatusFilter) {
    const params: Record<string, string> = {};
    if (nextCycleId !== undefined) {
      params.cycleId = nextCycleId;
    }
    if (nextStatus !== "All") {
      params.status = nextStatus;
    }
    setSearchParams(params);
  }

  const loadError = cycles.error ?? demand.error ?? orders.error;

  return (
    <>
      <PageHeader
        title="Orders"
        description="What buyers ordered each week. Orders can change until the cut-off; then they are locked automatically. A prepaid buyer's order their wallet doesn't cover goes on hold until they pay."
      />

      <Space style={{ marginBottom: 16 }} wrap size="middle">
        <Select
          style={{ width: 360 }}
          placeholder="Choose a cycle"
          loading={cycles.isLoading}
          value={cycle?.id}
          onChange={(value) => choose(value, status)}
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
        {cycle !== undefined && (
          <Typography.Text type="secondary">Cut-off {formatDateTime(cycle.cutoffAt)}</Typography.Text>
        )}
      </Space>

      {loadError && <Alert type="error" title={getErrorMessage(loadError)} style={{ marginBottom: 16 }} />}

      <Card title="What buyers ordered" style={{ marginBottom: 16 }}>
        <Table<ProductDemand>
          rowKey="productId"
          size="small"
          loading={demand.isLoading}
          columns={demandColumns}
          dataSource={demand.data}
          pagination={false}
          locale={{ emptyText: "No orders in this cycle yet." }}
        />
      </Card>

      <Card
        title="Orders"
        extra={
          <Segmented<StatusFilter>
            options={[{ value: "All", label: "All" }, ...orderStatuses.map((s) => ({ value: s, label: orderStatusLabels[s] }))]}
            value={status}
            onChange={(value) => choose(cycle?.id, value)}
          />
        }
      >
        <Table<OrderSummary>
          rowKey="id"
          loading={orders.isLoading}
          columns={orderColumns}
          dataSource={orders.data}
          expandable={{ expandedRowRender: (order) => <OrderLines orderId={order.id} /> }}
          pagination={{ pageSize: 50, hideOnSinglePage: true }}
          locale={{ emptyText: "No orders." }}
        />
      </Card>
    </>
  );
}
