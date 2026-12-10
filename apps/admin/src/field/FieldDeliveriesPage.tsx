import { PhoneOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Card, Empty, Flex, Space, Spin, Tag, Typography } from "antd";
import { useState } from "react";
import { api, queryClient } from "../api";
import { deliverySlotColors, deliverySlotLabels } from "../common/deliverySlot";
import { deliveryStatusColors, deliveryStatusLabels } from "../common/deliveryStatus";
import { getErrorMessage } from "../common/errors";
import { formatDateTime, formatTaka } from "../common/format";
import { shipmentStatusLabel } from "../common/shipmentStatus";
import { CompleteDeliveryModal } from "./CompleteDeliveryModal";

type Delivery = Schema<"DeliveryDto">;

/**
 * The driver's route: every delivery assigned to them, by area. "Picked up" once the crates are on the truck,
 * then "Deliver" at the buyer's door to record what they accepted. Delivered stops stay visible for 12 hours.
 */
export function FieldDeliveriesPage() {
  const { message } = App.useApp();
  const [completing, setCompleting] = useState<Delivery | null>(null);
  const deliveries = api.useQuery("get", "/field/deliveries");
  const pickUp = api.useMutation("post", "/field/deliveries/{deliveryId}/pick-up");

  async function markPickedUp(delivery: Delivery) {
    try {
      await pickUp.mutateAsync({ params: { path: { deliveryId: delivery.id } } });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Picked up");
    await queryClient.invalidateQueries({ queryKey: ["get", "/field/deliveries"] });
  }

  if (deliveries.isLoading) {
    return <Spin style={{ display: "block", margin: "48px auto" }} />;
  }

  if (deliveries.error) {
    return <Alert type="error" title={getErrorMessage(deliveries.error)} />;
  }

  const list = deliveries.data ?? [];
  if (list.length === 0) {
    return <Empty description="No deliveries assigned to you." />;
  }

  return (
    <>
      <Flex vertical gap={16}>
        {list.map((delivery) => (
          <Card
            key={delivery.id}
            title={delivery.organizationName}
            extra={
              <Space size={4} wrap>
                {/* The route is sorted morning first; the slot tells the driver when the buyer expects them. */}
                <Tag color={deliverySlotColors[delivery.deliverySlot]}>{deliverySlotLabels[delivery.deliverySlot]}</Tag>
                <Tag color={deliveryStatusColors[delivery.status]}>{deliveryStatusLabels[delivery.status]}</Tag>
              </Space>
            }
            style={{ opacity: delivery.status === "Delivered" ? 0.7 : 1 }}
          >
            <Typography.Paragraph style={{ marginBottom: 4 }}>
              <strong>{delivery.area}</strong> · {delivery.deliveryAddress}
            </Typography.Paragraph>
            {delivery.contactPhone !== "" && (
              <a href={`tel:${delivery.contactPhone}`}>
                <PhoneOutlined /> {delivery.contactPhone}
              </a>
            )}

            <div style={{ margin: "12px 0" }}>
              {delivery.lines.map((line) => (
                <Flex key={line.productId} justify="space-between">
                  <span>
                    {line.productNameBn} · {line.productNameEn}
                  </span>
                  <span>
                    {line.acceptedQuantity !== null && line.acceptedQuantity !== line.orderedQuantity
                      ? `${line.acceptedQuantity} of ${line.orderedQuantity}`
                      : line.orderedQuantity}{" "}
                    {line.unit}
                  </span>
                </Flex>
              ))}
            </div>

            <Space size={[4, 8]} wrap style={{ marginBottom: 12 }}>
              <Typography.Text type="secondary">Crates:</Typography.Text>
              {delivery.crates.length === 0 && <Typography.Text type="secondary">none yet</Typography.Text>}
              {delivery.crates.map((crate) => (
                <Tag key={crate.qrCode}>{crate.qrCode}</Tag>
              ))}
            </Space>

            {delivery.status === "Pending" && (
              <Typography.Text type="secondary" style={{ display: "block" }}>
                Being packed at {delivery.hubName ?? "the hub"}.
              </Typography.Text>
            )}
            {/* On a truck that hasn't reached Dhaka: nothing to pick up yet (the API refuses it too). */}
            {delivery.status === "Packed" && delivery.shipmentId !== null && delivery.shipmentStatus !== "Arrived" && (
              <Alert type="info" title={`On the truck from ${delivery.hubName ?? "the hub"}: ${shipmentStatusLabel(delivery.shipmentStatus).toLowerCase()}.`} />
            )}
            {delivery.status === "Packed" && delivery.shipmentStatus === "Arrived" && (
              <Button type="primary" size="large" block loading={pickUp.isPending} onClick={() => markPickedUp(delivery)}>
                Picked up at the Dhaka depot
              </Button>
            )}
            {delivery.status === "Packed" && delivery.shipmentId === null && (
              <Button type="primary" size="large" block loading={pickUp.isPending} onClick={() => markPickedUp(delivery)}>
                Picked up from {delivery.hubName ?? "the hub"}
              </Button>
            )}
            {delivery.status === "OutForDelivery" && (
              <Button type="primary" size="large" block onClick={() => setCompleting(delivery)}>
                Deliver
              </Button>
            )}
            {delivery.status === "Delivered" && delivery.deliveredTotal !== null && (
              <Typography.Text style={{ display: "block" }}>
                Delivered {formatDateTime(delivery.deliveredAt)} to {delivery.receiverName} · buyer pays{" "}
                <strong>{formatTaka(delivery.deliveredTotal)}</strong>
              </Typography.Text>
            )}
          </Card>
        ))}
      </Flex>

      {completing !== null && <CompleteDeliveryModal delivery={completing} onClose={() => setCompleting(null)} />}
    </>
  );
}
