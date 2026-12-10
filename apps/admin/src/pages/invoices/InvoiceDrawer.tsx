import type { Schema } from "@fosolhat/api-client";
import { PrinterOutlined } from "@ant-design/icons";
import { Alert, Button, Descriptions, Drawer, Table, Tag, Typography, type TableColumnsType } from "antd";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDate, formatDateTime, formatTaka } from "../../common/format";
import { balanceColor, journalTypeColors, journalTypeLabels } from "../wallets/walletLabels";
import { InvoiceStatusTag } from "./InvoiceStatusTag";

type InvoiceLine = Schema<"InvoiceLineDto">;

interface Props {
  invoiceId: string;
  onClose: () => void;
}

/** One invoice: the totals and every wallet movement of that week. */
export function InvoiceDrawer({ invoiceId, onClose }: Props) {
  const detail = api.useQuery("get", "/admin/invoices/{invoiceId}", { params: { path: { invoiceId } } });
  const invoice = detail.data?.invoice;

  const columns: TableColumnsType<InvoiceLine> = [
    { title: "Date", width: 140, render: (_, row) => formatDate(row.date) },
    { title: "Type", render: (_, row) => <Tag color={journalTypeColors[row.type]}>{journalTypeLabels[row.type]}</Tag> },
    { title: "Description", dataIndex: "description" },
    {
      title: "Amount",
      align: "right",
      render: (_, row) => (
        <Typography.Text style={{ color: balanceColor(row.amount) }}>
          {row.amount > 0 ? "+" : ""}
          {formatTaka(row.amount)}
        </Typography.Text>
      ),
    },
  ];

  return (
    <Drawer
      open
      size="large"
      title={invoice?.number ?? "Invoice"}
      onClose={onClose}
      loading={detail.isLoading}
      extra={
        // A new tab, so ops keep this list open while printing.
        <Button icon={<PrinterOutlined />} href={`/print/invoices/${invoiceId}`} target="_blank">
          Print
        </Button>
      }
    >
      {detail.error && <Alert type="error" title={getErrorMessage(detail.error)} style={{ marginBottom: 16 }} />}

      {invoice !== undefined && (
        <>
          <Descriptions column={2} size="small" bordered style={{ marginBottom: 24 }}>
            <Descriptions.Item label="Buyer" span={2}>
              {detail.data?.organizationName ?? "Unknown"}
            </Descriptions.Item>
            <Descriptions.Item label="Week">
              {formatDate(invoice.periodStart)} – {formatDate(invoice.periodEnd)}
            </Descriptions.Item>
            <Descriptions.Item label="Status">
              <InvoiceStatusTag invoice={invoice} />
            </Descriptions.Item>
            <Descriptions.Item label="Issued">{formatDateTime(invoice.issuedAt)}</Descriptions.Item>
            <Descriptions.Item label="Due">{formatDate(invoice.dueDate)}</Descriptions.Item>
            <Descriptions.Item label="Opening balance">{formatTaka(invoice.openingBalance)}</Descriptions.Item>
            <Descriptions.Item label="Charges">{formatTaka(invoice.charges)}</Descriptions.Item>
            <Descriptions.Item label="Payments and credits">{formatTaka(invoice.paymentsAndCredits)}</Descriptions.Item>
            <Descriptions.Item label="Closing balance">{formatTaka(invoice.closingBalance)}</Descriptions.Item>
            <Descriptions.Item label="Amount due">
              <strong>{formatTaka(invoice.amountDue)}</strong>
            </Descriptions.Item>
            <Descriptions.Item label="Paid">{formatDateTime(invoice.paidAt)}</Descriptions.Item>
          </Descriptions>

          <Table<InvoiceLine>
            rowKey="journalId"
            size="small"
            columns={columns}
            dataSource={invoice.lines}
            pagination={false}
            locale={{ emptyText: "No wallet movements that week." }}
          />
        </>
      )}
    </Drawer>
  );
}
