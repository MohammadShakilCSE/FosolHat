import type { Schema } from "@fosolhat/api-client";
import { Alert, Card, Col, Row, Statistic, Table, Tag, Typography, type TableColumnsType } from "antd";
import { useState } from "react";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDate, formatTaka } from "../../common/format";
import { PageHeader } from "../../layout/PageHeader";
import { WalletDrawer } from "../wallets/WalletDrawer";

type AgedDebtRow = Schema<"AgedDebtRowDto">;
type AgedDebtAmounts = Schema<"AgedDebtAmountsDto">;

// The four age groups, in the order they are shown. Older debt is the bigger worry, so it gets the stronger colour.
const ageGroups: { key: keyof Omit<AgedDebtAmounts, "total">; title: string; color?: string }[] = [
  { key: "days0To7", title: "0–7 days" },
  { key: "days8To30", title: "8–30 days" },
  { key: "days31To60", title: "31–60 days", color: "#b7791f" },
  { key: "over60Days", title: "Over 60 days", color: "#c0392b" },
];

/**
 * Who owes money, and how long ago it was charged. Payments pay off the oldest charges first, so a buyer's debt is
 * made of their newest charges. Click a row to open the wallet (record a payment, see the history).
 */
export function AgedDebtPage() {
  const report = api.useQuery("get", "/admin/aged-debt");
  const [openWalletId, setOpenWalletId] = useState<string | null>(null);

  const columns: TableColumnsType<AgedDebtRow> = [
    {
      title: "Buyer",
      render: (_, row) => (
        <>
          <strong>{row.organizationName ?? "Unknown"}</strong>
          {row.contactPhone && (
            <div>
              <Typography.Text type="secondary">{row.contactPhone}</Typography.Text>
            </div>
          )}
        </>
      ),
    },
    {
      title: "Terms",
      render: (_, row) =>
        row.terms === "Credit" ? (
          <Tag color="blue">Credit · limit {formatTaka(row.creditLimit)}</Tag>
        ) : (
          <Tag>Prepaid</Tag>
        ),
    },
    ...ageGroups.map((group) => ({
      title: group.title,
      align: "right" as const,
      render: (_: unknown, row: AgedDebtRow) => {
        const amount = row.amounts[group.key];
        if (amount === 0) {
          return <Typography.Text type="secondary">–</Typography.Text>;
        }
        return <span style={{ color: group.color }}>{formatTaka(amount)}</span>;
      },
    })),
    {
      title: "Owed",
      align: "right",
      render: (_, row) => <strong>{formatTaka(row.amounts.total)}</strong>,
    },
    {
      title: "Invoices",
      render: (_, row) => {
        if (row.openInvoices === 0) {
          return <Typography.Text type="secondary">None open</Typography.Text>;
        }
        return (
          <>
            {row.openInvoices} open
            {row.oldestDueDate !== null && (
              <div>
                {row.isOverdue ? <Tag color="red">Overdue</Tag> : "Due"} {formatDate(row.oldestDueDate)}
              </div>
            )}
          </>
        );
      },
    },
  ];

  return (
    <>
      <PageHeader
        title="Aged debt"
        description="Every buyer whose wallet is below zero, by how long ago the money was charged. Click a buyer to open their wallet."
      />

      {report.error && <Alert type="error" title={getErrorMessage(report.error)} style={{ marginBottom: 16 }} />}

      <Row gutter={[16, 16]} style={{ marginBottom: 16 }}>
        <Col xs={12} md={8} lg={4}>
          <Card size="small">
            <Statistic title="Owed in total" value={formatTaka(report.data?.totals.total ?? 0)} loading={report.isLoading} />
          </Card>
        </Col>
        {ageGroups.map((group) => (
          <Col key={group.key} xs={12} md={8} lg={5}>
            <Card size="small">
              <Statistic
                title={group.title}
                value={formatTaka(report.data?.totals[group.key] ?? 0)}
                styles={{ content: { color: group.color } }}
                loading={report.isLoading}
              />
            </Card>
          </Col>
        ))}
      </Row>

      <Table<AgedDebtRow>
        rowKey="organizationId"
        loading={report.isLoading}
        dataSource={report.data?.buyers}
        columns={columns}
        pagination={{ pageSize: 50, hideOnSinglePage: true }}
        locale={{ emptyText: "Nobody owes money." }}
        onRow={(row) => ({ onClick: () => setOpenWalletId(row.organizationId), style: { cursor: "pointer" } })}
      />

      {report.data && (
        <Typography.Paragraph type="secondary" style={{ marginTop: 12 }}>
          Ages counted up to {formatDate(report.data.asOf)} (Bangladesh time).
        </Typography.Paragraph>
      )}

      {openWalletId !== null && <WalletDrawer organizationId={openWalletId} onClose={() => setOpenWalletId(null)} />}
    </>
  );
}
