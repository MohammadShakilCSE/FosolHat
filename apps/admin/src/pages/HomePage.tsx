import { AppstoreOutlined, CalendarOutlined, ClockCircleOutlined, TagsOutlined } from "@ant-design/icons";
import { Alert, Button, Card, Col, Empty, Flex, Row, Tag, Typography } from "antd";
import { useEffect, useState, type ReactNode } from "react";
import { useNavigate } from "react-router";
import { api } from "../api";
import { useSession } from "../auth/session";
import { formatDate, formatDateTime, formatTimeLeft } from "../common/format";
import { colors, fonts } from "../theme";

/** The start page: a welcome, a few numbers, and the cycles taking orders right now with the time left. */
export function HomePage() {
  const session = useSession();
  const navigate = useNavigate();
  const currentCycles = api.useQuery("get", "/cycles/current", undefined, { refetchInterval: 60_000 });
  const products = api.useQuery("get", "/admin/products");
  const categories = api.useQuery("get", "/admin/categories");

  // Re-render every 30 seconds so the "time left" stays current.
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 30_000);
    return () => clearInterval(timer);
  }, []);

  return (
    <>
      {/* Welcome banner */}
      <div
        style={{
          background: `linear-gradient(135deg, ${colors.primaryDark} 0%, ${colors.primary} 100%)`,
          borderRadius: 20,
          padding: "32px 36px",
          marginBottom: 24,
          color: "#ffffff",
        }}
      >
        <div style={{ color: colors.accent, fontSize: 12, fontWeight: 600, letterSpacing: "0.14em", textTransform: "uppercase" }}>
          {greeting(new Date(now).getHours())}
        </div>
        <Typography.Title level={1} style={{ color: "#ffffff", fontFamily: fonts.display, margin: "8px 0 6px" }}>
          Welcome back to Fosol Hat
        </Typography.Title>
        <Typography.Text style={{ color: "rgba(255, 255, 255, 0.75)", fontSize: 15 }}>
          Signed in as {session?.user.phoneNumber}. Here is how this week's harvest is going.
        </Typography.Text>
      </div>

      {/* A few numbers; a click opens the page behind each one. */}
      <Row gutter={[16, 16]} style={{ marginBottom: 32 }}>
        <Col xs={24} md={8}>
          <StatCard
            icon={<AppstoreOutlined />}
            label="Active products"
            value={products.data?.length}
            onClick={() => navigate("/admin/products")}
          />
        </Col>
        <Col xs={24} md={8}>
          <StatCard
            icon={<TagsOutlined />}
            label="Categories"
            value={categories.data?.length}
            onClick={() => navigate("/admin/categories")}
          />
        </Col>
        <Col xs={24} md={8}>
          <StatCard
            icon={<CalendarOutlined />}
            label="Cycles taking orders"
            value={currentCycles.data?.length}
            onClick={() => navigate("/admin/cycles")}
          />
        </Col>
      </Row>

      <Typography.Title level={3} style={{ fontFamily: fonts.display, color: colors.primaryDark }}>
        Taking orders now
      </Typography.Title>

      {currentCycles.isError && <Alert type="error" title="Could not load the current cycles. Is the API running?" />}

      {currentCycles.data?.length === 0 && (
        <Card>
          <Empty description="No cycle is open right now. Check the cycle schedules, or the Cycles page." />
        </Card>
      )}

      <Row gutter={[16, 16]}>
        {currentCycles.data?.map((cycle) => (
          <Col key={cycle.id} xs={24} md={12} xl={8}>
            <Card>
              <Flex justify="space-between" align="center" style={{ marginBottom: 16 }}>
                <Typography.Text strong style={{ fontSize: 16 }}>
                  {cycle.scheduleName}
                </Typography.Text>
                <Tag color="green">{cycle.status}</Tag>
              </Flex>

              {/* The time left, in a gold box so it stands out. */}
              <div style={{ background: colors.accentLight, borderRadius: 12, padding: "14px 16px", marginBottom: 16 }}>
                <div style={{ color: colors.accentDark, fontSize: 12, fontWeight: 600 }}>
                  <ClockCircleOutlined /> Cut-off in
                </div>
                <div style={{ fontFamily: fonts.display, fontSize: 26, fontWeight: 700, color: colors.primaryDark }}>
                  {formatTimeLeft(cycle.cutoffAt, now)}
                </div>
              </div>

              <CycleDate label="Cut-off" value={formatDateTime(cycle.cutoffAt)} />
              <CycleDate label="Harvest" value={formatDate(cycle.harvestDate)} />
              <CycleDate label="Delivery" value={formatDate(cycle.deliveryDate)} />

              <Button block style={{ marginTop: 12 }} onClick={() => navigate(`/admin/price-lists?cycleId=${cycle.id}`)}>
                Set prices
              </Button>
            </Card>
          </Col>
        ))}
      </Row>
    </>
  );
}

/** "Good morning" before 12, "Good afternoon" before 17, then "Good evening". */
function greeting(hour: number): string {
  if (hour < 12) {
    return "Good morning";
  }
  if (hour < 17) {
    return "Good afternoon";
  }
  return "Good evening";
}

/** One number on the home page, with an icon in a round green badge. */
function StatCard({
  icon,
  label,
  value,
  onClick,
}: {
  icon: ReactNode;
  label: string;
  /** undefined while loading. */
  value: number | undefined;
  onClick: () => void;
}) {
  return (
    <Card hoverable onClick={onClick}>
      <Flex align="center" gap={16}>
        <span
          style={{
            width: 48,
            height: 48,
            borderRadius: "50%",
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
            background: colors.primaryLight,
            color: colors.primary,
            fontSize: 22,
          }}
        >
          {icon}
        </span>
        <div>
          <Typography.Text type="secondary">{label}</Typography.Text>
          <div style={{ fontFamily: fonts.display, fontSize: 30, fontWeight: 700, lineHeight: 1.1, color: colors.primaryDark }}>
            {value ?? "–"}
          </div>
        </div>
      </Flex>
    </Card>
  );
}

/** One line like "Harvest   Thu 10 Dec 2026" on a cycle card. */
function CycleDate({ label, value }: { label: string; value: string }) {
  return (
    <Flex justify="space-between" style={{ padding: "6px 0", borderTop: `1px solid ${colors.borderLight}` }}>
      <Typography.Text type="secondary">{label}</Typography.Text>
      <Typography.Text strong>{value}</Typography.Text>
    </Flex>
  );
}
