import type { Schema } from "@fosolhat/api-client";
import { CloudUploadOutlined } from "@ant-design/icons";
import { Alert, Button, Card, Empty, Flex, Space, Spin, Tag, Typography } from "antd";
import { useState } from "react";
import { api } from "../api";
import { getErrorMessage } from "../common/errors";
import { HarvestPhotoModal } from "../common/HarvestPhotoModal";
import { formatDate, formatDateTime, formatTaka } from "../common/format";
import { colors } from "../theme";
import { gradeColors } from "./grades";
import { HarvestPhotoButton } from "./HarvestPhotoButton";
import { LogHarvestModal } from "./LogHarvestModal";
import { PendingWeighings } from "./PendingWeighings";
import { discardPendingWeighing, usePendingWeighings } from "./weighingQueue";

type Allocation = Schema<"AllocationDto">;
type HarvestLog = Schema<"HarvestLogDto">;

// The weighing form: closed, a new weighing, or a correction of an earlier one.
type ModalState = { mode: "closed" } | { mode: "open"; allocation: Allocation; replaces: HarvestLog | null };

// The weighing whose photo is shown, or null.
interface ShownPhoto {
  allocationId: string;
  harvestLogId: string;
}

interface FarmerGroup {
  farmerId: string;
  farmerName: string;
  farmerPhoneNumber: string | null;
  allocations: Allocation[];
}

/** One card per farmer, in name order, holding what they are asked to bring this week. */
function groupByFarmer(allocations: Allocation[]): FarmerGroup[] {
  const groups = new Map<string, FarmerGroup>();

  for (const allocation of allocations) {
    let group = groups.get(allocation.farmerId);
    if (group === undefined) {
      group = {
        farmerId: allocation.farmerId,
        farmerName: allocation.farmerName ?? "Unknown farmer",
        farmerPhoneNumber: allocation.farmerPhoneNumber,
        allocations: [],
      };
      groups.set(allocation.farmerId, group);
    }
    group.allocations.push(allocation);
  }

  return [...groups.values()].sort((a, b) => a.farmerName.localeCompare(b.farmerName));
}

/**
 * Harvest day at the hub: the farmers planned for this week and what each should bring.
 * The agent weighs each delivery and records it as grade A, B or Reject. A wrong entry is corrected, never deleted.
 */
