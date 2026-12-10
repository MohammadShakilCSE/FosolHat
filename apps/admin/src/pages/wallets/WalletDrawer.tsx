import type { Schema } from "@fosolhat/api-client";
import { Alert, Button, Col, Drawer, Row, Space, Statistic, Table, Tag, Typography, type TableColumnsType } from "antd";
import { useState } from "react";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime, formatTaka } from "../../common/format";
import { AdjustWalletModal } from "./AdjustWalletModal";
import { CreditTermsModal } from "./CreditTermsModal";
import { TopUpModal } from "./TopUpModal";
import { balanceColor, journalTypeColors, journalTypeLabels } from "./walletLabels";

type WalletEntry = Schema<"WalletEntryDto">;

interface Props {
  organizationId: string;
  onClose: () => void;
}

/** One buyer's wallet: the balance, how they pay and the latest movements, with buttons to record a top-up, adjust it or change the credit terms. */
export function WalletDrawer({ organizationId, onClose }: Props) {
  const [action, setAction] = useState<"top-up" | "adjust" | "terms" | null>(null);
  const wallet = api.useQuery("get", "/admin/wallets/{organizationId}", { params: { path: { organizationId } } });

  const columns: TableColumnsType<WalletEntry> = [
    { title: "When", render: (_, row) => formatDateTime(row.createdAt) },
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

  const data = wallet.data;

  return (
    <Drawer
      open
      size="large"
      title={data?.organizationName ?? "Wallet"}
      onClose={onClose}
      extra={
        <Space>
          <Button onClick={() => setAction("terms")} disabled={data === undefined}>
            Credit terms
          </Button>
          <Button onClick={() => setAction("adjust")}>Adjust</Button>
          <Button type="primary" onClick={() => setAction("top-up")}>
            Record top-up
          </Button>
        </Space>
      }
    >
      {wallet.error && <Alert type="error" title={getErrorMessage(wallet.error)} style={{ marginBottom: 16 }} />}

      <Row gutter={24} style={{ marginBottom: 24 }}>
        <Col span={8}>
          <Statistic
            title="Balance"
            loading={wallet.isLoading}
            value={data === undefined ? 0 : formatTaka(data.balance)}
            styles={{ content: { color: balanceColor(data?.balance ?? 0) } }}
          />
        </Col>
        <Col span={8}>
          <Statistic
            title="Pays"
            loading={wallet.isLoading}
            value={
              data?.terms.terms === "Credit" ? `Credit, ${data.terms.paymentDays} days` : "Prepaid"
            }
          />
          {data?.terms.hasOverdueInvoice && <Tag color="red">Invoice overdue</Tag>}
        </Col>
        {data?.terms.terms === "Credit" && (
          <Col span={8}>
            <Statistic
              title={`Available of ${formatTaka(data.terms.creditLimit)}`}
              value={formatTaka(data.terms.availableCredit ?? 0)}
            />
          </Col>
        )}
      </Row>

      <Table<WalletEntry>
        rowKey="journalId"
        size="small"
        loading={wallet.isLoading}
        columns={columns}
        dataSource={data?.entries ?? []}
        pagination={{ pageSize: 20, hideOnSinglePage: true }}
        locale={{ emptyText: "No movements yet." }}
      />

      {action === "top-up" && (
        <TopUpModal
          organizationId={organizationId}
          organizationName={data?.organizationName}
          onClose={() => setAction(null)}
        />
      )}
      {action === "terms" && data !== undefined && (
        <CreditTermsModal
          organizationId={organizationId}
          organizationName={data.organizationName}
          current={data.terms}
          onClose={() => setAction(null)}
        />
      )}
      {action === "adjust" && (
        <AdjustWalletModal
          organizationId={organizationId}
          organizationName={data?.organizationName ?? null}
          onClose={() => setAction(null)}
        />
      )}
    </Drawer>
  );
}
