import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Popconfirm, Space, Table, Tag, Typography } from "antd";
import { useState } from "react";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime } from "../../common/format";
import { SettingFormModal } from "./SettingFormModal";

type Setting = Schema<"SettingDto">;

/** Feature switches and limits that change without a restart (Admin only). */
export function SettingsPage() {
  const { message } = App.useApp();
  const [editing, setEditing] = useState<Setting | undefined>(undefined);

  const settings = api.useQuery("get", "/admin/settings");
  const resetSetting = api.useMutation("delete", "/admin/settings/{key}");

  async function reset(setting: Setting) {
    try {
      await resetSetting.mutateAsync({ params: { path: { key: setting.key } } });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }
    message.success(`${setting.key} is back to its default`);
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/settings"] });
  }

  return (
    <>
      <Typography.Title level={3}>Settings</Typography.Title>
      <Typography.Paragraph type="secondary">
        Changes apply within 30 seconds, without a restart. Every change is logged with your user.
      </Typography.Paragraph>

      {settings.error && <Alert type="error" title={getErrorMessage(settings.error)} style={{ marginBottom: 16 }} />}

      <Table<Setting>
        rowKey="key"
        loading={settings.isLoading}
        dataSource={settings.data}
        pagination={false}
        columns={[
          {
            title: "Setting",
            render: (_, s) => (
              <>
                <Typography.Text code>{s.key}</Typography.Text>
                <Typography.Paragraph type="secondary" style={{ margin: "4px 0 0" }}>
                  {s.description}
                </Typography.Paragraph>
              </>
            ),
          },
          {
            title: "Value",
            width: 160,
            render: (_, s) => (
              <Space orientation="vertical" size={0}>
                <Typography.Text strong>{s.value}</Typography.Text>
                {s.isDefault ? <Tag>default</Tag> : <Typography.Text type="secondary">default: {s.defaultValue}</Typography.Text>}
              </Space>
            ),
          },
          { title: "Changed", width: 200, render: (_, s) => formatDateTime(s.updatedAt) },
          {
            title: "",
            width: 170,
            render: (_, s) => (
              <Space>
                <Button size="small" onClick={() => setEditing(s)}>
                  Change
                </Button>
                {!s.isDefault && (
                  <Popconfirm title={`Reset ${s.key} to ${s.defaultValue}?`} onConfirm={() => reset(s)}>
                    <Button size="small">Reset</Button>
                  </Popconfirm>
                )}
              </Space>
            ),
          },
        ]}
      />

      {editing !== undefined && <SettingFormModal setting={editing} onClose={() => setEditing(undefined)} />}
    </>
  );
}