export function FieldHarvestPage() {
  const [modal, setModal] = useState<ModalState>({ mode: "closed" });
  const [shownPhoto, setShownPhoto] = useState<ShownPhoto | null>(null);
  const pending = usePendingWeighings();

  const allocations = api.useQuery("get", "/field/allocations");

  // Once loaded, the list stays on screen when the connection drops (a failed refresh keeps the old data).
  if (allocations.data === undefined) {
    if (allocations.error) {
      return <Alert type="error" title={getErrorMessage(allocations.error)} />;
    }
    return <Spin style={{ display: "block", margin: "48px auto" }} />;
  }

  const list = allocations.data;
  if (list.length === 0) {
    return (
      <>
        <PendingWeighings allocations={list} />
        <Empty description="Nothing is planned for your hub yet." />
      </>
    );
  }

  const openDate = list[0].cycleOpenDate;

  return (
    <>
      <PendingWeighings allocations={list} />

      {openDate !== null && (
        <Typography.Paragraph type="secondary">Week opened {formatDate(openDate)}</Typography.Paragraph>
      )}

      <Flex vertical gap={16}>
        {groupByFarmer(list).map((group) => (
          <Card
            key={group.farmerId}
            title={group.farmerName}
            extra={group.farmerPhoneNumber && <a href={`tel:${group.farmerPhoneNumber}`}>{group.farmerPhoneNumber}</a>}
            styles={{ body: { padding: 0 } }}
          >
            {group.allocations.map((allocation, index) => (
              <div
                key={allocation.id}
                style={{ padding: 16, borderTop: index > 0 ? `1px solid ${colors.borderLight}` : undefined }}
              >
                <Flex justify="space-between" align="flex-start" gap={12}>
                  <div>
                    <div style={{ fontWeight: 600, fontSize: 16 }}>
                      {allocation.productNameBn} · {allocation.productNameEn}
                    </div>
                    <Typography.Text type="secondary">
                      Asked for {allocation.quantity} {allocation.unit}
                    </Typography.Text>
                  </div>
                  <Button type="primary" size="large" onClick={() => setModal({ mode: "open", allocation, replaces: null })}>
                    Weigh
                  </Button>
                </Flex>

                <Space size={4} wrap style={{ marginTop: 8 }}>
                  <Tag color={gradeColors.A}>A {allocation.harvestedGradeA}</Tag>
                  <Tag color={gradeColors.B}>B {allocation.harvestedGradeB}</Tag>
                  <Tag color={gradeColors.Reject}>Reject {allocation.rejected}</Tag>
                  <Typography.Text strong>Farmer earns {formatTaka(allocation.farmerAmount)}</Typography.Text>
                </Space>

                {allocation.harvestLogs.map((log) => (
                  <Flex
                    key={log.id}
                    className="harvest-log"
                    justify="space-between"
                    align="center"
                    gap={8}
                    style={{ marginTop: 8, opacity: log.isReplaced ? 0.5 : 1 }}
                  >
                    <Space size={6} wrap>
                      <Tag color={gradeColors[log.grade]}>{log.grade}</Tag>
                      <span style={{ textDecoration: log.isReplaced ? "line-through" : undefined }}>
                        {log.quantity} {allocation.unit}
                      </span>
                      <Typography.Text type="secondary">{formatDateTime(log.loggedAt)}</Typography.Text>
                      {log.isReplaced && <Typography.Text type="secondary">(corrected)</Typography.Text>}
                      {log.note && <Typography.Text italic>{log.note}</Typography.Text>}
                    </Space>
                    <Space size={4}>
                      {log.hasPhoto && (
                        <Button
                          size="small"
                          type="link"
                          onClick={() => setShownPhoto({ allocationId: allocation.id, harvestLogId: log.id })}
                        >
                          View
                        </Button>
                      )}
                      {!log.isReplaced && (
                        <HarvestPhotoButton allocationId={allocation.id} harvestLogId={log.id} hasPhoto={log.hasPhoto} />
                      )}
                      {!log.isReplaced && (
                        <Button size="small" onClick={() => setModal({ mode: "open", allocation, replaces: log })}>
                          Correct
                        </Button>
                      )}
                    </Space>
                  </Flex>
                ))}

                {/* Weighings saved on the phone that haven't reached the server yet: not in the totals above. */}
                {pending
                  .filter((weighing) => weighing.allocationId === allocation.id && weighing.error === null)
                  .map((weighing) => (
                    <Flex
                      key={weighing.id}
                      className="pending-weighing"
                      justify="space-between"
                      align="center"
                      gap={8}
                      style={{ marginTop: 8 }}
                    >
                      <Space size={6} wrap>
                        <Tag color={gradeColors[weighing.grade]}>{weighing.grade}</Tag>
                        <span>
                          {weighing.quantity} {allocation.unit}
                        </span>
                        <Tag icon={<CloudUploadOutlined />}>Not sent yet</Tag>
                        {weighing.replacesHarvestLogId !== null && <Typography.Text type="secondary">(correction)</Typography.Text>}
                      </Space>
                      <Button size="small" danger type="text" onClick={() => discardPendingWeighing(weighing.id)}>
                        Discard
                      </Button>
                    </Flex>
                  ))}
              </div>
            ))}
          </Card>
        ))}
      </Flex>

      {modal.mode === "open" && (
        <LogHarvestModal allocation={modal.allocation} replaces={modal.replaces} onClose={() => setModal({ mode: "closed" })} />
      )}

      {shownPhoto !== null && (
        <HarvestPhotoModal
          allocationId={shownPhoto.allocationId}
          harvestLogId={shownPhoto.harvestLogId}
          source="field"
          onClose={() => setShownPhoto(null)}
        />
      )}
    </>
  );
}
