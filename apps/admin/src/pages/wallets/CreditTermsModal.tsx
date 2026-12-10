import type { Schema } from "@fosolhat/api-client";
import { App, Form, InputNumber, Modal, Segmented, Typography } from "antd";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";

type CreditTerms = Schema<"CreditTermsDto">;
type PaymentTerms = Schema<"PaymentTerms">;

interface TermsFormValues {
  terms: PaymentTerms;
  creditLimit: number;
  paymentDays: number;
}

interface Props {
  organizationId: string;
  organizationName: string | null;
  current: CreditTerms;
  onClose: () => void;
}

/**
 * Sets how a buyer pays. Prepaid: they pay before delivery (the default). Credit: they may owe up to the credit limit
 * and get a weekly invoice to pay within the payment days.
 */
export function CreditTermsModal({ organizationId, organizationName, current, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<TermsFormValues>();
  const terms = Form.useWatch("terms", form) ?? current.terms;
  const save = api.useMutation("put", "/admin/wallets/{organizationId}/terms");

  async function submit(values: TermsFormValues) {
    const onCredit = values.terms === "Credit";
    try {
      await save.mutateAsync({
        params: { path: { organizationId } },
        body: {
          terms: values.terms,
          creditLimit: onCredit ? values.creditLimit : 0,
          paymentDays: onCredit ? values.paymentDays : 0,
        },
      });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Credit terms saved");
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/wallets/{organizationId}"] });
    onClose();
  }

  return (
    <Modal
      open
      title="Credit terms"
      okText="Save"
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={save.isPending}
      destroyOnHidden
    >
      <Typography.Paragraph>
        <strong>{organizationName ?? "Unknown buyer"}</strong>
      </Typography.Paragraph>
      <Form<TermsFormValues>
        form={form}
        layout="vertical"
        onFinish={submit}
        initialValues={{
          terms: current.terms,
          // Sensible starting values when switching a prepaid buyer to credit.
          creditLimit: current.terms === "Credit" ? current.creditLimit : 10_000,
          paymentDays: current.terms === "Credit" ? current.paymentDays : 7,
        }}
      >
        <Form.Item name="terms" label="How they pay">
          <Segmented<PaymentTerms>
            options={[
              { value: "Prepaid", label: "Prepaid" },
              { value: "Credit", label: "Credit" },
            ]}
          />
        </Form.Item>

        {terms === "Credit" && (
          <>
            <Form.Item
              name="creditLimit"
              label="Credit limit (৳)"
              extra="The most they may owe. Orders that would go over it are refused."
              rules={[{ required: true, message: "Enter the credit limit" }]}
            >
              <InputNumber min={1} max={1_000_000} precision={2} style={{ width: "100%" }} />
            </Form.Item>
            <Form.Item
              name="paymentDays"
              label="Payment days"
              extra="Days to pay each weekly invoice. While one is overdue they can't add to orders."
              rules={[{ required: true, message: "Enter the payment days" }]}
            >
              <InputNumber min={1} max={60} precision={0} style={{ width: "100%" }} />
            </Form.Item>
          </>
        )}
      </Form>
    </Modal>
  );
}
