import { PlusOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, Button, Table, Tag } from "antd";
import { useState } from "react";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { PageHeader } from "../../layout/PageHeader";
import { HubDrawer } from "./HubDrawer";
import { HubFormModal } from "./HubFormModal";

type Hub = Schema<"HubDto">;

/** Village hubs, where farmers bring their harvest. Open one to see its agents, or close it. */
export function HubsPage() {
  const hubs = api.useQuery("get", "/admin/hubs");
  const [creating, setCreating] = useState(false);
  const [openId, setOpenId] = useState<string | null>(null);

  return (
    <>
      <PageHeader
        title="Hubs"
        description="Village collection points. Farmers bring their harvest here; hub agents look after them."
        extra={
          <Button type="primary" icon={<PlusOutlined />} onClick={() => setCreating(true)}>
            New hub
          </Button>
        }
      />

      {hubs.error && <Alert type="error" title={getErrorMessage(hubs.error)} style={{ marginBottom: 16 }} />}

      <Table<Hub>
        rowKey="id"
        loading={hubs.isLoading}
        dataSource={hubs.data}
        pagination={false}
        onRow={(hub) => ({ onClick: () => setOpenId(hub.id), style: { cursor: "pointer" } })}
        locale={{ emptyText: "No hubs yet." }}
        columns={[
          { title: "Name", dataIndex: "name", render: (name: string) => <strong>{name}</strong> },
          { title: "Area", dataIndex: "area" },
          { title: "Active farmers", dataIndex: "farmerCount", align: "right" },
          { title: "Agents", align: "right", render: (_, hub) => hub.agents.length },
          {
            title: "Status",
            render: (_, hub) => (hub.isActive ? <Tag color="green">Open</Tag> : <Tag>Closed</Tag>),
          },
        ]}
      />

      {creating && <HubFormModal hub={null} onClose={() => setCreating(false)} />}
      {openId !== null && <HubDrawer hubId={openId} onClose={() => setOpenId(null)} />}
    </>
  );
}
