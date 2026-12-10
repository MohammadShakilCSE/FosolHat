import { CheckOutlined, DeleteOutlined, DownloadOutlined, PlusOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import {
  Alert,
  App,
  Button,
  Card,
  Flex,
  Popconfirm,
  Select,
  Space,
  Table,
  Tag,
  Typography,
  type TableColumnsType,
} from "antd";
import { useState } from "react";
import { api, fetchClient, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime, formatTaka } from "../../common/format";
import { PageHeader } from "../../layout/PageHeader";
import { cycleStatusColors } from "../cycles/cycleStatus";
import { cycleLabel } from "../price-lists/cycleLabel";

type PayoutBatch = Schema<"PayoutBatchDto">;
type Payout = Schema<"PayoutDto">;

/**
 * Paying farmers for a cycle: build a batch from the logged harvests, download the bKash bulk-payment file,
 * send the money, then mark the batch paid. Only then is it written to the ledger.
 */
export function PayoutsPage() {
  const { message } = App.useApp();
  const [cycleId, setCycleId] = useState<string | undefined>(undefined);

  const cycles = api.useQuery("get", "/admin/cycles");
  const batches = api.useQuery("get", "/admin/payout-batches");
  const create = api.useMutation("post", "/admin/payout-batches");
  const remove = api.useMutation("delete", "/admin/payout-batches/{batchId}");
  const markPaid = api.useMutation("post", "/admin/payout-batches/{batchId}/mark-paid");

  async function refresh() {
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/payout-batches"] });
  }

  async function build() {
    if (cycleId === undefined) {
      return;
    }
    try {
      await create.mutateAsync({ body: { cycleId } });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }
    message.success("Payout batch built");
    setCycleId(undefined);
    await refresh();
  }

  async function deleteBatch(batch: PayoutBatch) {
    try {
      await remove.mutateAsync({ params: { path: { batchId: batch.id } } });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }
    await refresh();
  }

  async function pay(batch: PayoutBatch) {
    try {
      await markPaid.mutateAsync({ params: { path: { batchId: batch.id } } });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }
    message.success("Batch marked paid");
    await refresh();
  }

  async function downloadCsv(batch: PayoutBatch) {
    // A plain link would not send the login token, so we fetch the file and hand it to the browser ourselves.
    const { data, error } = await fetchClient.GET("/admin/payout-batches/{batchId}/bkash.csv", {
      params: { path: { batchId: batch.id } },
      parseAs: "blob",
    });
    if (error !== undefined || data === undefined) {
      message.error(getErrorMessage(error));
      return;
    }

    const url = URL.createObjectURL(data);
    const link = document.createElement("a");
    link.href = url;
    link.download = `bkash-payouts-${batch.cycleName ?? batch.id}.csv`;
    link.click();
    URL.revokeObjectURL(url);
  }

  const payoutColumns: TableColumnsType<Payout> = [
    { title: "Farmer", dataIndex: "farmerName" },
    { title: "Hub", dataIndex: "hubName" },
    { title: "Phone", dataIndex: "phoneNumber" },
    {
      title: "Paid to",
      render: (_, row) => row.bkashNumber ?? <Tag>Cash at the hub</Tag>,
    },
    { title: "Amount", align: "right", render: (_, row) => formatTaka(row.amount) },
  ];

  const columns: TableColumnsType<PayoutBatch> = [
    { title: "Cycle", render: (_, row) => row.cycleName ?? "Unknown cycle" },
    {
      title: "Status",
      render: (_, row) =>
        row.status === "Paid" ? (
          <Tag color="green">Paid {row.paidAt !== null && formatDateTime(row.paidAt)}</Tag>
        ) : (
          <Tag color="gold">Draft</Tag>
        ),
    },
    { title: "Farmers", align: "right", render: (_, row) => row.payouts.length },
    { title: "Total", align: "right", render: (_, row) => <strong>{formatTaka(row.total)}</strong> },
    {
      title: "",
      align: "right",
      render: (_, row) => (
        <Space>
          <Button icon={<DownloadOutlined />} onClick={() => downloadCsv(row)}>
            bKash file
          </Button>
          {row.status === "Draft" && (
            <>
              <Popconfirm
                title="Mark this batch paid?"
                description="Do this after the money was sent. It can't be undone."
                okText="Mark paid"
                onConfirm={() => pay(row)}
              >
                <Button type="primary" icon={<CheckOutlined />}>
                  Mark paid
                </Button>
              </Popconfirm>
              <Popconfirm title="Delete this draft?" okText="Delete" onConfirm={() => deleteBatch(row)}>
                <Button danger icon={<DeleteOutlined />} aria-label="Delete draft" />
              </Popconfirm>
            </>
          )}
        </Space>
      ),
    },
  ];

  // A cycle can have one batch; offer only the cycles without one.
  const cyclesWithBatch = new Set((batches.data ?? []).map((batch) => batch.cycleId));
  const cycleOptions = (cycles.data ?? [])
    .filter((c) => !cyclesWithBatch.has(c.id))
    .map((c) => ({
      value: c.id,
      title: cycleLabel(c),
      label: (
        <Flex justify="space-between" align="center" gap={8}>
          <span>{cycleLabel(c)}</span>
          <Tag color={cycleStatusColors[c.status]} style={{ marginInlineEnd: 0 }}>
            {c.status}
          </Tag>
        </Flex>
      ),
    }));

  const loadError = cycles.error ?? batches.error;

  return (
    <>
      <PageHeader
        title="Farmer payouts"
        description="One batch per cycle, built from the harvests hub agents logged. Pay it, then mark it paid."
      />

      <Space style={{ marginBottom: 16 }} wrap>
        <Select
          style={{ width: 360 }}
          placeholder="Choose a cycle"
          loading={cycles.isLoading}
          value={cycleId}
          onChange={setCycleId}
          options={cycleOptions}
        />
        <Button
          type="primary"
          icon={<PlusOutlined />}
          disabled={cycleId === undefined}
          loading={create.isPending}
          onClick={build}
        >
          Build payout batch
        </Button>
      </Space>

      {loadError && <Alert type="error" title={getErrorMessage(loadError)} style={{ marginBottom: 16 }} />}

      <Card>
        <Table<PayoutBatch>
          rowKey="id"
          loading={batches.isLoading}
          columns={columns}
          dataSource={batches.data ?? []}
          expandable={{
            expandedRowRender: (batch) => (
              <Table<Payout>
                rowKey="id"
                size="small"
                columns={payoutColumns}
                dataSource={batch.payouts}
                pagination={false}
              />
            ),
          }}
          pagination={{ pageSize: 20, hideOnSinglePage: true }}
          locale={{ emptyText: "No payout batches yet. Choose a cycle and build one." }}
          scroll={{ x: true }}
        />
        <Typography.Paragraph type="secondary" style={{ marginTop: 16, marginBottom: 0 }}>
          The bKash file lists farmers with a bKash number; pay the others in cash at their hub.
        </Typography.Paragraph>
      </Card>
    </>
  );
}
