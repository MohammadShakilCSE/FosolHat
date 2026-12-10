import { PlusOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Space, Table, Tag, Typography } from "antd";
import { useState } from "react";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatTaka } from "../../common/format";
import { PageHeader } from "../../layout/PageHeader";
import { FarmBoxFormModal } from "./FarmBoxFormModal";
import { FarmBoxWeekModal } from "./FarmBoxWeekModal";

type FarmBox = Schema<"FarmBoxDto">;

/**
 * Farm boxes: a ready-made weekly selection buyers subscribe to instead of building an order themselves.
 * Ops set each week's contents and send them; subscribers then get a draft order they can still change.
 */
export function FarmBoxesPage() {
  const { message } = App.useApp();
  // undefined = no form open; null = creating a new box.
  const [editing, setEditing] = useState<FarmBox | null | undefined>(undefined);
  const [contentsOf, setContentsOf] = useState<FarmBox | null>(null);

  const farmBoxes = api.useQuery("get", "/admin/farm-boxes");
  const activate = api.useMutation("post", "/admin/farm-boxes/{farmBoxId}/activate");
  const deactivate = api.useMutation("post", "/admin/farm-boxes/{farmBoxId}/deactivate");

  async function setActive(farmBox: FarmBox, active: boolean) {
    const request = { params: { path: { farmBoxId: farmBox.id } } };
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
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/farm-boxes"] });
  }

  return (
    <>
      <PageHeader
        title="Farm boxes"
        description="Weekly boxes buyers subscribe to. Set each cycle's contents, then send them to create the subscribers' orders."
        extra={
          <Button type="primary" icon={<PlusOutlined />} onClick={() => setEditing(null)}>
            New farm box
          </Button>
        }
      />

      {farmBoxes.error && <Alert type="error" title={getErrorMessage(farmBoxes.error)} style={{ marginBottom: 16 }} />}

      <Table<FarmBox>
        rowKey="id"
        loading={farmBoxes.isLoading}
        dataSource={farmBoxes.data}
        pagination={false}
        locale={{ emptyText: "No farm boxes yet." }}
        columns={[
          {
            title: "Name",
            render: (_, farmBox) => (
              <>
                <strong>{farmBox.nameEn}</strong> · {farmBox.nameBn}
                {farmBox.descriptionEn !== null && (
                  <Typography.Paragraph type="secondary" style={{ marginBottom: 0 }}>
                    {farmBox.descriptionEn}
                  </Typography.Paragraph>
                )}
              </>
            ),
          },
          { title: "Approx. price", render: (_, farmBox) => `${formatTaka(farmBox.approxPrice)} / week` },
          { title: "Subscribers", dataIndex: "activeSubscribers" },
          {
            title: "Status",
            render: (_, farmBox) => (farmBox.isActive ? <Tag color="green">Active</Tag> : <Tag>Inactive</Tag>),
          },
          {
            title: "",
            width: 280,
            render: (_, farmBox) => (
              <Space>
                <Button size="small" type="primary" ghost onClick={() => setContentsOf(farmBox)}>
                  Contents
                </Button>
                <Button size="small" onClick={() => setEditing(farmBox)}>
                  Edit
                </Button>
                <Button size="small" onClick={() => setActive(farmBox, !farmBox.isActive)}>
                  {farmBox.isActive ? "Deactivate" : "Activate"}
                </Button>
              </Space>
            ),
          },
        ]}
      />

      {editing !== undefined && <FarmBoxFormModal farmBox={editing} onClose={() => setEditing(undefined)} />}
      {contentsOf !== null && <FarmBoxWeekModal farmBox={contentsOf} onClose={() => setContentsOf(null)} />}
    </>
  );
}
