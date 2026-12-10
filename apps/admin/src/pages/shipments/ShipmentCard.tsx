import { DeleteOutlined, EditOutlined, InboxOutlined, PrinterOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { App, Button, Card, Descriptions, Flex, Popconfirm, Select, Space, Table, Tag, type TableColumnsType } from "antd";
import { useState } from "react";
import { api, queryClient } from "../../api";
import { deliveryStatusColors, deliveryStatusLabels } from "../../common/deliveryStatus";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime } from "../../common/format";
import { shipmentStatusColor, shipmentStatusLabel } from "../../common/shipmentStatus";

type Shipment = Schema<"ShipmentDto">;
type ShipmentDelivery = Schema<"ShipmentDeliveryDto">;
type Delivery = Schema<"DeliveryDto">;

// "1 crate", "3 crates".
function countLabel(count: number, one: string, many: string): string {
  return `${count} ${count === 1 ? one : many}`;
}

interface Props {
  shipment: Shipment;
  // The hub's packed deliveries that aren't on a truck yet: what can still be loaded.
  waitingDeliveries: Delivery[];
  onEdit: () => void;
}

/**
 * One truck: what's on it and the next step. While loading, ops add the hub's packed deliveries (one, or all at once)
 * and take wrong ones off; then "Truck left" and, in Dhaka, "Arrived" so drivers can pick the deliveries up.
 */
