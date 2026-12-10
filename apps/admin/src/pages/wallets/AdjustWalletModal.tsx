import { App, Form, Input, InputNumber, Modal, Typography } from "antd";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";

interface AdjustFormValues {
  amount: number;
  reason: string;
}

interface Props {
  organizationId: string;
  organizationName: string | null;
  onClose: () => void;
}

/** Corrects a wallet by hand: a positive amount adds money (e.g. a refund for bad produce), a negative one takes it away. */
export function AdjustWalletModal({ organizationId, organizationName, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<AdjustFormValues>();
  const adjust = api.useMutation("post", "/admin/wallets/{organizationId}/adjustments");

  async function save(values: AdjustFormValues) {
    try {
      await adjust.mutateAsync({
        params: { path: { organizationId } },
        body: { amount: values.amount, reason: values.reason.trim() },
      });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Wallet adjusted");
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/wallets"] });
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/wallets/{organizationId}"] });
    onClose();
  }

  return (
    <Modal
      open
      title="Adjust wallet"
      okText="Save"
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={adjust.isPending}
      destroyOnHidden
    >
      <Typography.Paragraph>
        <strong>{organizationName ?? "Unknown buyer"}</strong>
      </Typography.Paragraph>
      <Form<AdjustFormValues> form={form} layout="vertical" onFinish={save}>
        <Form.Item
          name="amount"
          label="Amount (৳)"
          extra="Positive adds money to the wallet (e.g. a refund), negative takes it away."
          rules={[
            { required: true, message: "Enter the amount" },
            {
              validator: (_, value) =>
                value === 0 ? Promise.reject(new Error("The amount can't be 0")) : Promise.resolve(),
            },
          ]}
        >
          <InputNumber min={-10_000_000} max={10_000_000} precision={2} style={{ width: "100%" }} />
        </Form.Item>
        <Form.Item
          name="reason"
          label="Reason"
          extra="The buyer sees this in their wallet history."
          rules={[
            { required: true, whitespace: true, message: "Enter the reason" },
            { min: 2, message: "At least 2 characters" },
          ]}
        >
          <Input maxLength={200} />
        </Form.Item>
      </Form>
    </Modal>
  );
}
