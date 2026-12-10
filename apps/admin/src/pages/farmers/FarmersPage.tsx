import { PlusOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Input, Select, Space, Switch, Table, Tag, Typography } from "antd";
import { useState } from "react";
import { useSearchParams } from "react-router";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { FarmerCropsModal } from "../../common/FarmerCropsModal";
import { formatDateTime } from "../../common/format";
import { PageHeader } from "../../layout/PageHeader";
import { FarmerFormModal } from "./FarmerFormModal";

type Farmer = Schema<"FarmerDto">;

/**
 * The farmers of every hub. Hub agents register most of them in the field app; ops can add and correct them here.
 * The hub filter is in the address (?hubId=…), so a hub's "See farmers" link opens this page filtered.
 */
export function FarmersPage() {
  const { message } = App.useApp();
  const [searchParams, setSearchParams] = useSearchParams();
  const hubId = searchParams.get("hubId") ?? undefined;
  const [search, setSearch] = useState("");
  const [includeInactive, setIncludeInactive] = useState(false);
  // undefined = no form open; null = registering a new farmer.
  const [editing, setEditing] = useState<Farmer | null | undefined>(undefined);
  const [cropsOf, setCropsOf] = useState<Farmer | null>(null);

  const hubs = api.useQuery("get", "/admin/hubs");
  const farmers = api.useQuery("get", "/admin/farmers", {
    params: { query: { hubId, search: search.trim() === "" ? undefined : search.trim(), includeInactive } },
  });
  const activate = api.useMutation("post", "/admin/farmers/{farmerId}/activate");
  const deactivate = api.useMutation("post", "/admin/farmers/{farmerId}/deactivate");

  function chooseHub(value: string | undefined) {
    setSearchParams(value === undefined ? {} : { hubId: value });
  }

  async function setActive(farmer: Farmer, active: boolean) {
    const request = { params: { path: { farmerId: farmer.id } } };
    try {
      if (active) {
        await activate.mutateAsync(request);
      } else {
        await deactivate.mutateAsync(request);
      }
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/farmers"] });
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/hubs"] });
  }

  return (
    <>
      <PageHeader
        title="Farmers"
        description="Who supplies each hub. Farmers don't log in: they get SMS, and agents keep their records."
        extra={
          <Button type="primary" icon={<PlusOutlined />} onClick={() => setEditing(null)}>
            Register farmer
          </Button>
        }
      />

      <Space style={{ marginBottom: 16 }} wrap>
        <Select
          placeholder="All hubs"
          allowClear
          style={{ width: 220 }}
          value={hubId}
          onChange={chooseHub}
          options={hubs.data?.map((hub) => ({ value: hub.id, label: hub.name }))}
        />
        <Input.Search
          placeholder="Name, village or phone"
          allowClear
          style={{ width: 260 }}
          onSearch={setSearch}
          onChange={(e) => {
            if (e.target.value === "") {
              setSearch("");
            }
          }}
        />
        <Space>
          <Switch checked={includeInactive} onChange={setIncludeInactive} />
          Show inactive
        </Space>
      </Space>

      {farmers.error && <Alert type="error" title={getErrorMessage(farmers.error)} style={{ marginBottom: 16 }} />}

      <Table<Farmer>
        rowKey="id"
        loading={farmers.isLoading}
        dataSource={farmers.data}
        pagination={{ pageSize: 50, hideOnSinglePage: true }}
        locale={{ emptyText: "No farmers found." }}
        columns={[
          { title: "Name", dataIndex: "name", render: (name: string) => <strong>{name}</strong> },
          { title: "Hub", render: (_, farmer) => farmer.hubName ?? "" },
          { title: "Village", dataIndex: "village" },
          { title: "Phone", dataIndex: "phoneNumber" },
          { title: "bKash", render: (_, farmer) => farmer.bkashNumber ?? <Tag>Cash</Tag> },
          {
            title: "Crops",
            render: (_, farmer) =>
              farmer.crops.length === 0 ? (
                <Typography.Text type="secondary">None yet</Typography.Text>
              ) : (
                farmer.crops.map((crop) => crop.productNameEn).join(", ")
              ),
          },
          {
            title: "Status",
            render: (_, farmer) => (farmer.isActive ? <Tag color="green">Active</Tag> : <Tag>Inactive</Tag>),
          },
          { title: "Registered", render: (_, farmer) => formatDateTime(farmer.createdAt) },
          {
            title: "",
            width: 260,
            render: (_, farmer) => (
              <Space>
                <Button size="small" onClick={() => setEditing(farmer)}>
                  Edit
                </Button>
                <Button size="small" onClick={() => setCropsOf(farmer)}>
                  Crops
                </Button>
                <Button size="small" onClick={() => setActive(farmer, !farmer.isActive)}>
                  {farmer.isActive ? "Deactivate" : "Activate"}
                </Button>
              </Space>
            ),
          },
        ]}
      />

      {editing !== undefined && (
        <FarmerFormModal farmer={editing} hubs={hubs.data ?? []} defaultHubId={hubId} onClose={() => setEditing(undefined)} />
      )}

      {cropsOf !== null && <FarmerCropsModal farmer={cropsOf} source="admin" onClose={() => setCropsOf(null)} />}
    </>
  );
}
