import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Card, Checkbox, Select, Space, Table, Typography, type TableColumnsType } from "antd";
import { useState } from "react";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDate, formatTaka } from "../../common/format";
import { PageHeader } from "../../layout/PageHeader";
import { InvoiceDrawer } from "./InvoiceDrawer";
import { InvoiceStatusTag } from "./InvoiceStatusTag";

type AdminInvoice = Schema<"AdminInvoiceDto">;
type InvoiceStatus = Schema<"InvoiceStatus">;

/**
 * Weekly invoices of buyers on credit. They are issued by themselves every Monday for the week before and marked paid
 * when enough money comes into the wallet. Use the overdue filter to see who to call.
 */
export function InvoicesPage() {
  const { message } = App.useApp();
  const [status, setStatus] = useState<InvoiceStatus | undefined>(undefined);
  const [overdueOnly, setOverdueOnly] = useState(false);
  const [openInvoiceId, setOpenInvoiceId] = useState<string | null>(null);
  const invoices = api.useQuery("get", "/admin/invoices", { params: { query: { status, overdueOnly } } });
  const issue = api.useMutation("post", "/admin/invoices/issue");

  async function issueNow() {
    try {
      const result = await issue.mutateAsync({});
      message.success(
        result.issued === 0
          ? "No new invoices: they were already issued for that week."
          : `${result.issued} invoice(s) issued for the week of ${formatDate(result.periodStart)}`,
      );
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/invoices"] });
  }

  const columns: TableColumnsType<AdminInvoice> = [
    { title: "Number", width: 190, render: (_, row) => row.invoice.number },
    { title: "Buyer", render: (_, row) => row.organizationName ?? <Typography.Text type="secondary">Unknown</Typography.Text> },
    {
      title: "Week",
      width: 230,
      render: (_, row) => `${formatDate(row.invoice.periodStart)} – ${formatDate(row.invoice.periodEnd)}`,
    },
    { title: "Amount due", width: 130, align: "right", render: (_, row) => formatTaka(row.invoice.amountDue) },
    { title: "Due", width: 140, render: (_, row) => formatDate(row.invoice.dueDate) },
    { title: "Status", width: 110, render: (_, row) => <InvoiceStatusTag invoice={row.invoice} /> },
  ];

  return (
    <>
      <PageHeader
        title="Invoices"
        description="Weekly invoices for buyers on credit, issued every Monday for the week before. They are marked paid when the buyer has paid in enough."
        extra={
          <Button onClick={issueNow} loading={issue.isPending}>
            Issue last week's invoices
          </Button>
        }
      />

      <Space style={{ marginBottom: 16 }}>
        <Select<InvoiceStatus>
          style={{ width: 160 }}
          placeholder="Any status"
          allowClear
          value={status}
          onChange={setStatus}
          options={[
            { value: "Open", label: "Open" },
            { value: "Paid", label: "Paid" },
          ]}
        />
        <Checkbox checked={overdueOnly} onChange={(event) => setOverdueOnly(event.target.checked)}>
          Overdue only
        </Checkbox>
      </Space>

      {invoices.error && <Alert type="error" title={getErrorMessage(invoices.error)} style={{ marginBottom: 16 }} />}

      <Card>
        <Table<AdminInvoice>
          rowKey={(row) => row.invoice.id}
          loading={invoices.isLoading}
          dataSource={invoices.data ?? []}
          columns={columns}
          pagination={{ pageSize: 50 }}
          scroll={{ x: 900 }}
          onRow={(row) => ({ onClick: () => setOpenInvoiceId(row.invoice.id), style: { cursor: "pointer" } })}
        />
      </Card>

      {openInvoiceId !== null && <InvoiceDrawer invoiceId={openInvoiceId} onClose={() => setOpenInvoiceId(null)} />}
    </>
  );
}
