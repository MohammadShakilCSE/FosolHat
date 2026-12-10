import { PlusOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, Button, Empty, Flex, Select, Space, Spin, Tag } from "antd";
import { useState } from "react";
import { useSearchParams } from "react-router";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { PageHeader } from "../../layout/PageHeader";
import { cycleStatusColors } from "../cycles/cycleStatus";
import { cycleLabel } from "../price-lists/cycleLabel";
import { ShipmentCard } from "./ShipmentCard";
import { ShipmentFormModal } from "./ShipmentFormModal";

type Shipment = Schema<"ShipmentDto">;

// What the form modal is doing: closed, adding a new truck, or editing one.
type FormState = { mode: "closed" } | { mode: "new" } | { mode: "edit"; shipment: Shipment };

/**
 * Truck runs from the hubs to the Dhaka depot, for one cycle (and optionally one hub). Each truck carries packed
 * deliveries; drivers can pick those up only after the truck arrived. The cycle and hub are in the address.
 */
export function ShipmentsPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const [form, setForm] = useState<FormState>({ mode: "closed" });

  const cycles = api.useQuery("get", "/admin/cycles");
  const currentCycles = api.useQuery("get", "/cycles/current");
  const hubs = api.useQuery("get", "/admin/hubs");

  // No cycle in the address: the cycle taking orders with the earliest cut-off, else the newest cycle.
  const cycleId = searchParams.get("cycleId") ?? currentCycles.data?.[0]?.id ?? cycles.data?.[0]?.id;
  const cycle = cycles.data?.find((c) => c.id === cycleId);
  const hubId = searchParams.get("hubId") ?? undefined;

  const query = { params: { query: { cycleId: cycleId ?? "", hubId } } };
  const shipments = api.useQuery("get", "/admin/shipments", query, { enabled: cycleId !== undefined });
  // The cycle's deliveries tell each truck which packed deliveries are still waiting at its hub.
  const deliveries = api.useQuery("get", "/admin/deliveries", query, { enabled: cycleId !== undefined });

  function choose(nextCycleId: string | undefined, nextHubId: string | undefined) {
    const params: Record<string, string> = {};
    if (nextCycleId !== undefined) {
      params.cycleId = nextCycleId;
    }
    if (nextHubId !== undefined) {
      params.hubId = nextHubId;
    }
    setSearchParams(params);
  }

  const loadError = cycles.error ?? hubs.error ?? shipments.error ?? deliveries.error;
  const list = shipments.data ?? [];

  return (
    <>
      <PageHeader
        title="Shipments"
        description="Trucks from the hubs to Dhaka. Load the packed deliveries, then mark the truck as left and arrived: drivers pick up only after it arrived."
        extra={
          <Button type="primary" icon={<PlusOutlined />} disabled={cycle === undefined} onClick={() => setForm({ mode: "new" })}>
            New truck
          </Button>
        }
      />

      <Space style={{ marginBottom: 16 }} wrap size="middle">
        <Select
          style={{ width: 360 }}
          placeholder="Choose a cycle"
          loading={cycles.isLoading}
          value={cycle?.id}
          onChange={(value) => choose(value, hubId)}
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
        <Select
          style={{ width: 220 }}
          placeholder="All hubs"
          allowClear
          loading={hubs.isLoading}
          value={hubId}
          onChange={(value: string | undefined) => choose(cycle?.id, value)}
          options={hubs.data?.map((hub) => ({ value: hub.id, label: hub.name }))}
        />
      </Space>

      {loadError && <Alert type="error" title={getErrorMessage(loadError)} style={{ marginBottom: 16 }} />}

      {shipments.isLoading && <Spin />}
      {!shipments.isLoading && list.length === 0 && (
        <Empty description='No trucks for this cycle yet. Press "New truck".' />
      )}

      {list.map((shipment) => (
        <ShipmentCard
          key={shipment.id}
          shipment={shipment}
          waitingDeliveries={(deliveries.data ?? []).filter(
            (d) => d.hubId === shipment.hubId && d.status === "Packed" && d.shipmentId === null,
          )}
          onEdit={() => setForm({ mode: "edit", shipment })}
        />
      ))}

      {form.mode !== "closed" && cycle !== undefined && (
        <ShipmentFormModal
          cycleId={cycle.id}
          hubs={hubs.data ?? []}
          shipment={form.mode === "edit" ? form.shipment : null}
          defaultHubId={hubId}
          onClose={() => setForm({ mode: "closed" })}
        />
      )}
    </>
  );
}
