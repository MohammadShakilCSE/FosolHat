import { App, Form, Input, InputNumber, Modal, Segmented, Select, Typography } from "antd";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";

type TopUpMethod = "Cash" | "Bkash" | "Nagad" | "BankTransfer";

interface TopUpFormValues {
  organizationId: string;
  amount: number;
  method: TopUpMethod;
  reference?: string;
}

interface Props {
  /** The wallet to top up; undefined = choose the buyer in the form. */
  organizationId?: string;
  organizationName?: string | null;
  onClose: () => void;
}

/** Records money a buyer paid us (cash, bKash or bank transfer). It goes into their wallet. */
export function TopUpModal({ organizationId, organizationName, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<TopUpFormValues>();
  const topUp = api.useMutation("post", "/admin/wallets/{organizationId}/top-ups");

  // The buyer list is only needed when no buyer was chosen yet.
  const organizations = api.useQuery("get", "/admin/organizations", {}, { enabled: organizationId === undefined });

  async function save(values: TopUpFormValues) {
    try {
      await topUp.mutateAsync({
        params: { path: { organizationId: values.organizationId } },
        body: { amount: values.amount, method: values.method, reference: values.reference?.trim() || null },
      });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Top-up recorded");
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/wallets"] });
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/wallets/{organizationId}"] });
    onClose();
  }

  return (
    <Modal
      open
      title="Record a top-up"
      okText="Record"
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={topUp.isPending}
      destroyOnHidden
    >
      {organizationId !== undefined && (
        <Typography.Paragraph>
          <strong>{organizationName ?? "Unknown buyer"}</strong>
        </Typography.Paragraph>
      )}
      <Form<TopUpFormValues>
        form={form}
        layout="vertical"
        initialValues={{ organizationId, method: "Bkash" }}
        onFinish={save}
      >
        <Form.Item
          name="organizationId"
          label="Buyer"
          hidden={organizationId !== undefined}
          rules={[{ required: true, message: "Choose the buyer" }]}
        >
          <Select
            showSearch={{ optionFilterProp: "label" }}
            placeholder="Choose the buyer"
            loading={organizations.isLoading}
            options={organizations.data?.map((o) => ({ value: o.id, label: `${o.name} · ${o.area}` }))}
          />
        </Form.Item>
        <Form.Item name="amount" label="Amount (৳)" rules={[{ required: true, message: "Enter the amount" }]}>
          <InputNumber min={0.01} max={10_000_000} precision={2} style={{ width: "100%" }} />
        </Form.Item>
        <Form.Item name="method" label="Paid by">
          <Segmented<TopUpMethod>
            options={[
              { value: "Bkash", label: "bKash" },
              { value: "Nagad", label: "Nagad" },
              { value: "Cash", label: "Cash" },
              { value: "BankTransfer", label: "Bank transfer" },
            ]}
          />
        </Form.Item>
        <Form.Item name="reference" label="Reference" extra="Optional, e.g. the bKash or Nagad transaction id.">
          <Input maxLength={100} />
        </Form.Item>
      </Form>
    </Modal>
  );
}
