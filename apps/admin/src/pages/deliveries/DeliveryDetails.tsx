import type { Schema } from "@fosolhat/api-client";
import { Descriptions, Table, Tag, type TableColumnsType } from "antd";
import { formatDateTime, formatTaka } from "../../common/format";

type Delivery = Schema<"DeliveryDto">;
type DeliveryLine = Schema<"DeliveryLineDto">;

const lineColumns: TableColumnsType<DeliveryLine> = [
  { title: "Product", render: (_, line) => `${line.productNameEn} · ${line.productNameBn}` },
  { title: "Ordered", align: "right", render: (_, line) => `${line.orderedQuantity} ${line.unit}` },
  {
    title: "Accepted",
    align: "right",
    render: (_, line) => (line.acceptedQuantity === null ? "-" : `${line.acceptedQuantity} ${line.unit}`),
  },
  { title: "Price", align: "right", render: (_, line) => formatTaka(line.unitPrice) },
  {
    title: "Buyer pays",
    align: "right",
    render: (_, line) => formatTaka(line.acceptedTotal ?? line.orderedTotal),
  },
];

/** The opened row of the deliveries table: address, crates, products and the hand-over. */
export function DeliveryDetails({ delivery }: { delivery: Delivery }) {
  return (
    <>
      <Descriptions size="small" column={{ xs: 1, md: 2 }} style={{ marginBottom: 12 }}>
        <Descriptions.Item label="Address">{delivery.deliveryAddress}</Descriptions.Item>
        <Descriptions.Item label="Contact">{delivery.contactPhone}</Descriptions.Item>
        <Descriptions.Item label="Crates">
          {delivery.crates.length === 0 ? "-" : delivery.crates.map((crate) => <Tag key={crate.qrCode}>{crate.qrCode}</Tag>)}
        </Descriptions.Item>
        <Descriptions.Item label="Packed">{formatDateTime(delivery.packedAt)}</Descriptions.Item>
        <Descriptions.Item label="Picked up">{formatDateTime(delivery.pickedUpAt)}</Descriptions.Item>
        <Descriptions.Item label="Delivered">
          {delivery.deliveredAt === null ? "-" : `${formatDateTime(delivery.deliveredAt)} to ${delivery.receiverName}`}
        </Descriptions.Item>
        {delivery.note && <Descriptions.Item label="Driver's note">{delivery.note}</Descriptions.Item>}
      </Descriptions>
      <Table<DeliveryLine> rowKey="productId" size="small" columns={lineColumns} dataSource={delivery.lines} pagination={false} />
    </>
  );
}
