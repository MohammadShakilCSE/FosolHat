import type { Schema } from "@fosolhat/api-client";
import { Alert, Table, type TableColumnsType } from "antd";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatTaka } from "../../common/format";

type OrderLine = Schema<"OrderLineDto">;

const columns: TableColumnsType<OrderLine> = [
  { title: "Product", render: (_, line) => `${line.productNameEn} · ${line.productNameBn}` },
  { title: "Quantity", align: "right", render: (_, line) => `${line.quantity} ${line.unit}` },
  { title: "Price", align: "right", render: (_, line) => `${formatTaka(line.unitPrice)} / ${line.unit}` },
  { title: "Total", align: "right", render: (_, line) => formatTaka(line.lineTotal) },
];

/** The products in one order. Shown when an order row is opened, so it loads only then. */
export function OrderLines({ orderId }: { orderId: string }) {
  const order = api.useQuery("get", "/admin/orders/{orderId}", { params: { path: { orderId } } });

  if (order.error) {
    return <Alert type="error" title={getErrorMessage(order.error)} />;
  }

  return (
    <Table<OrderLine>
      rowKey="productId"
      size="small"
      loading={order.isLoading}
      columns={columns}
      dataSource={order.data?.lines}
      pagination={false}
    />
  );
}
