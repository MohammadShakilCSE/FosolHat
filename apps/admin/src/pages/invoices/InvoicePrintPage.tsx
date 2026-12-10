import { PrinterOutlined } from "@ant-design/icons";
import { Alert, Button, Spin } from "antd";
import { useParams } from "react-router";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDate, formatTaka } from "../../common/format";
import { colors, fonts } from "../../theme";
import { journalTypeLabels } from "../wallets/walletLabels";
import "./invoicePrint.css";

/**
 * A credit buyer's weekly invoice on a plain A4 page, to print or save as PDF (the browser's print dialog).
 * Opened in a new tab from the invoice drawer; it has no menu so only the invoice is printed.
 */
export function InvoicePrintPage() {
  const { invoiceId = "" } = useParams();
  const detail = api.useQuery("get", "/admin/invoices/{invoiceId}", { params: { path: { invoiceId } } });

  if (detail.isLoading) {
    return <Spin style={{ display: "block", margin: 64 }} />;
  }
  if (detail.error || detail.data === undefined) {
    return <Alert type="error" title={getErrorMessage(detail.error)} style={{ margin: 32 }} />;
  }

  const { invoice } = detail.data;
  const isPaid = invoice.status === "Paid";

  return (
    <div className="invoice-print">
      <div className="invoice-print__toolbar">
        <Button type="primary" icon={<PrinterOutlined />} onClick={() => window.print()}>
          Print or save as PDF
        </Button>
      </div>

      <article className="invoice-print__page">
        <header className="invoice-print__header">
          <div>
            <div style={{ fontFamily: fonts.display, fontSize: 26, fontWeight: 700 }}>
              <span style={{ color: colors.primaryDark }}>Fosol</span> <span style={{ color: colors.accentDark }}>Hat</span>
            </div>
            <div className="invoice-print__muted">Fresh produce from Bangladeshi farms</div>
          </div>
          <div style={{ textAlign: "right" }}>
            <div style={{ fontSize: 22, fontWeight: 700 }}>Invoice</div>
            <div>{invoice.number}</div>
            <div className="invoice-print__muted">
              {isPaid ? "Paid" : invoice.isOverdue ? "Overdue" : "Open"}
            </div>
          </div>
        </header>

        <section className="invoice-print__parties">
          <div>
            <div className="invoice-print__label">Bill to</div>
            <div style={{ fontWeight: 700 }}>{detail.data.organizationName ?? "Unknown buyer"}</div>
            {detail.data.deliveryAddress && <div>{detail.data.deliveryAddress}</div>}
            {detail.data.area && <div>{detail.data.area}</div>}
            {detail.data.contactPhone && <div>{detail.data.contactPhone}</div>}
          </div>
          <dl className="invoice-print__facts">
            <dt>Week</dt>
            <dd>
              {formatDate(invoice.periodStart)} – {formatDate(invoice.periodEnd)}
            </dd>
            <dt>Issued</dt>
            <dd>{formatDate(invoice.issuedAt)}</dd>
            <dt>Due</dt>
            <dd>{formatDate(invoice.dueDate)}</dd>
          </dl>
        </section>

        <table className="invoice-print__lines">
          <thead>
            <tr>
              <th>Date</th>
              <th>Description</th>
              <th style={{ textAlign: "right" }}>Amount</th>
            </tr>
          </thead>
          <tbody>
            {invoice.lines.map((line) => (
              <tr key={line.journalId}>
                <td>{formatDate(line.date)}</td>
                <td>
                  {line.description}
                  <span className="invoice-print__muted"> · {journalTypeLabels[line.type]}</span>
                </td>
                <td style={{ textAlign: "right" }}>{formatTaka(line.amount)}</td>
              </tr>
            ))}
            {invoice.lines.length === 0 && (
              <tr>
                <td colSpan={3} className="invoice-print__muted">
                  No wallet movements that week.
                </td>
              </tr>
            )}
          </tbody>
        </table>

        <dl className="invoice-print__totals">
          <dt>Opening balance</dt>
          <dd>{formatTaka(invoice.openingBalance)}</dd>
          <dt>Charges</dt>
          <dd>{formatTaka(invoice.charges)}</dd>
          <dt>Payments and credits</dt>
          <dd>{formatTaka(invoice.paymentsAndCredits)}</dd>
          <dt>Closing balance</dt>
          <dd>{formatTaka(invoice.closingBalance)}</dd>
          <dt className="invoice-print__due">Amount due</dt>
          <dd className="invoice-print__due">{formatTaka(invoice.amountDue)}</dd>
        </dl>

        <footer className="invoice-print__footer">
          {isPaid
            ? `Paid on ${formatDate(invoice.paidAt ?? invoice.issuedAt)}. Thank you.`
            : `Please pay by ${formatDate(invoice.dueDate)}: add money to your wallet on the Fosol Hat website (bKash or Nagad), or pay our team.`}
        </footer>
      </article>
    </div>
  );
}
