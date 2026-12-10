import type { Schema } from "@fosolhat/api-client";
import { App, Descriptions, Form, Input, InputNumber, Modal, Segmented } from "antd";
import { useState } from "react";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatTaka } from "../../common/format";
import { complaintReasonLabels } from "./complaintLabels";

type Complaint = Schema<"ComplaintDto">;

interface ResolveFormValues {
  amount?: number;
  note?: string;
}

interface Props {
  complaint: Complaint;
  onClose: () => void;
}

/** Credits money back to the buyer's wallet (up to what the bad produce cost), or rejects with a note the buyer sees. */
export function ResolveComplaintModal({ complaint, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<ResolveFormValues>();
  const [decision, setDecision] = useState<"credit" | "reject">("credit");
  const credit = api.useMutation("post", "/admin/complaints/{complaintId}/credit");
  const reject = api.useMutation("post", "/admin/complaints/{complaintId}/reject");

  async function save(values: ResolveFormValues) {
    const path = { complaintId: complaint.id };
    try {
      if (decision === "credit") {
        await credit.mutateAsync({ params: { path }, body: { amount: values.amount ?? 0, note: values.note?.trim() || null } });
      } else {
        await reject.mutateAsync({ params: { path }, body: { note: values.note?.trim() ?? "" } });
      }
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success(decision === "credit" ? "Credited: the wallet is updated within a minute" : "Complaint rejected");
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/complaints"] });
    onClose();
  }

  return (
    <Modal
      open
      title="Resolve complaint"
      okText={decision === "credit" ? "Credit" : "Reject"}
      okButtonProps={{ danger: decision === "reject" }}
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={credit.isPending || reject.isPending}
      destroyOnHidden
    >
      <Descriptions
        size="small"
        column={1}
        style={{ marginBottom: 16 }}
        items={[
          { label: "Buyer", children: complaint.organizationName ?? "Unknown buyer" },
          {
            label: "Product",
            children: `${complaint.productNameEn}: ${complaint.quantity} ${complaint.unit} · ${complaintReasonLabels[complaint.reason]}`,
          },
          { label: "Claimed", children: formatTaka(complaint.claimedAmount) },
          ...(complaint.description ? [{ label: "Buyer says", children: complaint.description }] : []),
        ]}
      />

      <Segmented<"credit" | "reject">
        block
        value={decision}
        onChange={setDecision}
        options={[
          { value: "credit", label: "Credit the wallet" },
          { value: "reject", label: "Reject" },
        ]}
        style={{ marginBottom: 16 }}
      />

      <Form<ResolveFormValues> form={form} layout="vertical" initialValues={{ amount: complaint.claimedAmount }} onFinish={save}>
        {decision === "credit" && (
          <Form.Item
            name="amount"
            label="Credit (৳)"
            extra={`At most ${formatTaka(complaint.claimedAmount)}.`}
            rules={[{ required: true, message: "Enter the amount" }]}
          >
            <InputNumber min={0.01} max={complaint.claimedAmount} precision={2} style={{ width: "100%" }} />
          </Form.Item>
        )}
        <Form.Item
          name="note"
          label={decision === "credit" ? "Note to the buyer (optional)" : "Why (the buyer sees this)"}
          rules={decision === "reject" ? [{ required: true, whitespace: true, min: 2, message: "Tell the buyer why" }] : []}
        >
          <Input.TextArea rows={3} maxLength={500} />
        </Form.Item>
      </Form>
    </Modal>
  );
}
