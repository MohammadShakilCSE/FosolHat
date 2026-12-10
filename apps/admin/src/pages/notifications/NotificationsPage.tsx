import { RedoOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Card, Select, Space, Table, Tag, Tooltip, Typography, type TableColumnsType } from "antd";
import { useState } from "react";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime } from "../../common/format";
import { PageHeader } from "../../layout/PageHeader";

type Notification = Schema<"NotificationDto">;
type NotificationStatus = Schema<"NotificationStatus">;
type NotificationTemplate = Schema<"NotificationTemplate">;

const templateLabels: Record<NotificationTemplate, string> = {
  TruckLeft: "Truck left the hub",
  DeliveryOnTheWay: "Delivery on the way",
  DeliveryCompleted: "Delivered",
  FarmerAllocation: "Farmer allocation",
  ComplaintResolved: "Complaint resolved",
  OrderOnHold: "Order on hold",
  InvoiceIssued: "Invoice issued",
  InvoiceDueTomorrow: "Invoice due tomorrow",
  InvoiceOverdue: "Invoice overdue",
  CutoffReminder: "Cut-off reminder",
  OrderConfirmed: "Order confirmed",
  PaymentReceived: "Payment received",
  HoldEnding: "Hold ending",
};

const statusColors: Record<NotificationStatus, string> = {
  Pending: "gold",
  Sent: "green",
  Failed: "red",
};

/**
 * The SMS outbox: every message to buyers and farmers. Messages are sent by a background job every minute and
 * retried after a failure; after 5 failures they stop, and can be sent again from here.
 */
export function NotificationsPage() {
  const { message } = App.useApp();
  const [status, setStatus] = useState<NotificationStatus | undefined>(undefined);
  const [template, setTemplate] = useState<NotificationTemplate | undefined>(undefined);

  const notifications = api.useQuery("get", "/admin/notifications", { params: { query: { status, template } } });
  const retry = api.useMutation("post", "/admin/notifications/{notificationId}/retry");

  async function sendAgain(notification: Notification) {
    try {
      await retry.mutateAsync({ params: { path: { notificationId: notification.id } } });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }
    message.success("It will be sent within a minute");
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/notifications"] });
  }

  const columns: TableColumnsType<Notification> = [
    { title: "Queued", width: 170, render: (_, row) => formatDateTime(row.createdAt) },
    { title: "Kind", width: 170, render: (_, row) => templateLabels[row.template] },
    { title: "To", width: 150, dataIndex: "recipientPhone" },
    { title: "Message", dataIndex: "text" },
    {
      title: "Status",
      width: 200,
      render: (_, row) => (
        <div>
          <Tag color={statusColors[row.status]}>{row.status}</Tag>
          {row.status === "Sent" && row.sentAt !== null && (
            <Typography.Text type="secondary">{formatDateTime(row.sentAt)}</Typography.Text>
          )}
          {row.lastError !== null && (
            <Tooltip title={row.lastError}>
              <Typography.Text type="danger" style={{ display: "block" }}>
                {row.attempts} failed {row.attempts === 1 ? "try" : "tries"}
              </Typography.Text>
            </Tooltip>
          )}
        </div>
      ),
    },
    {
      title: "",
      width: 120,
      align: "right",
      render: (_, row) =>
        row.status === "Failed" && (
          <Button icon={<RedoOutlined />} onClick={() => sendAgain(row)}>
            Send again
          </Button>
        ),
    },
  ];

  return (
    <>
      <PageHeader
        title="SMS messages"
        description="Delivery updates go to buyers automatically. Farmers get their weekly message from the Allocations page."
      />

      <Space style={{ marginBottom: 16 }} wrap>
        <Select<NotificationStatus>
          style={{ width: 160 }}
          placeholder="Any status"
          allowClear
          value={status}
          onChange={setStatus}
          options={(["Pending", "Sent", "Failed"] as const).map((s) => ({ value: s, label: s }))}
        />
        <Select<NotificationTemplate>
          style={{ width: 200 }}
          placeholder="Any kind"
          allowClear
          value={template}
          onChange={setTemplate}
          options={Object.entries(templateLabels).map(([value, label]) => ({ value: value as NotificationTemplate, label }))}
        />
      </Space>

      {notifications.error && (
        <Alert type="error" title={getErrorMessage(notifications.error)} style={{ marginBottom: 16 }} />
      )}

      <Card>
        <Table<Notification>
          rowKey="id"
          loading={notifications.isLoading}
          columns={columns}
          dataSource={notifications.data ?? []}
          pagination={{ pageSize: 50, hideOnSinglePage: true }}
          locale={{ emptyText: "No messages yet." }}
          scroll={{ x: true }}
        />
        <Typography.Paragraph type="secondary" style={{ marginTop: 16, marginBottom: 0 }}>
          No SMS gateway is connected yet: "Sent" messages are written to the API log instead.
        </Typography.Paragraph>
      </Card>
    </>
  );
}
