import { PlusOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, Button, Card, Input, Table, Typography, type TableColumnsType } from "antd";
import { useState } from "react";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatTaka } from "../../common/format";
import { PageHeader } from "../../layout/PageHeader";
import { TopUpModal } from "./TopUpModal";
import { WalletDrawer } from "./WalletDrawer";
import { balanceColor } from "./walletLabels";

type WalletSummary = Schema<"WalletSummaryDto">;

/**
 * Every buyer wallet that has money movements, lowest balance first (the buyers who owe us the most are on top).
 * Delivered orders are charged automatically; top-ups and adjustments are recorded here.
 */
export function WalletsPage() {
  const [openWalletId, setOpenWalletId] = useState<string | null>(null);
  const [recordingTopUp, setRecordingTopUp] = useState(false);
  const [search, setSearch] = useState("");

  const wallets = api.useQuery("get", "/admin/wallets");

  const columns: TableColumnsType<WalletSummary> = [
    {
      title: "Buyer",
      render: (_, row) => (
        <div>
          <div style={{ fontWeight: 600 }}>{row.organizationName ?? "Unknown buyer"}</div>
          <Typography.Text type="secondary">{row.area}</Typography.Text>
        </div>
      ),
    },
    {
      title: "Balance",
      align: "right",
      render: (_, row) => (
        <Typography.Text strong style={{ color: balanceColor(row.balance) }}>
          {formatTaka(row.balance)}
        </Typography.Text>
      ),
    },
  ];

  const searchText = search.trim().toLowerCase();
  const list = (wallets.data ?? []).filter(
    (wallet) => searchText === "" || (wallet.organizationName ?? "").toLowerCase().includes(searchText),
  );
  const owedTotal = list.filter((w) => w.balance < 0).reduce((sum, w) => sum - w.balance, 0);

  return (
    <>
      <PageHeader
        title="Wallets"
        description="What each buyer has paid and been charged. Negative = the buyer owes us."
        extra={
          <Button type="primary" icon={<PlusOutlined />} onClick={() => setRecordingTopUp(true)}>
            Record top-up
          </Button>
        }
      />

      {wallets.error && <Alert type="error" title={getErrorMessage(wallets.error)} style={{ marginBottom: 16 }} />}

      <Card
        title={
          <Input.Search
            allowClear
            placeholder="Search buyer"
            style={{ maxWidth: 280 }}
            value={search}
            onChange={(event) => setSearch(event.target.value)}
          />
        }
        extra={<Typography.Text type="secondary">Owed to us: {formatTaka(owedTotal)}</Typography.Text>}
      >
        <Table<WalletSummary>
          rowKey="organizationId"
          loading={wallets.isLoading}
          columns={columns}
          dataSource={list}
          onRow={(row) => ({ onClick: () => setOpenWalletId(row.organizationId), style: { cursor: "pointer" } })}
          pagination={{ pageSize: 50, hideOnSinglePage: true }}
          locale={{ emptyText: "No wallet movements yet. Record a top-up, or wait for the first delivery." }}
        />
      </Card>

      {openWalletId !== null && <WalletDrawer organizationId={openWalletId} onClose={() => setOpenWalletId(null)} />}
      {recordingTopUp && <TopUpModal onClose={() => setRecordingTopUp(false)} />}
    </>
  );
}
