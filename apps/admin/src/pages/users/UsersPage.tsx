import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Popconfirm, Select, Space, Table, Tag } from "antd";
import { useState } from "react";
import { api, queryClient } from "../../api";
import { useSession } from "../../auth/session";
import { getErrorMessage } from "../../common/errors";
import { PageHeader } from "../../layout/PageHeader";
import { formatDateTime } from "../../common/format";

type User = Schema<"UserDto">;
type UserRole = Schema<"UserRole">;

const roles: UserRole[] = ["Buyer", "HubAgent", "Driver", "Ops", "Admin"];

/** Everyone who has logged in. Admins change roles and block accounts here (not their own). */
export function UsersPage() {
  const { message } = App.useApp();
  const session = useSession();
  const [role, setRole] = useState<UserRole | undefined>(undefined);

  const users = api.useQuery("get", "/admin/users", { params: { query: { role } } });
  const changeRole = api.useMutation("put", "/admin/users/{userId}/role");
  const deactivate = api.useMutation("post", "/admin/users/{userId}/deactivate");
  const activate = api.useMutation("post", "/admin/users/{userId}/activate");

  async function reloadUsers() {
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/users"] });
  }

  async function setRoleOf(user: User, newRole: UserRole) {
    try {
      await changeRole.mutateAsync({ params: { path: { userId: user.id } }, body: { role: newRole } });
      message.success(`${user.phoneNumber} is now ${newRole}. It takes effect at their next token refresh (within 15 minutes).`);
    } catch (error) {
      message.error(getErrorMessage(error));
    }
    await reloadUsers();
  }

  async function setActive(user: User, active: boolean) {
    const request = { params: { path: { userId: user.id } } };
    try {
      if (active) {
        await activate.mutateAsync(request);
      } else {
        await deactivate.mutateAsync(request);
      }
    } catch (error) {
      message.error(getErrorMessage(error));
    }
    await reloadUsers();
  }

  return (
    <>
      <PageHeader title="Users" description="Everyone who has logged in, and the role that decides what they can do." />

      <Space style={{ marginBottom: 16 }}>
        <Select
          placeholder="All roles"
          allowClear
          style={{ width: 200 }}
          value={role}
          onChange={setRole}
          options={roles.map((r) => ({ value: r, label: r }))}
        />
      </Space>

      {users.error && <Alert type="error" title={getErrorMessage(users.error)} style={{ marginBottom: 16 }} />}

      <Table<User>
        rowKey="id"
        loading={users.isLoading}
        dataSource={users.data}
        pagination={{ pageSize: 50, hideOnSinglePage: true }}
        columns={[
          { title: "Phone", dataIndex: "phoneNumber" },
          {
            title: "Role",
            width: 160,
            render: (_, user) => (
              <Select<UserRole>
                size="small"
                style={{ width: 130 }}
                value={user.role}
                disabled={user.id === session?.user.id}
                onChange={(newRole) => setRoleOf(user, newRole)}
                options={roles.map((r) => ({ value: r, label: r }))}
              />
            ),
          },
          {
            title: "Status",
            width: 100,
            render: (_, user) => (user.isActive ? <Tag color="green">Active</Tag> : <Tag color="red">Blocked</Tag>),
          },
          { title: "Joined", render: (_, user) => formatDateTime(user.createdAt) },
          { title: "Last login", render: (_, user) => formatDateTime(user.lastLoginAt) },
          {
            title: "",
            width: 110,
            render: (_, user) =>
              user.id !== session?.user.id && (
                <Popconfirm
                  title={user.isActive ? `Block ${user.phoneNumber}? They are logged out within 15 minutes.` : `Unblock ${user.phoneNumber}?`}
                  onConfirm={() => setActive(user, !user.isActive)}
                >
                  <Button size="small" danger={user.isActive}>
                    {user.isActive ? "Block" : "Unblock"}
                  </Button>
                </Popconfirm>
              ),
          },
        ]}
      />
    </>
  );
}