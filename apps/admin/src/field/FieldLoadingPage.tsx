import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Card, Empty, Flex, Input, Popconfirm, Progress, Space, Spin, Tag, Typography } from "antd";
import { useState } from "react";
import { api, queryClient } from "../api";
import { getErrorMessage } from "../common/errors";
import { formatDateTime } from "../common/format";
import { shipmentStatusColor, shipmentStatusLabel } from "../common/shipmentStatus";
import { CameraScanButton } from "./CameraScanButton";

type Shipment = Schema<"ShipmentDto">;
type ShipmentDelivery = Schema<"ShipmentDeliveryDto">;

/**
 * Loading the trucks at the hub. Ops create the truck in the admin app; here the agent scans every crate as it goes
 * on the truck (the first crate of a buyer puts that buyer's delivery on it), then presses "Truck left".
 * Buyers get an SMS when the truck leaves.
 */
export function FieldLoadingPage() {
  const loading = api.useQuery("get", "/field/loading");

  if (loading.isLoading) {
    return <Spin style={{ display: "block", margin: "48px auto" }} />;
  }

  if (loading.error || loading.data === undefined) {
    return <Alert type="error" title={getErrorMessage(loading.error)} />;
  }

  const { trucks, waiting } = loading.data;
  // Trucks still being loaded first: those are the ones the agent is working on.
  const loadingTrucks = trucks.filter((truck) => truck.status === "Loading");
  const goneTrucks = trucks.filter((truck) => truck.status !== "Loading");

  return (
    <Flex vertical gap={16}>
      {loadingTrucks.length === 0 && (
        <Empty description="No truck to load yet. The Fosol Hat team adds it in the admin app." />
      )}
      {loadingTrucks.map((truck) => (
        <TruckCard key={truck.id} truck={truck} />
      ))}

      {waiting.length > 0 && (
        <Card title={`Waiting for a truck (${waiting.length})`}>
          {waiting.map((delivery) => (
            <div key={delivery.deliveryId} style={{ padding: "6px 0" }}>
              <Typography.Text strong>{delivery.organizationName}</Typography.Text>
              <Typography.Text type="secondary"> · {delivery.area}</Typography.Text>
              <div>
                <Space size={[4, 4]} wrap>
                  {delivery.crateCodes.map((code) => (
                    <Tag key={code}>{code}</Tag>
                  ))}
                </Space>
              </div>
            </div>
          ))}
        </Card>
      )}

      {goneTrucks.length > 0 && (
        <Card title="Trucks that left">
          {goneTrucks.map((truck) => (
            <Flex key={truck.id} justify="space-between" align="center" gap={8} style={{ padding: "6px 0" }}>
              <div>
                <Typography.Text strong>{truck.vehicleNumber}</Typography.Text>
                <Typography.Text type="secondary">
                  {" "}
                  · {countText(truck.deliveries.length, "buyer")} · {countText(truck.crateCount, "crate")} ·{" "}
                  {formatDateTime(truck.dispatchedAt)}
                </Typography.Text>
              </div>
              <Tag color={shipmentStatusColor(truck.status)}>{shipmentStatusLabel(truck.status)}</Tag>
            </Flex>
          ))}
        </Card>
      )}
    </Flex>
  );
}

