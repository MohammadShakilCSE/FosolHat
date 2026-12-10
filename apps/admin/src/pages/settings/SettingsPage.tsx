import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Card, Flex, Input, Popconfirm, Space, Switch, Table, Tag, Typography } from "antd";
import { useState } from "react";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime } from "../../common/format";
import { PageHeader } from "../../layout/PageHeader";
import { SettingFormModal } from "./SettingFormModal";
import { groupSettings } from "./settingGroups";

type Setting = Schema<"SettingDto">;

/** Feature switches and limits that change without a restart (Admin only), grouped by business area. */
export function SettingsPage() {
  const { message } = App.useApp();
  const [editing, setEditing] = useState<Setting | undefined>(undefined);
  const [search, setSearch] = useState("");

  const settings = api.useQuery("get", "/admin/settings");
  // Only admins can change settings, so their phone numbers are enough to say who changed what.
  const admins = api.useQuery("get", "/admin/users", { params: { query: { role: "Admin" } } });
  const updateSetting = api.useMutation("put", "/admin/settings/{key}");
  const resetSetting = api.useMutation("delete", "/admin/settings/{key}");

  function changedBy(setting: Setting): string | null {
    if (setting.updatedByUserId === null) {
      return null;
    }
    const admin = admins.data?.find((user) => user.id === setting.updatedByUserId);
    return admin?.phoneNumber ?? null;
  }

  async function refresh() {
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/settings"] });
  }

  async function switchSetting(setting: Setting, on: boolean) {
    try {
      await updateSetting.mutateAsync({ params: { path: { key: setting.key } }, body: { value: String(on) } });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }
    message.success(`${setting.key} is now ${on ? "on" : "off"}`);
    await refresh();
  }

  async function reset(setting: Setting) {
    try {
      await resetSetting.mutateAsync({ params: { path: { key: setting.key } } });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }
    message.success(`${setting.key} is back to its default`);
    await refresh();
  }

  const groups = groupSettings(settings.data ?? [], search);

  return (
    <>
      <PageHeader
        title="Settings"
        description="Changes apply within 30 seconds, without a restart. Every change is logged with your user."
      />

      <Input.Search
        placeholder="Search settings"
        allowClear
        style={{ width: 300, marginBottom: 16 }}
        onChange={(e) => setSearch(e.target.value)}
      />

      {settings.error && <Alert type="error" title={getErrorMessage(settings.error)} style={{ marginBottom: 16 }} />}
      {!settings.isLoading && groups.length === 0 && <Typography.Text type="secondary">No settings match.</Typography.Text>}

      <Flex vertical gap={16}>
        {settings.isLoading && <Card loading />}
        {groups.map((group) => (
          <Card key={group.area} title={group.title} size="small">
            <Table<Setting>
              rowKey="key"
              dataSource={group.settings}
              pagination={false}
              size="small"
              showHeader={false}
              columns={[
                {
                  render: (_, s) => (
                    <>
                      <Typography.Text strong>{s.description}</Typography.Text>
                      <div>
                        <Typography.Text code type="secondary">
                          {s.key}
                        </Typography.Text>
                      </div>
                    </>
                  ),
                },
                {
                  width: 190,
                  render: (_, s) => (
                    <Space orientation="vertical" size={0}>
                      {s.type === "Boolean" ? (
                        <Popconfirm
                          title={`Turn ${s.key} ${s.value === "true" ? "off" : "on"}?`}
                          onConfirm={() => switchSetting(s, s.value !== "true")}
                        >
                          <Switch
                            checked={s.value === "true"}
                            checkedChildren="On"
                            unCheckedChildren="Off"
                            loading={updateSetting.isPending && updateSetting.variables?.params.path.key === s.key}
                            aria-label={s.key}
                          />
                        </Popconfirm>
                      ) : (
                        <Typography.Text strong>
                          {s.value}
                          {s.minimum !== null && s.maximum !== null && (
                            <Typography.Text type="secondary">
                              {" "}
                              ({s.minimum}–{s.maximum})
                            </Typography.Text>
                          )}
                        </Typography.Text>
                      )}
                      {s.isDefault ? (
                        <Tag style={{ marginTop: 4 }}>default</Tag>
                      ) : (
                        <Typography.Text type="secondary">default: {formatValue(s, s.defaultValue)}</Typography.Text>
                      )}
                    </Space>
                  ),
                },
                {
                  width: 220,
                  render: (_, s) =>
                    s.updatedAt === null ? (
                      <Typography.Text type="secondary">Never changed</Typography.Text>
                    ) : (
                      <Space orientation="vertical" size={0}>
                        <span>{formatDateTime(s.updatedAt)}</span>
                        {changedBy(s) !== null && <Typography.Text type="secondary">by {changedBy(s)}</Typography.Text>}
                      </Space>
                    ),
                },
                {
                  width: 160,
                  render: (_, s) => (
                    <Space>
                      {s.type !== "Boolean" && (
                        <Button size="small" onClick={() => setEditing(s)}>
                          Change
                        </Button>
                      )}
                      {!s.isDefault && (
                        <Popconfirm
                          title={`Reset ${s.key} to ${formatValue(s, s.defaultValue)}?`}
                          onConfirm={() => reset(s)}
                        >
                          <Button size="small">Reset</Button>
                        </Popconfirm>
                      )}
                    </Space>
                  ),
                },
              ]}
            />
          </Card>
        ))}
      </Flex>

      {editing !== undefined && <SettingFormModal setting={editing} onClose={() => setEditing(undefined)} />}
    </>
  );
}

/** "true"/"false" read as On/Off; numbers stay as they are. */
function formatValue(setting: Setting, value: string): string {
  if (setting.type === "Boolean") {
    return value === "true" ? "On" : "Off";
  }
  return value;
}