export function ShipmentCard({ shipment, waitingDeliveries, onEdit }: Props) {
  const { message } = App.useApp();
  const [chosenDeliveryId, setChosenDeliveryId] = useState<string | undefined>(undefined);

  const load = api.useMutation("post", "/admin/shipments/{shipmentId}/deliveries");
  const loadAll = api.useMutation("post", "/admin/shipments/{shipmentId}/load-packed");
  const unload = api.useMutation("delete", "/admin/shipments/{shipmentId}/deliveries/{deliveryId}");
  const dispatch = api.useMutation("post", "/admin/shipments/{shipmentId}/dispatch");
  const arrive = api.useMutation("post", "/admin/shipments/{shipmentId}/arrive");
  const remove = api.useMutation("delete", "/admin/shipments/{shipmentId}");

  const path = { params: { path: { shipmentId: shipment.id } } };
  const isLoading = shipment.status === "Loading";

  // Runs one change, shows the error if it fails, and refreshes the trucks and the deliveries (their truck status).
  async function run(change: () => Promise<unknown>, successText: string) {
    try {
      await change();
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success(successText);
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/shipments"] });
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/deliveries"] });
  }

  async function loadChosen() {
    if (chosenDeliveryId === undefined) {
      return;
    }
    await run(() => load.mutateAsync({ ...path, body: { deliveryId: chosenDeliveryId } }), "Loaded");
    setChosenDeliveryId(undefined);
  }

  const columns: TableColumnsType<ShipmentDelivery> = [
    { title: "Buyer", dataIndex: "organizationName" },
    { title: "Area", dataIndex: "area" },
    {
      title: "Crates",
      // Green: the hub agent scanned the crate onto the truck in the field app.
      render: (_, row) =>
        row.crateCodes.map((code) => (
          <Tag key={code} color={row.loadedCrateCodes.includes(code) ? "green" : undefined}>
            {code}
          </Tag>
        )),
    },
    {
      title: "Status",
      render: (_, row) => <Tag color={deliveryStatusColors[row.status]}>{deliveryStatusLabels[row.status]}</Tag>,
    },
  ];

  if (isLoading) {
    columns.push({
      title: "",
      align: "right",
      render: (_, row) => (
        <Button
          size="small"
          onClick={() =>
            run(
              () => unload.mutateAsync({ params: { path: { shipmentId: shipment.id, deliveryId: row.deliveryId } } }),
              "Taken off the truck",
            )
          }
        >
          Take off
        </Button>
      ),
    });
  }

  return (
    <Card
      style={{ marginBottom: 16 }}
      title={
        <Space wrap>
          <span>{shipment.vehicleNumber}</span>
          <Tag color={shipmentStatusColor(shipment.status)}>{shipmentStatusLabel(shipment.status)}</Tag>
        </Space>
      }
      extra={
        <Space wrap>
          <Button icon={<PrinterOutlined />} href={`/print/shipments/${shipment.id}`} target="_blank">
            Loading list
          </Button>
          {isLoading && (
            <>
              <Button icon={<EditOutlined />} onClick={onEdit}>
                Edit
              </Button>
              {shipment.deliveries.length === 0 && (
                <Popconfirm title="Delete this truck?" onConfirm={() => run(() => remove.mutateAsync(path), "Truck deleted")}>
                  <Button icon={<DeleteOutlined />} danger>
                    Delete
                  </Button>
                </Popconfirm>
              )}
              <Popconfirm
                title="Has the truck left the hub?"
                description="Nothing can be loaded or taken off afterwards."
                onConfirm={() => run(() => dispatch.mutateAsync(path), "Truck on the way")}
              >
                <Button type="primary" disabled={shipment.deliveries.length === 0}>
                  Truck left
                </Button>
              </Popconfirm>
            </>
          )}
          {shipment.status === "InTransit" && (
            <Popconfirm
              title="Has the truck reached the Dhaka depot?"
              description="Drivers can then pick up its deliveries."
              onConfirm={() => run(() => arrive.mutateAsync(path), "Truck arrived")}
            >
              <Button type="primary">Arrived in Dhaka</Button>
            </Popconfirm>
          )}
        </Space>
      }
    >
      <Descriptions size="small" column={{ xs: 1, md: 3 }} style={{ marginBottom: 12 }}>
        <Descriptions.Item label="From">{shipment.hubName ?? "-"}</Descriptions.Item>
        <Descriptions.Item label="Truck driver">
          {shipment.truckDriverName} · {shipment.truckDriverPhone}
        </Descriptions.Item>
        <Descriptions.Item label="On board">
          {countLabel(shipment.deliveries.length, "delivery", "deliveries")} · {countLabel(shipment.crateCount, "crate", "crates")}
        </Descriptions.Item>
        <Descriptions.Item label="Left">{formatDateTime(shipment.dispatchedAt)}</Descriptions.Item>
        <Descriptions.Item label="Arrived">{formatDateTime(shipment.arrivedAt)}</Descriptions.Item>
      </Descriptions>

      {isLoading && (
        <Flex gap={8} wrap style={{ marginBottom: 12 }}>
          <Select
            style={{ minWidth: 280 }}
            placeholder={
              waitingDeliveries.length === 0 ? "No packed deliveries waiting" : "Choose a packed delivery"
            }
            disabled={waitingDeliveries.length === 0}
            value={chosenDeliveryId}
            onChange={setChosenDeliveryId}
            options={waitingDeliveries.map((delivery) => ({
              value: delivery.id,
              label: `${delivery.organizationName} · ${delivery.area} (${countLabel(delivery.crates.length, "crate", "crates")})`,
            }))}
          />
          <Button disabled={chosenDeliveryId === undefined} loading={load.isPending} onClick={loadChosen}>
            Load
          </Button>
          <Button
            icon={<InboxOutlined />}
            disabled={waitingDeliveries.length === 0}
            loading={loadAll.isPending}
            onClick={() => run(() => loadAll.mutateAsync(path), "Packed deliveries loaded")}
          >
            Load all packed ({waitingDeliveries.length})
          </Button>
        </Flex>
      )}

      <Table<ShipmentDelivery>
        rowKey="deliveryId"
        size="small"
        columns={columns}
        dataSource={shipment.deliveries}
        pagination={false}
        locale={{ emptyText: "Nothing on this truck yet." }}
        scroll={{ x: true }}
      />
    </Card>
  );
}
