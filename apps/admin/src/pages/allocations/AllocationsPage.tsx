import { BulbOutlined, CameraOutlined, DeleteOutlined, EditOutlined, MessageOutlined, PlusOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Card, Flex, Popconfirm, Select, Space, Table, Tag, Typography, type TableColumnsType } from "antd";
import { useState } from "react";
import { useSearchParams } from "react-router";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { HarvestPhotoModal } from "../../common/HarvestPhotoModal";
import { formatDateTime, formatTaka } from "../../common/format";
import { PageHeader } from "../../layout/PageHeader";
import { cycleStatusColors } from "../cycles/cycleStatus";
import { cycleLabel } from "../price-lists/cycleLabel";
import { AllocationFormModal } from "./AllocationFormModal";
import { SuggestionsModal } from "./SuggestionsModal";
import { buildSupplyRows, type SupplyRow } from "./supplyRows";

type Allocation = Schema<"AllocationDto">;
type HarvestLog = Schema<"HarvestLogDto">;

// The weighing whose photo is shown, or null.
interface ShownPhoto {
  allocationId: string;
  harvestLogId: string;
}

// What the form modal shows: closed, planning a new allocation, or changing one.
type ModalState = { mode: "closed" } | { mode: "create" } | { mode: "edit"; allocation: Allocation };

const supplyColumns: TableColumnsType<SupplyRow> = [
  { title: "Product", render: (_, row) => `${row.productNameEn} · ${row.productNameBn}` },
  { title: "Buyers ordered", align: "right", render: (_, row) => `${row.ordered} ${row.unit}` },
  {
    title: "Planned from farmers",
    align: "right",
    render: (_, row) => (
      <Space size={6}>
        <span>{`${row.planned} ${row.unit}`}</span>
        {/* Less planned than ordered: some buyers won't get their order unless more is planned. */}
        {row.planned < row.ordered && <Tag color="red">Short {row.ordered - row.planned}</Tag>}
      </Space>
    ),
  },
  { title: "Harvested (A + B)", align: "right", render: (_, row) => `${row.harvested} ${row.unit}` },
];

/**
 * Supply planning for one week: how much of each product buyers ordered, how much is planned from farmers
 * ("allocations"), and what hub agents weighed in so far. The cycle and hub are in the address (?cycleId=…&hubId=…).
 */
