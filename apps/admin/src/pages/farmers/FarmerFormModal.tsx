import type { Schema } from "@fosolhat/api-client";
import { App, Form, Input, Modal, Select } from "antd";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";

type Farmer = Schema<"FarmerDto">;
type Hub = Schema<"HubDto">;

interface FarmerFormValues {
  hubId: string;
  name: string;
  phoneNumber: string;
  village: string;
  bkashNumber?: string;
}

interface Props {
  /** The farmer to edit, or null to register a new one. */
  farmer: Farmer | null;
  hubs: Hub[];
  /** The hub chosen in the page's filter, used as the default for a new farmer. */
  defaultHubId: string | undefined;
  onClose: () => void;
}

/** Registers a farmer, or changes a farmer's details (a different hub moves them there). */
export function FarmerFormModal({ farmer, hubs, defaultHubId, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<FarmerFormValues>();
  const createFarmer = api.useMutation("post", "/admin/farmers");
  const updateFarmer = api.useMutation("put", "/admin/farmers/{farmerId}");

  const initialValues: Partial<FarmerFormValues> =
    farmer === null
      ? { hubId: defaultHubId }
      : {
          hubId: farmer.hubId,
          name: farmer.name,
          phoneNumber: farmer.phoneNumber,
          village: farmer.village,
          bkashNumber: farmer.bkashNumber ?? undefined,
        };

  async function save(values: FarmerFormValues) {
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
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/farmers"] });
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/hubs"] });
    onClose();
  }

  // Closed hubs can't take new farmers, but a farmer already at one keeps it in the list.
  const hubOptions = hubs
    .filter((hub) => hub.isActive || hub.id === farmer?.hubId)
    .map((hub) => ({ value: hub.id, label: hub.name }));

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
      <Form<FarmerFormValues> form={form} layout="vertical" initialValues={initialValues} onFinish={save}>
        <Form.Item name="hubId" label="Hub" rules={[{ required: true }]}>
          <Select options={hubOptions} placeholder="Choose a hub" />
        </Form.Item>
        <Form.Item name="name" label="Name" rules={[{ required: true, min: 2, max: 150 }]}>
          <Input autoFocus />
        </Form.Item>
        <Form.Item name="phoneNumber" label="Mobile number" extra="For SMS. One farmer per number." rules={[{ required: true }]}>
          <Input placeholder="01712345678" />
        </Form.Item>
        <Form.Item name="village" label="Village" rules={[{ required: true, min: 2, max: 150 }]}>
          <Input />
        </Form.Item>
        <Form.Item name="bkashNumber" label="bKash number" extra="For payouts. Leave empty if paid in cash.">
          <Input placeholder="01712345678" />
        </Form.Item>
      </Form>
    </Modal>
  );
}
