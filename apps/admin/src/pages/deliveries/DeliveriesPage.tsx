import { SendOutlined, UserSwitchOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Card, Flex, Select, Space, Table, Tag, Typography, type TableColumnsType } from "antd";
import { useState } from "react";
import { useSearchParams } from "react-router";
import { api, queryClient } from "../../api";
import { deliverySlotColors, deliverySlotLabels } from "../../common/deliverySlot";
import { deliveryStatusColors, deliveryStatusLabels, deliveryStatuses } from "../../common/deliveryStatus";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime, formatTaka } from "../../common/format";
import { shipmentStatusColor, shipmentStatusLabel } from "../../common/shipmentStatus";
import { PageHeader } from "../../layout/PageHeader";
import { cycleStatusColors } from "../cycles/cycleStatus";
import { cycleLabel } from "../price-lists/cycleLabel";
import { AssignDeliveryModal } from "./AssignDeliveryModal";
import { DeliveryDetails } from "./DeliveryDetails";

type Delivery = Schema<"DeliveryDto">;

/**
 * The week's deliveries, one per locked order: create them after the cut-off, then choose the hub that packs each one
 * and the driver who delivers it. Hub agents and drivers move them along in the field app.
 * The cycle and hub are in the address (?cycleId=…&hubId=…).
 */
export function DeliveriesPage() {
  const { message } = App.useApp();
  const [searchParams, setSearchParams] = useSearchParams();
  const [assigning, setAssigning] = useState<Delivery | null>(null);

  const cycles = api.useQuery("get", "/admin/cycles");
  const currentCycles = api.useQuery("get", "/cycles/current");
  const hubs = api.useQuery("get", "/admin/hubs");

  // No cycle in the address: the cycle taking orders with the earliest cut-off, else the newest cycle.
  const cycleId = searchParams.get("cycleId") ?? currentCycles.data?.[0]?.id ?? cycles.data?.[0]?.id;
  const cycle = cycles.data?.find((c) => c.id === cycleId);
  const hubId = searchParams.get("hubId") ?? undefined;

  const deliveries = api.useQuery(
    "get",
    "/admin/deliveries",
    { params: { query: { cycleId: cycleId ?? "", hubId } } },
    { enabled: cycleId !== undefined },
  );

  const generate = api.useMutation("post", "/admin/deliveries/generate");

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

  async function createDeliveries() {
    if (cycle === undefined) {
      return;
    }

    try {
      const result = await generate.mutateAsync({ body: { cycleId: cycle.id } });
      message.success(
        result.created === 0 ? "Every locked order already has a delivery." : `${result.created} deliveries created`,
      );
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/deliveries"] });
  }

  const columns: TableColumnsType<Delivery> = [
    {
      title: "Buyer",
      render: (_, row) => (
        <div>
          <div style={{ fontWeight: 600 }}>{row.organizationName}</div>
          <Typography.Text type="secondary">{row.area}</Typography.Text>
        </div>
      ),
    },
    {
      title: "Slot",
      render: (_, row) => <Tag color={deliverySlotColors[row.deliverySlot]}>{deliverySlotLabels[row.deliverySlot]}</Tag>,
    },
    {
      title: "Hub",
      render: (_, row) => row.hubName ?? <Typography.Text type="warning">Not chosen</Typography.Text>,
    },
    {
      title: "Driver",
      render: (_, row) => row.driverPhoneNumber ?? <Typography.Text type="warning">Not chosen</Typography.Text>,
    },
    {
      title: "Status",
      render: (_, row) => (
        <Space size={4} wrap>
          <Tag color={deliveryStatusColors[row.status]}>{deliveryStatusLabels[row.status]}</Tag>
          {/* Packed deliveries on a truck: where the truck is. */}
          {row.shipmentId !== null && row.status === "Packed" && (
            <Tag color={shipmentStatusColor(row.shipmentStatus)}>Truck: {shipmentStatusLabel(row.shipmentStatus)}</Tag>
          )}
        </Space>
      ),
    },
    { title: "Crates", align: "right", render: (_, row) => row.crates.length },
    {
      title: "Total",
      align: "right",
      render: (_, row) =>
        row.deliveredTotal === null ? (
          formatTaka(row.orderedTotal)
        ) : (
          <div>
            <div>{formatTaka(row.deliveredTotal)}</div>
            {row.deliveredTotal !== row.orderedTotal && (
              <Typography.Text type="secondary" delete>
                {formatTaka(row.orderedTotal)}
              </Typography.Text>
            )}
          </div>
        ),
    },
    {
      title: "",
      align: "right",
      render: (_, row) => (
        // After pick-up nothing can be reassigned (the API checks this too).
        <Button
          icon={<UserSwitchOutlined />}
          disabled={row.status === "OutForDelivery" || row.status === "Delivered"}
          onClick={() => setAssigning(row)}
        >
          Assign
        </Button>
      ),
    },
  ];

  const list = deliveries.data ?? [];
  const loadError = cycles.error ?? hubs.error ?? deliveries.error;

  return (
    <>
      <PageHeader
        title="Deliveries"
        description="One delivery per locked order. Choose the hub that packs it and the driver who takes it to the buyer."
        extra={
          <Button
            type="primary"
            icon={<SendOutlined />}
            disabled={cycle === undefined}
            loading={generate.isPending}
            onClick={createDeliveries}
          >
            Create deliveries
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
        {cycle !== undefined && (
          <Typography.Text type="secondary">Cut-off {formatDateTime(cycle.cutoffAt)}</Typography.Text>
        )}
      </Space>

      {loadError && <Alert type="error" title={getErrorMessage(loadError)} style={{ marginBottom: 16 }} />}

      <Card
        title="Deliveries"
        extra={
          <Space size={4} wrap>
            {deliveryStatuses.map((status) => (
              <Tag key={status} color={deliveryStatusColors[status]}>
                {deliveryStatusLabels[status]} {list.filter((d) => d.status === status).length}
              </Tag>
            ))}
          </Space>
        }
      >
        <Table<Delivery>
          rowKey="id"
          loading={deliveries.isLoading}
          columns={columns}
          dataSource={list}
          expandable={{ expandedRowRender: (delivery) => <DeliveryDetails delivery={delivery} /> }}
          pagination={{ pageSize: 50, hideOnSinglePage: true }}
          locale={{ emptyText: "No deliveries yet. After the cut-off, press \"Create deliveries\"." }}
          scroll={{ x: true }}
        />
      </Card>

      {assigning !== null && (
        <AssignDeliveryModal delivery={assigning} hubs={hubs.data ?? []} onClose={() => setAssigning(null)} />
      )}
    </>
  );
}