export function AllocationsPage() {
  const { message } = App.useApp();
  const [searchParams, setSearchParams] = useSearchParams();
  const [modal, setModal] = useState<ModalState>({ mode: "closed" });
  const [shownPhoto, setShownPhoto] = useState<ShownPhoto | null>(null);
  const [showSuggestions, setShowSuggestions] = useState(false);

  const cycles = api.useQuery("get", "/admin/cycles");
  const currentCycles = api.useQuery("get", "/cycles/current");
  const hubs = api.useQuery("get", "/admin/hubs");

  // No cycle in the address: the cycle taking orders with the earliest cut-off, else the newest cycle.
  const cycleId = searchParams.get("cycleId") ?? currentCycles.data?.[0]?.id ?? cycles.data?.[0]?.id;
  const cycle = cycles.data?.find((c) => c.id === cycleId);
  const hubId = searchParams.get("hubId") ?? undefined;

  const allocations = api.useQuery(
    "get",
    "/admin/allocations",
    { params: { query: { cycleId: cycleId ?? "", hubId } } },
    { enabled: cycleId !== undefined },
  );

  const demand = api.useQuery(
    "get",
    "/admin/orders/demand",
    { params: { query: { cycleId: cycleId ?? "" } } },
    { enabled: cycleId !== undefined },
  );

  const deleteAllocation = api.useMutation("delete", "/admin/allocations/{allocationId}");
  const smsFarmers = api.useMutation("post", "/admin/notifications/farmer-allocations");

  async function sendFarmerSms() {
    if (cycle === undefined) {
      return;
    }

    try {
      const result = await smsFarmers.mutateAsync({ body: { cycleId: cycle.id, hubId: hubId ?? null } });
      if (result.queued === 0) {
        message.info("Every farmer already has this message.");
      } else {
        message.success(`SMS queued for ${result.queued} ${result.queued === 1 ? "farmer" : "farmers"}`);
      }
    } catch (error) {
      message.error(getErrorMessage(error));
    }
  }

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

  async function remove(allocation: Allocation) {
    try {
      await deleteAllocation.mutateAsync({ params: { path: { allocationId: allocation.id } } });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Allocation removed");
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/allocations"] });
  }

  const allocationColumns: TableColumnsType<Allocation> = [
    {
      title: "Farmer",
      render: (_, row) => (
        <div>
          <div style={{ fontWeight: 600 }}>{row.farmerName ?? "Unknown farmer"}</div>
          <Typography.Text type="secondary">{row.farmerPhoneNumber}</Typography.Text>
        </div>
      ),
    },
    { title: "Hub", render: (_, row) => row.hubName ?? "-" },
    { title: "Product", render: (_, row) => `${row.productNameEn} · ${row.productNameBn}` },
    { title: "Planned", align: "right", render: (_, row) => `${row.quantity} ${row.unit}` },
    {
      title: "Harvested",
      render: (_, row) => (
        <Space size={4} wrap>
          <Tag color="green">A {row.harvestedGradeA}</Tag>
          <Tag color="blue">B {row.harvestedGradeB}</Tag>
          {row.rejected > 0 && <Tag color="red">Reject {row.rejected}</Tag>}
        </Space>
      ),
    },
    {
      title: "Farmer price",
      align: "right",
      render: (_, row) => (
        <div>
          <div>{`${formatTaka(row.farmerPrice)} / ${row.unit}`}</div>
          <Typography.Text type="secondary">Grade A +{row.gradeAPremiumPercent}%</Typography.Text>
        </div>
      ),
    },
    { title: "Farmer earns", align: "right", render: (_, row) => formatTaka(row.farmerAmount) },
    {
      title: "",
      align: "right",
      render: (_, row) => (
        <Space>
          <Button icon={<EditOutlined />} onClick={() => setModal({ mode: "edit", allocation: row })}>
            Change
          </Button>
          {/* Only allocations without weighings can be removed (the API checks this too). */}
          <Popconfirm
            title="Remove this allocation?"
            okText="Remove"
            onConfirm={() => remove(row)}
            disabled={row.harvestLogs.length > 0}
          >
            <Button danger icon={<DeleteOutlined />} disabled={row.harvestLogs.length > 0} />
          </Popconfirm>
        </Space>
      ),
    },
  ];

  // The weighings of one allocation, shown when its row is expanded.
  function renderHarvestLogs(allocation: Allocation) {
    const logColumns: TableColumnsType<HarvestLog> = [
      { title: "Weighed", render: (_, log) => formatDateTime(log.loggedAt) },
      { title: "Grade", render: (_, log) => <Tag>{log.grade}</Tag> },
      {
        title: "Quantity",
        align: "right",
        render: (_, log) => (
          <span style={{ textDecoration: log.isReplaced ? "line-through" : undefined }}>
            {`${log.quantity} ${allocation.unit}`}
          </span>
        ),
      },
      {
        title: "Note",
        render: (_, log) => (
          <Space size={4}>
            {log.isReplaced && <Typography.Text type="secondary">(corrected)</Typography.Text>}
            {log.note}
          </Space>
        ),
      },
      {
        title: "",
        align: "right",
        render: (_, log) =>
          log.hasPhoto && (
            <Button
              size="small"
              icon={<CameraOutlined />}
              onClick={() => setShownPhoto({ allocationId: allocation.id, harvestLogId: log.id })}
            >
              Photo
            </Button>
          ),
      },
    ];

    return (
      <Table<HarvestLog>
        rowKey="id"
        size="small"
        columns={logColumns}
        dataSource={allocation.harvestLogs}
        pagination={false}
      />
    );
  }

  const supplyRows = buildSupplyRows(demand.data ?? [], allocations.data ?? []);
  const loadError = cycles.error ?? hubs.error ?? allocations.error ?? demand.error;

  return (
    <>
      <PageHeader
        title="Allocations"
        description="Which farmer supplies what each week. Farmers are paid for what the hub agent weighs as grade A or B."
        extra={
          <Space>
            <Popconfirm
              title={hubId === undefined ? "SMS every farmer with allocations?" : "SMS this hub's farmers?"}
              description="Each farmer gets what to bring this week. Farmers who already got the same message are skipped."
              okText="Send"
              onConfirm={sendFarmerSms}
              disabled={cycle === undefined}
            >
              <Button icon={<MessageOutlined />} disabled={cycle === undefined} loading={smsFarmers.isPending}>
                SMS farmers
              </Button>
            </Popconfirm>
            <Button icon={<BulbOutlined />} disabled={cycle === undefined} onClick={() => setShowSuggestions(true)}>
              Suggest from crops
            </Button>
            <Button type="primary" icon={<PlusOutlined />} disabled={cycle === undefined} onClick={() => setModal({ mode: "create" })}>
              Plan allocation
            </Button>
          </Space>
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
        title="Ordered vs planned"
        extra={hubId !== undefined && <Typography.Text type="secondary">Planned and harvested: this hub only</Typography.Text>}
        style={{ marginBottom: 16 }}
      >
        <Table<SupplyRow>
          rowKey="productId"
          size="small"
          loading={demand.isLoading || allocations.isLoading}
          columns={supplyColumns}
          dataSource={supplyRows}
          pagination={false}
          locale={{ emptyText: "No orders or allocations in this cycle yet." }}
        />
      </Card>

      <Card title="Allocations">
        <Table<Allocation>
          rowKey="id"
          loading={allocations.isLoading}
          columns={allocationColumns}
          dataSource={allocations.data}
          pagination={{ pageSize: 50, hideOnSinglePage: true }}
          locale={{ emptyText: "Nothing planned yet." }}
          scroll={{ x: true }}
          expandable={{ expandedRowRender: renderHarvestLogs, rowExpandable: (row) => row.harvestLogs.length > 0 }}
        />
      </Card>

      {modal.mode !== "closed" && cycle !== undefined && (
        <AllocationFormModal
          cycleId={cycle.id}
          allocation={modal.mode === "edit" ? modal.allocation : null}
          defaultHubId={hubId}
          hubs={hubs.data ?? []}
          onClose={() => setModal({ mode: "closed" })}
        />
      )}

      {showSuggestions && cycle !== undefined && (
        <SuggestionsModal cycleId={cycle.id} hubId={hubId} onClose={() => setShowSuggestions(false)} />
      )}

      {shownPhoto !== null && (
        <HarvestPhotoModal
          allocationId={shownPhoto.allocationId}
          harvestLogId={shownPhoto.harvestLogId}
          source="admin"
          onClose={() => setShownPhoto(null)}
        />
      )}
    </>
  );
}
