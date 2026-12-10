import type { Schema } from "@fosolhat/api-client";
import { App, Form, Input, InputNumber, Modal } from "antd";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";

type FarmBox = Schema<"FarmBoxDto">;

interface FarmBoxFormValues {
  nameEn: string;
  nameBn: string;
  descriptionEn?: string;
  descriptionBn?: string;
  approxPrice: number;
}

interface Props {
  /** The box to edit, or null to create a new one. */
  farmBox: FarmBox | null;
  onClose: () => void;
}

/** Creates a farm box, or changes its name, description and target price. */
export function FarmBoxFormModal({ farmBox, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<FarmBoxFormValues>();
  const createBox = api.useMutation("post", "/admin/farm-boxes");
  const updateBox = api.useMutation("put", "/admin/farm-boxes/{farmBoxId}");

  const initialValues: Partial<FarmBoxFormValues> =
    farmBox === null
      ? {}
      : {
          nameEn: farmBox.nameEn,
          nameBn: farmBox.nameBn,
          descriptionEn: farmBox.descriptionEn ?? undefined,
          descriptionBn: farmBox.descriptionBn ?? undefined,
          approxPrice: farmBox.approxPrice,
        };

  async function save(values: FarmBoxFormValues) {
    // Empty description boxes mean "no description": the API wants null, not "".
    const body = {
      ...values,
      descriptionEn: emptyToNull(values.descriptionEn),
      descriptionBn: emptyToNull(values.descriptionBn),
    };

    try {
      if (farmBox === null) {
        await createBox.mutateAsync({ body });
      } else {
        await updateBox.mutateAsync({ params: { path: { farmBoxId: farmBox.id } }, body });
      }
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Farm box saved");
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/farm-boxes"] });
    onClose();
  }

  return (
    <Modal
      open
      title={farmBox === null ? "New farm box" : "Edit farm box"}
      okText="Save"
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={createBox.isPending || updateBox.isPending}
      destroyOnHidden
    >
      <Form<FarmBoxFormValues> form={form} layout="vertical" initialValues={initialValues} onFinish={save}>
        <Form.Item name="nameEn" label="Name (English)" rules={[{ required: true, min: 2, max: 100 }]}>
          <Input autoFocus placeholder="Family vegetable box" />
        </Form.Item>
        <Form.Item name="nameBn" label="Name (Bangla)" rules={[{ required: true, min: 2, max: 100 }]}>
          <Input />
        </Form.Item>
        <Form.Item name="descriptionEn" label="Description (English)" rules={[{ max: 300 }]}>
          <Input.TextArea rows={2} />
        </Form.Item>
        <Form.Item name="descriptionBn" label="Description (Bangla)" rules={[{ max: 300 }]}>
          <Input.TextArea rows={2} />
        </Form.Item>
        <Form.Item
          name="approxPrice"
          label="Approximate price (৳ per week)"
          extra="A target shown to buyers. Each order is priced from that week's price list."
          rules={[{ required: true }]}
        >
          <InputNumber min={1} max={100000} precision={0} style={{ width: 200 }} />
        </Form.Item>
      </Form>
    </Modal>
  );
}

function emptyToNull(value: string | undefined): string | null {
  if (value === undefined || value.trim() === "") {
    return null;
  }
  return value;
}
