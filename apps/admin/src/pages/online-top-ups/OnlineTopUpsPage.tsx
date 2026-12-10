import type { Schema } from "@fosolhat/api-client";
import { Alert, Card, Select, Space, Table, Tag, Typography, type TableColumnsType } from "antd";
import { useState } from "react";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime, formatTaka } from "../../common/format";
import { PageHeader } from "../../layout/PageHeader";

type AdminOnlineTopUp = Schema<"AdminOnlineTopUpDto">;
type OnlineTopUpStatus = Schema<"OnlineTopUpStatus">;

const providerLabels: Record<Schema<"PaymentProvider">, string> = {
  Bkash: "bKash",
  Nagad: "Nagad",
};

const statusColors: Record<OnlineTopUpStatus, string> = {
  Pending: "gold",
  Completed: "green",
  Cancelled: "default",
  Failed: "red",
};

/**
 * Online top-ups buyers made with bKash or Nagad. Completed ones are already in the wallets. Use this page when a
 * buyer says "I paid but my wallet didn't change": find the payment, and look it up in the provider's merchant portal
 * with the provider payment id.
 */
export function OnlineTopUpsPage() {
  const [status, setStatus] = useState<OnlineTopUpStatus | undefined>(undefined);
  const topUps = api.useQuery("get", "/admin/online-top-ups", { params: { query: { status } } });

  const columns: TableColumnsType<AdminOnlineTopUp> = [
    { title: "Started", width: 170, render: (_, row) => formatDateTime(row.topUp.createdAt) },
    { title: "Buyer", render: (_, row) => row.organizationName ?? <Typography.Text type="secondary">Unknown</Typography.Text> },
    { title: "Paid with", width: 100, render: (_, row) => providerLabels[row.topUp.provider] },
    { title: "Amount", width: 120, align: "right", render: (_, row) => formatTaka(row.topUp.amount) },
    {
      title: "Status",
      width: 260,
      render: (_, row) => (
        <div>
          <Tag color={statusColors[row.topUp.status]}>{row.topUp.status}</Tag>
          {row.topUp.transactionId !== null && <Typography.Text copyable>{row.topUp.transactionId}</Typography.Text>}
          {row.failureReason !== null && (
            <Typography.Text type="danger" style={{ display: "block" }}>
              {row.failureReason}
            </Typography.Text>
          )}
        </div>
      ),
    },
    {
      title: "Provider payment id",
      width: 220,
      render: (_, row) =>
        row.providerPaymentId !== null && (
          <Typography.Text type="secondary" copyable>
            {row.providerPaymentId}
          </Typography.Text>
        ),
    },
  ];

  return (
    <>
      <PageHeader
        title="Online payments"
        description="bKash and Nagad top-ups from the website. Pending ones are checked with the provider every minute and expire after 2 hours."
      />

      <Space style={{ marginBottom: 16 }}>
        <Select<OnlineTopUpStatus>
          style={{ width: 160 }}
          placeholder="Any status"
          allowClear
          value={status}
          onChange={setStatus}
          options={(["Pending", "Completed", "Cancelled", "Failed"] as const).map((s) => ({ value: s, label: s }))}
        />
      </Space>

      {topUps.error && <Alert type="error" title={getErrorMessage(topUps.error)} style={{ marginBottom: 16 }} />}

      <Card>
        <Table<AdminOnlineTopUp>
          rowKey={(row) => row.topUp.id}
          loading={topUps.isLoading}
          dataSource={topUps.data ?? []}
          columns={columns}
          pagination={{ pageSize: 50 }}
          scroll={{ x: 1000 }}
        />
      </Card>
    </>
  );
}
