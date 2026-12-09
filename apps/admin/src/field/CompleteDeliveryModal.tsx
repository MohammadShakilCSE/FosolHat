import type { Schema } from "@fosolhat/api-client";
import { App, Flex, Form, Input, InputNumber, Modal, Typography } from "antd";
import { api, queryClient } from "../api";
import { getErrorMessage } from "../common/errors";
import { formatTaka } from "../common/format";

type Delivery = Schema<"DeliveryDto">;

interface CompleteFormValues {
  receiverName: string;
  // The accepted quantity per product, keyed by product id.
  accepted: Record<string, number>;
  note?: string;
}

interface Props {
  delivery: Delivery;
  onClose: () => void;
}

/**
 * At the buyer's door: who received it, and how much of each product they accepted (anything refused goes back).
 * Every quantity starts at what was ordered; the buyer pays for the accepted quantities only.
 */
export function CompleteDeliveryModal({ delivery, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<CompleteFormValues>();
  const complete = api.useMutation("post", "/field/deliveries/{deliveryId}/complete");

  // Watched so the total below updates while the driver types.
  const accepted = Form.useWatch("accepted", form);

  const initialAccepted: Record<string, number> = {};
  for (const line of delivery.lines) {
    initialAccepted[line.productId] = line.orderedQuantity;
  }

  let total = 0;
  for (const line of delivery.lines) {
    const quantity = accepted?.[line.productId] ?? line.orderedQuantity;
    total += Math.round(quantity * line.unitPrice * 100) / 100;
  }

  async function save(values: CompleteFormValues) {
    const note = values.note !== undefined && values.note.trim() !== "" ? values.note.trim() : null;
    const lines = delivery.lines.map((line) => ({
      productId: line.productId,
      acceptedQuantity: values.accepted[line.productId] ?? 0,
    }));

    try {
      await complete.mutateAsync({
        params: { path: { deliveryId: delivery.id } },
        body: { receiverName: values.receiverName, lines, note },
      });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Delivered");
    await queryClient.invalidateQueries({ queryKey: ["get", "/field/deliveries"] });
    onClose();
  }

  return (
    <Modal
      open
      title={`Deliver to ${delivery.organizationName}`}
      okText="Delivered"
      okButtonProps={{ size: "large" }}
      cancelButtonProps={{ size: "large" }}
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={complete.isPending}
      destroyOnHidden
    >
      <Form<CompleteFormValues>
        form={form}
        layout="vertical"
        initialValues={{ accepted: initialAccepted }}
        onFinish={save}
      >
        <Typography.Text strong style={{ display: "block", marginBottom: 8 }}>
          Accepted by the buyer
        </Typography.Text>
        {delivery.lines.map((line) => (
          <Flex key={line.productId} justify="space-between" align="center" gap={12} style={{ marginBottom: 8 }}>
            <span>
              {line.productNameBn} · {line.productNameEn}
              <Typography.Text type="secondary" style={{ display: "block", fontSize: 12 }}>
                Ordered {line.orderedQuantity} {line.unit}
              </Typography.Text>
            </span>
            <Form.Item
              name={["accepted", line.productId]}
              rules={[{ required: true, message: "Required" }]}
              style={{ marginBottom: 0 }}
            >
              <InputNumber
                size="large"
                min={0}
                max={line.orderedQuantity}
                precision={line.unit === "Kg" ? undefined : 0}
                inputMode="decimal"
                suffix={line.unit}
                style={{ width: 140 }}
              />
            </Form.Item>
          </Flex>
        ))}

        <Typography.Paragraph style={{ marginTop: 12 }}>
          Buyer pays <strong>{formatTaka(total)}</strong>
        </Typography.Paragraph>

        <Form.Item name="receiverName" label="Received by" rules={[{ required: true, min: 2, max: 100 }]}>
          <Input size="large" placeholder="Name of the person who signed" />
        </Form.Item>
        <Form.Item name="note" label="Note" rules={[{ max: 300 }]}>
          <Input.TextArea rows={2} placeholder="Optional, e.g. why something was refused" />
        </Form.Item>
      </Form>
    </Modal>
  );
}
