import type { Schema } from "@fosolhat/api-client";
import { App, Form, Input, InputNumber, Modal, Segmented, Typography } from "antd";
import { useState } from "react";
import { api, queryClient } from "../api";
import { getErrorMessage } from "../common/errors";
import { addPendingWeighing, isNetworkError, type PendingWeighing } from "./weighingQueue";

type Allocation = Schema<"AllocationDto">;
type HarvestLog = Schema<"HarvestLogDto">;
type HarvestGrade = Schema<"HarvestGrade">;

interface LogHarvestFormValues {
  quantity: number;
  grade: HarvestGrade;
  note?: string;
}

interface Props {
  allocation: Allocation;
  /** The weighing being corrected, or null for a new weighing. */
  replaces: HarvestLog | null;
  onClose: () => void;
}

/** Records one weighing of a farmer's delivery, or the corrected numbers for an earlier weighing. */
export function LogHarvestModal({ allocation, replaces, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<LogHarvestFormValues>();
  const logHarvest = api.useMutation("post", "/field/allocations/{allocationId}/harvest-logs");

  // The id is made here, once per form, so pressing Save twice on a bad connection records the weighing only once:
  // the API ignores a second request with the same id.
  const [logId] = useState(() => crypto.randomUUID());

  const wholeUnitsOnly = allocation.unit !== "Kg";

  async function save(values: LogHarvestFormValues) {
    const note = values.note !== undefined && values.note.trim() !== "" ? values.note.trim() : null;
    const body = { id: logId, quantity: values.quantity, grade: values.grade, replacesHarvestLogId: replaces?.id ?? null, note };

    // No network: don't even try, keep it on the phone.
    if (!navigator.onLine) {
      saveOnPhone(body);
      return;
    }

    try {
      await logHarvest.mutateAsync({ params: { path: { allocationId: allocation.id } }, body });
    } catch (error) {
      // The server couldn't be reached (weak signal): keep it on the phone. Sending it again later is safe because
      // the id stays the same. An answer from the API (a broken rule) is shown, so the agent can fix the numbers.
      if (isNetworkError(error)) {
        saveOnPhone(body);
      } else {
        message.error(getErrorMessage(error));
      }
      return;
    }

    message.success(replaces === null ? "Weighing saved" : "Weighing corrected");
    await queryClient.invalidateQueries({ queryKey: ["get", "/field/allocations"] });
    onClose();
  }

  function saveOnPhone(body: Omit<PendingWeighing, "allocationId" | "savedAt" | "error">) {
    addPendingWeighing({ ...body, allocationId: allocation.id, savedAt: new Date().toISOString(), error: null });
    message.warning("No connection: the weighing is saved on this phone and will be sent automatically.");
    onClose();
  }

  const initialValues: Partial<LogHarvestFormValues> =
    replaces === null ? { grade: "A" } : { quantity: replaces.quantity, grade: replaces.grade };

  return (
    <Modal
      open
      title={replaces === null ? "Weigh" : "Correct weighing"}
      okText="Save"
      okButtonProps={{ size: "large" }}
      cancelButtonProps={{ size: "large" }}
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={logHarvest.isPending}
      destroyOnHidden
    >
      <Typography.Paragraph>
        <strong>{allocation.farmerName}</strong> · {allocation.productNameBn} · {allocation.productNameEn}
      </Typography.Paragraph>

      <Form<LogHarvestFormValues> form={form} layout="vertical" initialValues={initialValues} onFinish={save}>
        <Form.Item
          name="quantity"
          label={`Quantity (${allocation.unit})`}
          extra={wholeUnitsOnly ? "Whole numbers only." : undefined}
          rules={[{ required: true, message: "Enter the weight or count" }]}
        >
          <InputNumber
            size="large"
            min={0.001}
            max={100000}
            precision={wholeUnitsOnly ? 0 : undefined}
            inputMode="decimal"
            autoFocus
            style={{ width: "100%" }}
          />
        </Form.Item>
        <Form.Item name="grade" label="Grade" rules={[{ required: true }]}>
          <Segmented<HarvestGrade> block size="large" options={["A", "B", "Reject"]} />
        </Form.Item>
        <Form.Item name="note" label="Note" rules={[{ max: 300 }]}>
          <Input.TextArea rows={2} placeholder={replaces === null ? "Optional" : "Why it was corrected"} />
        </Form.Item>
      </Form>
    </Modal>
  );
}
