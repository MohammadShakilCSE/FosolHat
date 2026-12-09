import { LogoutOutlined } from "@ant-design/icons";
import { Alert, Button, Flex, Layout, Segmented, Spin, Typography } from "antd";
import { Outlet, useLocation, useNavigate } from "react-router";
import { api, fetchClient } from "../api";
import { saveSession, useSession } from "../auth/session";
import { getErrorMessage } from "../common/errors";
import { Brand } from "../layout/Brand";
import { colors } from "../theme";

/**
 * The frame around the field pages, made for a phone: the hub's name and Log out on top,
 * then two tabs: Harvest (weighing) and Farmers.
 */
export function FieldLayout() {
  const session = useSession();
  const navigate = useNavigate();
  const location = useLocation();
  const hub = api.useQuery("get", "/field/hub");

  async function logout() {
    if (session !== null) {
      // Revokes the refresh token on the server. Even if this fails, we forget the session here.
      await fetchClient.POST("/auth/logout", { body: { refreshToken: session.refreshToken } }).catch(() => undefined);
    }
    saveSession(null);
  }

  // A hub agent who isn't added to an open hub can't do anything here yet.
  const noHub = (hub.error as { title?: string } | null)?.title === "field.no_hub";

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
              {hub.data ? `${hub.data.name} · ${hub.data.area}` : session?.user.phoneNumber}
            </Typography.Text>
          </div>
          <Button icon={<LogoutOutlined />} onClick={logout}>
            Log out
          </Button>
        </Flex>
      </Layout.Header>

      <Layout.Content style={{ padding: 16 }}>
        <div style={{ maxWidth: 640, margin: "0 auto" }}>
          {hub.isLoading && <Spin style={{ display: "block", margin: "48px auto" }} />}

          {noHub && (
            <Alert
              type="warning"
              title="You are not working at a hub yet"
              description="Ask the Fosol Hat team to add you to your hub, then open this page again."
            />
          )}
          {hub.error && !noHub && <Alert type="error" title={getErrorMessage(hub.error)} />}

          {hub.data && (
            <>
              <Segmented
                block
                size="large"
                style={{ marginBottom: 16 }}
                value={location.pathname === "/field/farmers" ? "/field/farmers" : "/field"}
                onChange={(value) => navigate(value)}
                options={[
                  { value: "/field", label: "Harvest" },
                  { value: "/field/farmers", label: "Farmers" },
                ]}
              />
              <Outlet />
            </>
          )}
        </div>
      </Layout.Content>
    </Layout>
  );
}
