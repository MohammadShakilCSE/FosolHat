import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Card, Empty, Flex, Input, Space, Spin, Tag, Typography } from "antd";
import { api, queryClient } from "../api";
import { deliveryStatusColors, deliveryStatusLabels } from "../common/deliveryStatus";
import { getErrorMessage } from "../common/errors";
import { CameraScanButton } from "./CameraScanButton";

type Delivery = Schema<"DeliveryDto">;

/**
 * Packing at the hub: one card per buyer with what to pack. The agent scans (or types) the QR sticker of each crate,
 * then presses "Packing done". A packed delivery can be reopened until the driver picks it up.
 */
export function FieldPackingPage() {
  const deliveries = api.useQuery("get", "/field/packing-list");

  if (deliveries.isLoading) {
    return <Spin style={{ display: "block", margin: "48px auto" }} />;
  }

  if (deliveries.error) {
    return <Alert type="error" title={getErrorMessage(deliveries.error)} />;
  }

  const list = deliveries.data ?? [];
  if (list.length === 0) {
    return <Empty description="Nothing to pack yet." />;
  }

  return (
    <Flex vertical gap={16}>
      {list.map((delivery) => (
        <PackingCard key={delivery.id} delivery={delivery} />
      ))}
    </Flex>
  );
}

function PackingCard({ delivery }: { delivery: Delivery }) {
  const { message } = App.useApp();
  const addCrate = api.useMutation("post", "/field/packing-list/{deliveryId}/crates");
  const removeCrate = api.useMutation("delete", "/field/packing-list/{deliveryId}/crates/{qrCode}");
  const markPacked = api.useMutation("post", "/field/packing-list/{deliveryId}/packed");
  const reopen = api.useMutation("post", "/field/packing-list/{deliveryId}/reopen");

  const path = { deliveryId: delivery.id };
  const packing = delivery.status === "Pending";

  // Every change returns the delivery; reloading the list keeps all cards up to date.
  async function run(action: () => Promise<unknown>, successText: string): Promise<boolean> {
    try {
      await action();
    } catch (error) {
      message.error(getErrorMessage(error));
      return false;
    }

    message.success(successText);
    await queryClient.invalidateQueries({ queryKey: ["get", "/field/packing-list"] });
    return true;
  }

  // Used by the typed code box and by the camera.
  function addCrateByCode(code: string): Promise<boolean> {
    return run(() => addCrate.mutateAsync({ params: { path }, body: { qrCode: code } }), `Crate ${code.toUpperCase()} added`);
  }

  return (
    <Card
      title={delivery.organizationName}
      extra={<Tag color={deliveryStatusColors[delivery.status]}>{deliveryStatusLabels[delivery.status]}</Tag>}
    >
      <Typography.Paragraph type="secondary">
        {delivery.area} · {delivery.deliveryAddress}
      </Typography.Paragraph>

      {delivery.lines.map((line) => (
        <Flex key={line.productId} justify="space-between" style={{ fontSize: 16, padding: "4px 0" }}>
          <span>
            {line.productNameBn} · {line.productNameEn}
          </span>
          <strong>
            {line.orderedQuantity} {line.unit}
          </strong>
        </Flex>
      ))}

      <Typography.Text strong style={{ display: "block", margin: "16px 0 8px" }}>
        Crates ({delivery.crates.length})
      </Typography.Text>
      <Space size={[4, 8]} wrap style={{ marginBottom: 12 }}>
        {delivery.crates.map((crate) => (
          <Tag
            key={crate.qrCode}
            closable={packing}
            onClose={(event) => {
              // Keep the tag until the API agrees; the reloaded list removes it.
              event.preventDefault();
              void run(
                () => removeCrate.mutateAsync({ params: { path: { ...path, qrCode: crate.qrCode } } }),
                `Crate ${crate.qrCode} removed`,
              );
            }}
          >
            {crate.qrCode}
          </Tag>
        ))}
      </Space>

      {packing ? (
        <>
          <Input.Search
            size="large"
            placeholder="Scan or type the crate code"
            enterButton="Add crate"
            loading={addCrate.isPending}
            onSearch={async (value, _event, info) => {
              // The search box also fires when cleared; only the button and Enter should add a crate.
              if (info?.source === "clear" || value.trim() === "") {
                return;
              }
              await addCrateByCode(value);
            }}
          />
          <div style={{ marginTop: 8 }}>
            <CameraScanButton onScan={addCrateByCode} />
          </div>
          <Button
            type="primary"
            size="large"
            block
            style={{ marginTop: 12 }}
            disabled={delivery.crates.length === 0}
            loading={markPacked.isPending}
            onClick={() => run(() => markPacked.mutateAsync({ params: { path } }), "Packing done")}
          >
            Packing done
          </Button>
        </>
      ) : (
        delivery.status === "Packed" && (
          <Button
            size="large"
            block
            loading={reopen.isPending}
            onClick={() => run(() => reopen.mutateAsync({ params: { path } }), "Reopened for packing")}
          >
            Reopen (forgot a crate)
          </Button>
        )
      )}
    </Card>
  );
}
