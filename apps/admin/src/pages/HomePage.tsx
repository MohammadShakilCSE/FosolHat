import { Alert, Card, Col, Empty, Row, Statistic, Tag, Typography } from "antd";
import { useEffect, useState } from "react";
import { api } from "../api";
import { formatDate, formatDateTime, formatTimeLeft } from "../common/format";

/** The cycles taking orders right now, with the time left until their cut-off. */
export function HomePage() {
  const currentCycles = api.useQuery("get", "/cycles/current", undefined, { refetchInterval: 60_000 });

  // Re-render every 30 seconds so the "time left" stays current.
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 30_000);
    return () => clearInterval(timer);
  }, []);

  return (
    <>
      <Typography.Title level={3}>Taking orders now</Typography.Title>

      {currentCycles.isError && <Alert type="error" title="Could not load the current cycles. Is the API running?" />}

      {currentCycles.data?.length === 0 && (
        <Empty description="No cycle is open right now. Check the cycle schedules, or the Cycles page." />
      )}

      <Row gutter={[16, 16]}>
        {currentCycles.data?.map((cycle) => (
          <Col key={cycle.id} xs={24} md={12} xl={8}>
            <Card title={cycle.scheduleName} extra={<Tag color="green">{cycle.status}</Tag>}>
              <Statistic title="Cut-off in" value={formatTimeLeft(cycle.cutoffAt, now)} />
              <Typography.Paragraph style={{ marginTop: 16, marginBottom: 0 }}>
                Cut-off: {formatDateTime(cycle.cutoffAt)}
                <br />
                Harvest: {formatDate(cycle.harvestDate)}
                <br />
                Delivery: {formatDate(cycle.deliveryDate)}
              </Typography.Paragraph>
            </Card>
          </Col>
        ))}
      </Row>
    </>
  );
}