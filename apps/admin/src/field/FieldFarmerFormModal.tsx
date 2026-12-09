import type { Schema } from "@fosolhat/api-client";
import { App, Form, Input, Modal } from "antd";
import { api, queryClient } from "../api";
import { getErrorMessage } from "../common/errors";

type Farmer = Schema<"FarmerDto">;

interface FieldFarmerFormValues {
  name: string;
  phoneNumber: string;
  village: string;
  bkashNumber?: string;
}

interface Props {
  /** The farmer to edit, or null to register a new one. */
  farmer: Farmer | null;
  onClose: () => void;
}

/** Registers a farmer at the agent's hub, or fixes a farmer's details. */
export function FieldFarmerFormModal({ farmer, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<FieldFarmerFormValues>();
  const createFarmer = api.useMutation("post", "/field/farmers");
  const updateFarmer = api.useMutation("put", "/field/farmers/{farmerId}");

  const initialValues: Partial<FieldFarmerFormValues> =
    farmer === null
      ? {}
      : {
          name: farmer.name,
          phoneNumber: farmer.phoneNumber,
          village: farmer.village,
          bkashNumber: farmer.bkashNumber ?? undefined,
        };

  async function save(values: FieldFarmerFormValues) {
    // An empty bKash box means "paid in cash": the API wants null, not "".
    const bkashNumber = values.bkashNumber !== undefined && values.bkashNumber.trim() !== "" ? values.bkashNumber : null;
    const body = { ...values, bkashNumber };

    try {
      if (farmer === null) {
        await createFarmer.mutateAsync({ body });
      } else {
        await updateFarmer.mutateAsync({ params: { path: { farmerId: farmer.id } }, body });
      }
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Farmer saved");
    await queryClient.invalidateQueries({ queryKey: ["get", "/field/farmers"] });
    onClose();
  }

  return (
    <Modal
      open
      title={farmer === null ? "Register farmer" : "Edit farmer"}
      okText="Save"
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={createFarmer.isPending || updateFarmer.isPending}
      destroyOnHidden
    >
      <Form<FieldFarmerFormValues> form={form} layout="vertical" initialValues={initialValues} onFinish={save}>
        <Form.Item name="name" label="Name" rules={[{ required: true, min: 2, max: 150 }]}>
          <Input size="large" autoFocus />
        </Form.Item>
        <Form.Item name="phoneNumber" label="Mobile number" rules={[{ required: true }]}>
          <Input size="large" placeholder="01712345678" inputMode="tel" />
        </Form.Item>
        <Form.Item name="village" label="Village" rules={[{ required: true, min: 2, max: 150 }]}>
          <Input size="large" />
        </Form.Item>
        <Form.Item name="bkashNumber" label="bKash number" extra="For payouts. Leave empty if paid in cash.">
          <Input size="large" placeholder="01712345678" inputMode="tel" />
        </Form.Item>
      </Form>
    </Modal>
  );
}
