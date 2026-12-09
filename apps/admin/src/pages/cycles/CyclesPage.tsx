import { ThunderboltOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Popconfirm, Select, Space, Table, Tag } from "antd";
import { useState } from "react";
import { useNavigate } from "react-router";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { PageHeader } from "../../layout/PageHeader";
import { formatDate, formatDateTime } from "../../common/format";
import { cycleStatusColors, cycleStatuses, nextStatus } from "./cycleStatus";

type Cycle = Schema<"CycleDto">;
type CycleStatus = Schema<"CycleStatus">;

/** Every weekly cycle, newest first. Ops move a cycle to its next step by hand until the later modules do it. */
export function CyclesPage() {
  const { message } = App.useApp();
  const navigate = useNavigate();
  const [scheduleId, setScheduleId] = useState<string | undefined>(undefined);
  const [status, setStatus] = useState<CycleStatus | undefined>(undefined);

  const schedules = api.useQuery("get", "/admin/cycle-schedules");
  const cycles = api.useQuery("get", "/admin/cycles", { params: { query: { scheduleId, status } } });

  const advance = api.useMutation("post", "/admin/cycles/{cycleId}/advance");
  const runJobs = api.useMutation("post", "/admin/cycles/run-jobs");

  async function reloadCycles() {
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/cycles"] });
    await queryClient.invalidateQueries({ queryKey: ["get", "/cycles/current"] });
  }

  async function advanceCycle(cycle: Cycle) {
    try {
      const updated = await advance.mutateAsync({ params: { path: { cycleId: cycle.id } } });
      message.success(`Cycle moved to ${updated.status}`);
    } catch (error) {
      message.error(getErrorMessage(error));
    }
    await reloadCycles();
  }

  async function runJobsNow() {
    try {
      const result = await runJobs.mutateAsync({});
      message.success(`${result.cyclesOpened} cycle(s) opened, ${result.cyclesLocked} locked`);
    } catch (error) {
      message.error(getErrorMessage(error));
    }
    await reloadCycles();
  }

  return (
    <>
      <PageHeader
        title="Cycles"
        description="Each week's ordering round: open for orders, locked at cut-off, then harvested and delivered."
        extra={
          <Popconfirm
            title="Run the cycle jobs now?"
            description="Locks cycles past their cut-off and opens due ones, even if the automatic jobs are switched off."
            onConfirm={runJobsNow}
          >
            <Button icon={<ThunderboltOutlined />} loading={runJobs.isPending}>
              Run jobs now
            </Button>
          </Popconfirm>
        }
      />

      <Space style={{ marginBottom: 16 }} wrap>
        <Select
          placeholder="All schedules"
          allowClear
          style={{ width: 200 }}
          value={scheduleId}
          onChange={setScheduleId}
          options={schedules.data?.map((s) => ({ value: s.id, label: s.name }))}
        />
        <Select
          placeholder="All statuses"
          allowClear
          style={{ width: 200 }}
          value={status}
          onChange={setStatus}
          options={cycleStatuses.map((s) => ({ value: s, label: s }))}
        />
      </Space>

      {cycles.error && <Alert type="error" title={getErrorMessage(cycles.error)} style={{ marginBottom: 16 }} />}

      <Table<Cycle>
        rowKey="id"
        loading={cycles.isLoading}
        dataSource={cycles.data}
        pagination={{ pageSize: 25, hideOnSinglePage: true }}
        columns={[
          { title: "Schedule", dataIndex: "scheduleName" },
          { title: "Opened", render: (_, cycle) => formatDateTime(cycle.opensAt) },
          { title: "Cut-off", render: (_, cycle) => formatDateTime(cycle.cutoffAt) },
          { title: "Harvest", render: (_, cycle) => formatDate(cycle.harvestDate) },
          { title: "Delivery", render: (_, cycle) => formatDate(cycle.deliveryDate) },
          {
            title: "Status",
            render: (_, cycle) => <Tag color={cycleStatusColors[cycle.status]}>{cycle.status}</Tag>,
          },
          {
            title: "",
            width: 250,
            render: (_, cycle) => {
              const next = nextStatus(cycle.status);
              return (
                <Space>
                  <Button size="small" onClick={() => navigate(`/admin/price-lists?cycleId=${cycle.id}`)}>
                    Prices
                  </Button>
                  {next !== null && (
                    <Popconfirm title={`Move this cycle to ${next}?`} onConfirm={() => advanceCycle(cycle)}>
                      <Button size="small">Move to {next}</Button>
                    </Popconfirm>
                  )}
                </Space>
              );
            },
          },
        ]}
      />
    </>
  );
}