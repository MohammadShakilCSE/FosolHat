import type { Schema } from "@fosolhat/api-client";
import { Alert, Input, Space, Table, Tag } from "antd";
import { useState } from "react";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime } from "../../common/format";
import { PageHeader } from "../../layout/PageHeader";
import { OrganizationDrawer } from "./OrganizationDrawer";

type OrganizationSummary = Schema<"OrganizationSummaryDto">;

/**
 * Buyer businesses and households. Buyers create them on the website; ops open one to see its members,
 * correct its details, or move it to HubLocal prices.
 */
export function OrganizationsPage() {
  const organizations = api.useQuery("get", "/admin/organizations");
  const [search, setSearch] = useState("");
  const [openId, setOpenId] = useState<string | null>(null);

  // Searched here, not in the API: there are at most a few hundred organizations.
  const searchText = search.trim().toLowerCase();
  const shown = (organizations.data ?? []).filter(
    (o) => searchText === "" || o.name.toLowerCase().includes(searchText) || o.area.toLowerCase().includes(searchText),
  );

  return (
    <>
      <PageHeader
        title="Organizations"
        description="Buyer businesses and households. Buyers set them up on the website; open one to change its market."
      />

      <Space style={{ marginBottom: 16 }}>
        <Input.Search placeholder="Search name or area" allowClear style={{ width: 300 }} onChange={(e) => setSearch(e.target.value)} />
      </Space>

      {organizations.error && <Alert type="error" title={getErrorMessage(organizations.error)} style={{ marginBottom: 16 }} />}

      <Table<OrganizationSummary>
        rowKey="id"
        loading={organizations.isLoading}
        dataSource={shown}
        pagination={{ pageSize: 50, hideOnSinglePage: true }}
        onRow={(organization) => ({ onClick: () => setOpenId(organization.id), style: { cursor: "pointer" } })}
        locale={{ emptyText: "No organizations yet." }}
        columns={[
          { title: "Name", dataIndex: "name", render: (name: string) => <strong>{name}</strong> },
          { title: "Type", dataIndex: "type" },
          { title: "Area", dataIndex: "area" },
          {
            title: "Market",
            dataIndex: "market",
            render: (market: OrganizationSummary["market"]) => (
              <Tag color={market === "Dhaka" ? "green" : "gold"}>{market}</Tag>
            ),
          },
          { title: "Members", dataIndex: "memberCount", align: "right" },
          { title: "Created", render: (_, organization) => formatDateTime(organization.createdAt) },
        ]}
      />

      {openId !== null && <OrganizationDrawer organizationId={openId} onClose={() => setOpenId(null)} />}
    </>
  );
}
