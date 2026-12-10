import {
  AppstoreOutlined,
  BankOutlined,
  BarChartOutlined,
  CalendarOutlined,
  CarOutlined,
  TruckOutlined,
  CreditCardOutlined,
  CarryOutOutlined,
  CustomerServiceOutlined,
  DollarOutlined,
  EnvironmentOutlined,
  FieldTimeOutlined,
  FileTextOutlined,
  GiftOutlined,
  HomeOutlined,
  IdcardOutlined,
  LogoutOutlined,
  MessageOutlined,
  PieChartOutlined,
  ProfileOutlined,
  ScheduleOutlined,
  SettingOutlined,
  ShoppingCartOutlined,
  TagsOutlined,
  TeamOutlined,
  WalletOutlined,
} from "@ant-design/icons";
import { Avatar, Button, Flex, Layout, Menu, Space, Tag, Typography, type MenuProps } from "antd";
import dayjs from "dayjs";
import { Outlet, useLocation, useNavigate } from "react-router";
import { fetchClient } from "../api";
import { ChangePasswordButton } from "../auth/ChangePasswordButton";
import { isAdmin, saveSession, useSession } from "../auth/session";
import { colors } from "../theme";
import { Brand } from "./Brand";

/** The frame around every admin page: the dark green menu on the left, the date and user on top. */
export function AdminLayout() {
  const session = useSession();
  const navigate = useNavigate();
  const location = useLocation();

  const menuItems: MenuProps["items"] = [
    { key: "/admin", icon: <HomeOutlined />, label: "Home" },
    { type: "group", label: "Catalog", children: [
      { key: "/admin/products", icon: <AppstoreOutlined />, label: "Products" },
      { key: "/admin/categories", icon: <TagsOutlined />, label: "Categories" },
      { key: "/admin/price-lists", icon: <ProfileOutlined />, label: "Price lists" },
    ] },
    { type: "group", label: "Ordering", children: [
      { key: "/admin/orders", icon: <ShoppingCartOutlined />, label: "Orders" },
      { key: "/admin/organizations", icon: <BankOutlined />, label: "Organizations" },
      { key: "/admin/farm-boxes", icon: <GiftOutlined />, label: "Farm boxes" },
    ] },
    { type: "group", label: "Supply", children: [
      { key: "/admin/hubs", icon: <EnvironmentOutlined />, label: "Hubs" },
      { key: "/admin/farmers", icon: <IdcardOutlined />, label: "Farmers" },
      { key: "/admin/allocations", icon: <CarryOutOutlined />, label: "Allocations" },
    ] },
    { type: "group", label: "Fulfillment", children: [
      { key: "/admin/deliveries", icon: <CarOutlined />, label: "Deliveries" },
      { key: "/admin/shipments", icon: <TruckOutlined />, label: "Shipments" },
    ] },
    { type: "group", label: "Money", children: [
      { key: "/admin/wallets", icon: <WalletOutlined />, label: "Wallets" },
      { key: "/admin/online-top-ups", icon: <CreditCardOutlined />, label: "Online payments" },
      { key: "/admin/invoices", icon: <FileTextOutlined />, label: "Invoices" },
      { key: "/admin/aged-debt", icon: <FieldTimeOutlined />, label: "Aged debt" },
      { key: "/admin/reports", icon: <BarChartOutlined />, label: "Reports" },
      { key: "/admin/payouts", icon: <DollarOutlined />, label: "Farmer payouts" },
    ] },
    { type: "group", label: "Notifications", children: [
      { key: "/admin/notifications", icon: <MessageOutlined />, label: "SMS messages" },
    ] },
    { type: "group", label: "Support", children: [
      { key: "/admin/complaints", icon: <CustomerServiceOutlined />, label: "Complaints" },
      { key: "/admin/complaint-report", icon: <PieChartOutlined />, label: "Complaint report" },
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
      {/* Sticky, so the menu stays in view on long pages. */}
      <Layout.Sider
        width={240}
        breakpoint="lg"
        collapsedWidth={0}
        style={{ position: "sticky", top: 0, height: "100vh", overflow: "auto" }}
      >
        <div style={{ padding: "24px 24px 20px" }}>
          <Brand onDark />
        </div>
        <Menu
          theme="dark"
          mode="inline"
          items={menuItems}
          selectedKeys={[location.pathname]}
          onClick={(item) => navigate(item.key)}
          style={{ borderInlineEnd: "none" }}
        />
      </Layout.Sider>

      {/* minWidth 0 lets a wide table scroll inside the page instead of squeezing the sidebar. */}
      <Layout style={{ minWidth: 0 }}>
        <Layout.Header
          style={{
            position: "sticky",
            top: 0,
            zIndex: 10,
            display: "flex",
            justifyContent: "space-between",
            alignItems: "center",
            borderBottom: `1px solid ${colors.borderLight}`,
          }}
        >
          <Typography.Text type="secondary">{dayjs().format("dddd, D MMMM YYYY")}</Typography.Text>

          <Space size="middle">
            <Flex align="center" gap={10}>
              <Avatar style={{ background: colors.accentLight, color: colors.accentDark, fontWeight: 700 }}>
                {session?.user.role.charAt(0)}
              </Avatar>
              <div style={{ lineHeight: 1.3 }}>
                <div style={{ fontWeight: 600 }}>{session?.user.phoneNumber}</div>
                <Tag color={isAdmin(session) ? "gold" : "green"} style={{ marginInlineEnd: 0, fontSize: 11, lineHeight: "16px" }}>
                  {session?.user.role}
                </Tag>
              </div>
            </Flex>
            <ChangePasswordButton />
            <Button icon={<LogoutOutlined />} onClick={logout}>
              Log out
            </Button>
          </Space>
        </Layout.Header>

        <Layout.Content style={{ padding: "32px 32px 48px" }}>
          <div style={{ maxWidth: 1280, margin: "0 auto" }}>
            <Outlet />
          </div>
        </Layout.Content>
      </Layout>
    </Layout>
  );
}
