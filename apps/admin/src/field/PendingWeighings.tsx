import type { Schema } from "@fosolhat/api-client";
import { CloudUploadOutlined, WifiOutlined } from "@ant-design/icons";
import { Alert, Button, Flex, Typography } from "antd";
import { useEffect } from "react";
import { formatDateTime } from "../common/format";
import { useOnline } from "./useOnline";
import { discardPendingWeighing, sendPendingWeighings, usePendingWeighings } from "./weighingQueue";

type Allocation = Schema<"AllocationDto">;

// While weighings are waiting, try again this often (the "online" event alone misses a weak signal coming back).
const retryEveryMs = 30_000;

interface Props {
  allocations: Allocation[];
}

/**
 * The bar at the top of the harvest page: no connection, weighings waiting to be sent (sent automatically when the
 * connection is back), and weighings the server refused (shown with the reason until the agent discards them).
 */
export function PendingWeighings({ allocations }: Props) {
  const online = useOnline();
  const pending = usePendingWeighings();
  const waiting = pending.filter((w) => w.error === null);
  const refused = pending.filter((w) => w.error !== null);

  // Send as soon as the phone is back online, and keep trying while something is waiting.
  useEffect(() => {
    if (!online || waiting.length === 0) {
      return;
    }

    void sendPendingWeighings();
    const timer = window.setInterval(() => void sendPendingWeighings(), retryEveryMs);
    return () => window.clearInterval(timer);
  }, [online, waiting.length]);

  function describe(allocationId: string): string {
    const allocation = allocations.find((a) => a.id === allocationId);
    return allocation === undefined ? "Unknown allocation" : `${allocation.farmerName} · ${allocation.productNameEn}`;
  }

  return (
    <Flex vertical gap={8} style={{ marginBottom: 16 }}>
      {!online && (
        <Alert
          type="warning"
          showIcon
          icon={<WifiOutlined />}
          title="No connection"
          description="Keep weighing, and keep this page open: weighings are saved on this phone and sent when the connection is back. Photos need a connection."
        />
      )}

      {waiting.length > 0 && (
        <Alert
          type="info"
          showIcon
          icon={<CloudUploadOutlined />}
          title={`${waiting.length} ${waiting.length === 1 ? "weighing" : "weighings"} waiting to be sent`}
          action={
            <Button size="small" disabled={!online} onClick={() => void sendPendingWeighings()}>
              Send now
            </Button>
          }
        />
      )}

      {refused.map((weighing) => (
        <Alert
          key={weighing.id}
          type="error"
          showIcon
          title={`Not saved: ${describe(weighing.allocationId)}, ${weighing.quantity} grade ${weighing.grade}`}
          description={
            <Typography.Text>
              {weighing.error} Weighed {formatDateTime(weighing.savedAt)}.
            </Typography.Text>
          }
          action={
            <Button size="small" danger onClick={() => discardPendingWeighing(weighing.id)}>
              Discard
            </Button>
          }
        />
      ))}
    </Flex>
  );
}
