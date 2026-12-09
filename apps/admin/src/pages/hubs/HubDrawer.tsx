import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Descriptions, Drawer, Form, Input, Popconfirm, Space, Spin, Table, Tag, Typography } from "antd";
import { useState } from "react";
import { Link } from "react-router";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime } from "../../common/format";
import { HubFormModal } from "./HubFormModal";

type HubAgent = Schema<"HubAgentDto">;

interface Props {
  hubId: string;
  onClose: () => void;
}

/** One hub: its details, open or closed, and the hub agents who work there. */
export function HubDrawer({ hubId, onClose }: Props) {
  const { message } = App.useApp();
  const [editing, setEditing] = useState(false);
  const [agentForm] = Form.useForm<{ phoneNumber: string }>();

  const hub = api.useQuery("get", "/admin/hubs/{hubId}", { params: { path: { hubId } } });
  const activate = api.useMutation("post", "/admin/hubs/{hubId}/activate");
  const deactivate = api.useMutation("post", "/admin/hubs/{hubId}/deactivate");
  const addAgent = api.useMutation("post", "/admin/hubs/{hubId}/agents");
  const removeAgent = api.useMutation("delete", "/admin/hubs/{hubId}/agents/{userId}");

  async function refresh() {
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/hubs"] });
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/hubs/{hubId}"] });
  }

  async function setOpen(open: boolean) {
    try {
      if (open) {
        await activate.mutateAsync({ params: { path: { hubId } } });
      } else {
        await deactivate.mutateAsync({ params: { path: { hubId } } });
      }
    } catch (error) {
      message.error(getErrorMessage(error));
    }
    await refresh();
  }

  async function add(values: { phoneNumber: string }) {
    try {
      await addAgent.mutateAsync({ params: { path: { hubId } }, body: values });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }
    message.success("Agent added");
    agentForm.resetFields();
    await refresh();
  }

  async function remove(agent: HubAgent) {
    try {
      await removeAgent.mutateAsync({ params: { path: { hubId, userId: agent.userId } } });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }
    await refresh();
  }

  const data = hub.data;

  return (
    <Drawer
      open
      size="large"
      title={data?.name ?? "Hub"}
      onClose={onClose}
      extra={
        data && (
          <Space>
            <Button onClick={() => setEditing(true)}>Edit details</Button>
            {data.isActive ? (
              <Popconfirm title="Close this hub?" description="No new farmers can be registered there." onConfirm={() => setOpen(false)}>
                <Button danger>Close hub</Button>
              </Popconfirm>
            ) : (
              <Button onClick={() => setOpen(true)}>Open hub</Button>
            )}
          </Space>
        )
      }
    >
      {hub.isLoading && <Spin />}
      {hub.error && <Alert type="error" title={getErrorMessage(hub.error)} />}

      {data && (
        <>
          <Descriptions column={1} bordered size="small" style={{ marginBottom: 24 }}>
            <Descriptions.Item label="Area">{data.area}</Descriptions.Item>
            <Descriptions.Item label="Status">
              {data.isActive ? <Tag color="green">Open</Tag> : <Tag>Closed</Tag>}
            </Descriptions.Item>
            <Descriptions.Item label="Active farmers">
              {data.farmerCount} <Link to={`/admin/farmers?hubId=${data.id}`}>See farmers</Link>
            </Descriptions.Item>
            <Descriptions.Item label="Created">{formatDateTime(data.createdAt)}</Descriptions.Item>
          </Descriptions>

          <Typography.Title level={5}>Hub agents</Typography.Title>
          <Typography.Paragraph type="secondary">
            Agents register farmers and log harvests in the field app. Before adding someone, they log in once and an admin
            gives them the Hub agent role on the Users page. An agent works at one hub.
          </Typography.Paragraph>

          <Form form={agentForm} layout="inline" onFinish={add} style={{ marginBottom: 16 }}>
            <Form.Item name="phoneNumber" rules={[{ required: true, message: "Enter the agent's mobile number" }]}>
              <Input placeholder="01712345678" style={{ width: 220 }} />
            </Form.Item>
            <Button type="primary" htmlType="submit" loading={addAgent.isPending}>
              Add agent
            </Button>
          </Form>

          <Table<HubAgent>
            rowKey="userId"
            size="small"
            pagination={false}
            dataSource={data.agents}
            locale={{ emptyText: "No agents yet." }}
            columns={[
              { title: "Phone", render: (_, agent) => agent.phoneNumber ?? "Account removed" },
              { title: "Added", render: (_, agent) => formatDateTime(agent.addedAt) },
              {
                title: "",
                width: 100,
                render: (_, agent) => (
                  <Popconfirm title="Remove this agent from the hub?" onConfirm={() => remove(agent)}>
                    <Button size="small">Remove</Button>
                  </Popconfirm>
                ),
              },
            ]}
          />
        </>
      )}

      {editing && data && <HubFormModal hub={data} onClose={() => setEditing(false)} />}
    </Drawer>
  );
}
