import type { Schema } from "@fosolhat/api-client";
import { App, Col, Form, Input, Modal, Row, Select, TimePicker } from "antd";
import type { Dayjs } from "dayjs";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { parseTime, weekDays } from "../../common/format";

type CycleSchedule = Schema<"CycleScheduleDto">;
type DayOfWeek = Schema<"DayOfWeek">;

// The form keeps times as Dayjs (what TimePicker uses); the API wants "HH:mm".
interface ScheduleForm {
  name: string;
  openDay: DayOfWeek;
  openTime: Dayjs;
  cutoffDay: DayOfWeek;
  cutoffTime: Dayjs;
  harvestDay: DayOfWeek;
  deliveryDay: DayOfWeek;
}

interface Props {
  /** null = create a new schedule. */
  schedule: CycleSchedule | null;
  onClose: () => void;
}

const dayOptions = weekDays.map((day) => ({ value: day, label: day }));

export function CycleScheduleFormModal({ schedule, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<ScheduleForm>();

  const createSchedule = api.useMutation("post", "/admin/cycle-schedules");
  const updateSchedule = api.useMutation("put", "/admin/cycle-schedules/{scheduleId}");

  const initialValues: Partial<ScheduleForm> =
    schedule === null
      ? { openDay: "Saturday", openTime: parseTime("00:00:00"), cutoffDay: "Tuesday", cutoffTime: parseTime("22:00:00"), harvestDay: "Thursday", deliveryDay: "Friday" }
      : { ...schedule, openTime: parseTime(schedule.openTime), cutoffTime: parseTime(schedule.cutoffTime) };

  async function save(values: ScheduleForm) {
    const body = {
      ...values,
      openTime: values.openTime.format("HH:mm"),
      cutoffTime: values.cutoffTime.format("HH:mm"),
    };

    try {
      if (schedule === null) {
        await createSchedule.mutateAsync({ body });
      } else {
        await updateSchedule.mutateAsync({ params: { path: { scheduleId: schedule.id } }, body });
      }
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Schedule saved");
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/cycle-schedules"] });
    onClose();
  }

  return (
    <Modal
      open
      title={schedule === null ? "New cycle schedule" : "Edit cycle schedule"}
      okText="Save"
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={createSchedule.isPending || updateSchedule.isPending}
      destroyOnHidden
    >
      <Form<ScheduleForm> form={form} layout="vertical" initialValues={initialValues} onFinish={save}>
        <Form.Item name="name" label="Name" rules={[{ required: true, max: 50 }]}>
          <Input placeholder="Main" autoFocus />
        </Form.Item>
        <Row gutter={16}>
          <Col span={12}>
            <Form.Item name="openDay" label="Ordering opens on" rules={[{ required: true }]}>
              <Select options={dayOptions} />
            </Form.Item>
          </Col>
          <Col span={12}>
            <Form.Item name="openTime" label="at" rules={[{ required: true }]}>
              <TimePicker format="HH:mm" minuteStep={5} style={{ width: "100%" }} />
            </Form.Item>
          </Col>
          <Col span={12}>
            <Form.Item name="cutoffDay" label="Cut-off on" rules={[{ required: true }]}>
              <Select options={dayOptions} />
            </Form.Item>
          </Col>
          <Col span={12}>
            <Form.Item name="cutoffTime" label="at" rules={[{ required: true }]}>
              <TimePicker format="HH:mm" minuteStep={5} style={{ width: "100%" }} />
            </Form.Item>
          </Col>
          <Col span={12}>
            <Form.Item name="harvestDay" label="Harvest on" rules={[{ required: true }]}>
              <Select options={dayOptions} />
            </Form.Item>
          </Col>
          <Col span={12}>
            <Form.Item name="deliveryDay" label="Delivery on" rules={[{ required: true }]}>
              <Select options={dayOptions} />
            </Form.Item>
          </Col>
        </Row>
      </Form>
    </Modal>
  );
}