import { LogoutOutlined } from "@ant-design/icons";
import { Alert, Button, Flex, Layout, Segmented, Spin, Typography } from "antd";
import type { ReactNode } from "react";
import { Outlet, useLocation, useNavigate } from "react-router";
import { api, fetchClient } from "../api";
import { ChangePasswordButton } from "../auth/ChangePasswordButton";
import { isHubAgent, saveSession, useSession } from "../auth/session";
import { getErrorMessage } from "../common/errors";
import { Brand } from "../layout/Brand";
import { colors } from "../theme";

/**
 * The frame around the field pages, made for a phone: who is working (the hub's name for agents), Change password and Log out on top.
 * Hub agents get four tabs: Harvest, Packing, Loading (the truck) and Farmers. Drivers have one page: their deliveries.
 */
export function FieldLayout() {
  const session = useSession();
  const navigate = useNavigate();
  const location = useLocation();
  const agent = isHubAgent(session);
  const hub = api.useQuery("get", "/field/hub", {}, { enabled: agent });

  async function logout() {
    if (session !== null) {
      // Revokes the refresh token on the server. Even if this fails, we forget the session here.
      await fetchClient.POST("/auth/logout", { body: { refreshToken: session.refreshToken } }).catch(() => undefined);
    }
    saveSession(null);
  }

  let subtitle = `Driver · ${session?.user.phoneNumber ?? ""}`;
  if (agent) {
    subtitle = hub.data ? `${hub.data.name} · ${hub.data.area}` : (session?.user.phoneNumber ?? "");
  }

  return (
    <Layout style={{ minHeight: "100vh" }}>
      <Layout.Header
        style={{
          position: "sticky",
          top: 0,
          zIndex: 10,
          height: "auto",
          lineHeight: 1.4,
          padding: "12px 16px",
          background: colors.primaryDark,
        }}
      >
        <Flex justify="space-between" align="center" gap={12}>
          <div>
            <Brand onDark size={24} />
            <Typography.Text style={{ color: "rgba(255, 255, 255, 0.8)", display: "block", marginTop: 4 }}>
              {subtitle}
            </Typography.Text>
          </div>
          <Flex gap={8}>
            <ChangePasswordButton compact />
            <Button icon={<LogoutOutlined />} onClick={logout}>
              Log out
            </Button>
          </Flex>
        </Flex>
      </Layout.Header>

      <Layout.Content style={{ padding: 16 }}>
        <div style={{ maxWidth: 640, margin: "0 auto" }}>{agent ? renderAgentPages() : <Outlet />}</div>
      </Layout.Content>
    </Layout>
  );

  // Hub agents need a hub before anything else works.
  function renderAgentPages(): ReactNode {
    if (hub.isLoading) {
      return <Spin style={{ display: "block", margin: "48px auto" }} />;
    }

    if ((hub.error as { title?: string } | null)?.title === "field.no_hub") {
      return (
        <Alert
          type="warning"
          title="You are not working at a hub yet"
          description="Ask the Fosol Hat team to add you to your hub, then open this page again."
        />
      );
    }

    if (hub.error) {
      return <Alert type="error" title={getErrorMessage(hub.error)} />;
    }

    return (
      <>
        <Segmented
          block
          size="large"
          style={{ marginBottom: 16 }}
          value={location.pathname}
          onChange={(value) => navigate(value)}
          options={[
            { value: "/field", label: "Harvest" },
            { value: "/field/packing", label: "Packing" },
            { value: "/field/loading", label: "Loading" },
            { value: "/field/farmers", label: "Farmers" },
          ]}
        />
        <Outlet />
      </>
    );
  }
}
