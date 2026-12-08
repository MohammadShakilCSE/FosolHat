import {
  AppstoreOutlined,
  CalendarOutlined,
  HomeOutlined,
  LogoutOutlined,
  ScheduleOutlined,
  SettingOutlined,
  TagsOutlined,
  TeamOutlined,
} from "@ant-design/icons";
import { Button, Layout, Menu, Space, Typography, type MenuProps } from "antd";
import { Outlet, useLocation, useNavigate } from "react-router";
import { fetchClient } from "../api";
import { isAdmin, saveSession, useSession } from "../auth/session";

/** The frame around every admin page: menu on the left, user and logout on top. */
export function AdminLayout() {
  const session = useSession();
  const navigate = useNavigate();
  const location = useLocation();

  const menuItems: MenuProps["items"] = [
    { key: "/admin", icon: <HomeOutlined />, label: "Home" },
    { type: "group", label: "Catalog", children: [
      { key: "/admin/products", icon: <AppstoreOutlined />, label: "Products" },
      { key: "/admin/categories", icon: <TagsOutlined />, label: "Categories" },
    ] },
    { type: "group", label: "Cycles", children: [
      { key: "/admin/cycles", icon: <CalendarOutlined />, label: "Cycles" },
      { key: "/admin/cycle-schedules", icon: <ScheduleOutlined />, label: "Schedules" },
    ] },
  ];

  // Users and settings are Admin-only in the API too; Ops would only see 403 errors there.
  if (isAdmin(session)) {
    menuItems.push({ type: "group", label: "System", children: [
      { key: "/admin/users", icon: <TeamOutlined />, label: "Users" },
      { key: "/admin/settings", icon: <SettingOutlined />, label: "Settings" },
    ] });
  }

  async function logout() {
    if (session !== null) {
      // Revokes the refresh token on the server. Even if this fails, we forget the session here.
      await fetchClient.POST("/auth/logout", { body: { refreshToken: session.refreshToken } }).catch(() => undefined);
    }
    saveSession(null);
  }

  return (
    <Layout style={{ minHeight: "100vh" }}>
      <Layout.Sider width={220} theme="light" breakpoint="lg" collapsedWidth={0}>
        <Typography.Title level={4} style={{ padding: "16px 24px", margin: 0 }}>
          Fosol Hat
        </Typography.Title>
        <Menu
          mode="inline"
          items={menuItems}
          selectedKeys={[location.pathname]}
          onClick={(item) => navigate(item.key)}
        />
      </Layout.Sider>
      <Layout>
        <Layout.Header style={{ background: "#fff", display: "flex", justifyContent: "flex-end", alignItems: "center" }}>
          <Space>
            <Typography.Text type="secondary">
              {session?.user.phoneNumber} ({session?.user.role})
            </Typography.Text>
            <Button icon={<LogoutOutlined />} onClick={logout}>
              Log out
            </Button>
          </Space>
        </Layout.Header>
        <Layout.Content style={{ padding: 24 }}>
          <Outlet />
        </Layout.Content>
      </Layout>
    </Layout>
  );
}