function TruckCard({ truck }: { truck: Shipment }) {
  const { message } = App.useApp();
  const [code, setCode] = useState("");
  const scan = api.useMutation("post", "/field/loading/{shipmentId}/crates");
  const unload = api.useMutation("delete", "/field/loading/{shipmentId}/deliveries/{deliveryId}");
  const dispatch = api.useMutation("post", "/field/loading/{shipmentId}/dispatch");

  // Only trucks still loading get a card, but the status is checked anyway in case the list is stale.
  const isLoading = truck.status === "Loading";
  const loadedCrates = truck.deliveries.reduce((sum, delivery) => sum + delivery.loadedCrateCodes.length, 0);
  const crates = truck.crateCount;
  const notScanned = crates - loadedCrates;

  // Every change returns the truck; reloading the page also refreshes the "waiting" list.
  async function run(action: () => Promise<unknown>, successText: string): Promise<boolean> {
    try {
      await action();
    } catch (error) {
      message.error(getErrorMessage(error));
      return false;
    }

    message.success(successText);
    await queryClient.invalidateQueries({ queryKey: ["get", "/field/loading"] });
    return true;
  }

  // Used by the typed code box and by the camera. Returns whether the crate was loaded.
  async function scanCrate(value: string): Promise<boolean> {
    const typed = value.trim();
    if (typed === "") {
      return false;
    }

    const ok = await run(
      () => scan.mutateAsync({ params: { path: { shipmentId: truck.id } }, body: { qrCode: typed } }),
      `Crate ${typed.toUpperCase()} loaded`,
    );
    // Cleared only on success, so a mistyped code can be corrected.
    if (ok) {
      setCode("");
    }
    return ok;
  }

  return (
    <Card
      title={truck.vehicleNumber}
      extra={<Tag color={shipmentStatusColor(truck.status)}>{shipmentStatusLabel(truck.status)}</Tag>}
    >
      <Typography.Paragraph type="secondary">
        Driver: {truck.truckDriverName} · {truck.truckDriverPhone}
      </Typography.Paragraph>

      <Typography.Text strong>
        Crates scanned: {loadedCrates} of {crates}
      </Typography.Text>
      <Progress percent={crates === 0 ? 0 : Math.round((loadedCrates / crates) * 100)} style={{ marginBottom: 12 }} />

      {isLoading && (
        <Input.Search
          size="large"
          placeholder="Scan or type the crate code"
          enterButton="Load"
          value={code}
          onChange={(event) => setCode(event.target.value)}
          loading={scan.isPending}
          onSearch={(value, _event, info) => {
            // The search box also fires when cleared; only the button and Enter should load a crate.
            if (info?.source !== "clear") {
              void scanCrate(value);
            }
          }}
        />
      )}
      {isLoading && (
        <div style={{ margin: "8px 0 12px" }}>
          <CameraScanButton onScan={scanCrate} />
        </div>
      )}

      {truck.deliveries.length === 0 && <Typography.Paragraph type="secondary">Nothing on this truck yet.</Typography.Paragraph>}

      {truck.deliveries.map((delivery) => (
        <DeliveryRow
          key={delivery.deliveryId}
          delivery={delivery}
          canUnload={isLoading}
          unloading={unload.isPending}
          onUnload={() =>
            run(
              () => unload.mutateAsync({ params: { path: { shipmentId: truck.id, deliveryId: delivery.deliveryId } } }),
              `${delivery.organizationName} taken off the truck`,
            )
          }
        />
      ))}

      {isLoading && (
        <Popconfirm
          title="Has the truck left the hub?"
          description={
            notScanned > 0
              ? `${notScanned} crate(s) were not scanned. The buyers get an SMS that their order is on the way.`
              : "The buyers get an SMS that their order is on the way."
          }
          okText="Truck left"
          onConfirm={() => run(() => dispatch.mutateAsync({ params: { path: { shipmentId: truck.id } } }), "Truck on the way")}
        >
          <Button
            type="primary"
            size="large"
            block
            style={{ marginTop: 12 }}
            disabled={truck.deliveries.length === 0}
            loading={dispatch.isPending}
          >
            Truck left
          </Button>
        </Popconfirm>
      )}
    </Card>
  );
}

function DeliveryRow({
  delivery,
  canUnload,
  unloading,
  onUnload,
}: {
  delivery: ShipmentDelivery;
  canUnload: boolean;
  unloading: boolean;
  onUnload: () => void;
}) {
  const allScanned = delivery.loadedCrateCodes.length === delivery.crateCodes.length;

  return (
    <div style={{ padding: "8px 0", borderTop: "1px solid #f0f0f0" }}>
      <Flex justify="space-between" align="center" gap={8}>
        <div>
          <Typography.Text strong>{delivery.organizationName}</Typography.Text>
          <Typography.Text type="secondary"> · {delivery.area}</Typography.Text>
        </div>
        <Tag color={allScanned ? "green" : "orange"}>
          {delivery.loadedCrateCodes.length}/{delivery.crateCodes.length}
        </Tag>
      </Flex>
      <Flex justify="space-between" align="center" gap={8} style={{ marginTop: 4 }}>
        {/* Green: scanned onto the truck. Grey: still to scan. */}
        <Space size={[4, 4]} wrap>
          {delivery.crateCodes.map((code) => (
            <Tag key={code} color={delivery.loadedCrateCodes.includes(code) ? "green" : undefined}>
              {code}
            </Tag>
          ))}
        </Space>
        {canUnload && (
          <Popconfirm title="Take this buyer's crates off the truck?" onConfirm={onUnload}>
            <Button size="small" loading={unloading}>
              Take off
            </Button>
          </Popconfirm>
        )}
      </Flex>
    </div>
  );
}

// "1 crate", "3 crates".
function countText(count: number, word: string): string {
  return `${count} ${word}${count === 1 ? "" : "s"}`;
}
