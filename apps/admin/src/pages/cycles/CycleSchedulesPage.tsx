import { PlusOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Flex, Space, Table, Tag, Typography } from "antd";
import { useState } from "react";
import { api, queryClient } from "../../api";
import { isAdmin, useSession } from "../../auth/session";
import { getErrorMessage } from "../../common/errors";
import { formatTime } from "../../common/format";
import { CycleScheduleFormModal } from "./CycleScheduleFormModal";

type CycleSchedule = Schema<"CycleScheduleDto">;

/** The weekly timetables that create cycles. Ops can look; only Admins can change them (the API checks too). */
export function CycleSchedulesPage() {
  const { message } = App.useApp();
  const canEdit = isAdmin(useSession());
  const [editing, setEditing] = useState<CycleSchedule | null | undefined>(undefined);

  const schedules = api.useQuery("get", "/admin/cycle-schedules");
  const deactivate = api.useMutation("post", "/admin/cycle-schedules/{scheduleId}/deactivate");
  const activate = api.useMutation("post", "/admin/cycle-schedules/{scheduleId}/activate");

  async function setActive(schedule: CycleSchedule, active: boolean) {
    const request = { params: { path: { scheduleId: schedule.id } } };
    try {
      if (active) {
        await activate.mutateAsync(request);
      } else {
        await deactivate.mutateAsync(request);
      }
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/cycle-schedules"] });
  }

  return (
    <>
      <Flex justify="space-between" align="center">
        <Typography.Title level={3}>Cycle schedules</Typography.Title>
        {canEdit && (
          <Button type="primary" icon={<PlusOutlined />} onClick={() => setEditing(null)}>
            New schedule
          </Button>
        )}
      </Flex>
      <Typography.Paragraph type="secondary">
        All days and times are Bangladesh time. A change applies to cycles created after it; open cycles keep their dates.
      </Typography.Paragraph>

      {schedules.error && <Alert type="error" title={getErrorMessage(schedules.error)} style={{ marginBottom: 16 }} />}

      <Table<CycleSchedule>
        rowKey="id"
        loading={schedules.isLoading}
        dataSource={schedules.data}
        pagination={false}
        columns={[
          { title: "Name", dataIndex: "name" },
          { title: "Opens", render: (_, s) => `${s.openDay} ${formatTime(s.openTime)}` },
          { title: "Cut-off", render: (_, s) => `${s.cutoffDay} ${formatTime(s.cutoffTime)}` },
          { title: "Harvest", dataIndex: "harvestDay" },
          { title: "Delivery", dataIndex: "deliveryDay" },
          {
            title: "Status",
            render: (_, s) => (s.isActive ? <Tag color="green">Active</Tag> : <Tag>Inactive</Tag>),
          },
          {
            title: "",
            width: 190,
            render: (_, s) =>
              canEdit && (
                <Space>
                  <Button size="small" onClick={() => setEditing(s)}>
                    Edit
                  </Button>
                  <Button size="small" onClick={() => setActive(s, !s.isActive)}>
                    {s.isActive ? "Deactivate" : "Activate"}
                  </Button>
                </Space>
              ),
          },
        ]}
      />

      {editing !== undefined && <CycleScheduleFormModal schedule={editing} onClose={() => setEditing(undefined)} />}
    </>
  );
}