import type { Schema } from "@fosolhat/api-client";
import { App, Form, Input, Modal, Select } from "antd";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { organizationTypes } from "./organizationTypes";

type Organization = Schema<"OrganizationDto">;
type SaveOrganizationRequest = Schema<"SaveOrganizationRequest">;

interface Props {
  organization: Organization;
  onClose: () => void;
}

/** Corrects an organization's details (name, type, contact phone, address, area). Buyers set these up themselves. */
export function OrganizationFormModal({ organization, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<SaveOrganizationRequest>();
  const updateOrganization = api.useMutation("put", "/admin/organizations/{organizationId}");

  async function save(values: SaveOrganizationRequest) {
    try {
      await updateOrganization.mutateAsync({ params: { path: { organizationId: organization.id } }, body: values });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Organization saved");
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/organizations"] });
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/organizations/{organizationId}"] });
    onClose();
  }

  return (
    <Modal
      open
      title="Edit organization"
      okText="Save"
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={updateOrganization.isPending}
      destroyOnHidden
    >
      <Form<SaveOrganizationRequest> form={form} layout="vertical" initialValues={organization} onFinish={save}>
        <Form.Item name="name" label="Name" rules={[{ required: true, min: 2, max: 150 }]}>
          <Input autoFocus />
        </Form.Item>
        <Form.Item name="type" label="Type" rules={[{ required: true }]}>
          <Select options={organizationTypes.map((t) => ({ value: t, label: t }))} />
        </Form.Item>
        <Form.Item name="contactPhone" label="Contact phone" rules={[{ required: true }]}>
          <Input placeholder="01712345678" />
        </Form.Item>
        <Form.Item name="deliveryAddress" label="Delivery address" rules={[{ required: true, min: 5, max: 500 }]}>
          <Input.TextArea rows={3} />
        </Form.Item>
        <Form.Item name="area" label="Area" rules={[{ required: true, min: 2, max: 100 }]}>
          <Input placeholder="Gulshan" />
        </Form.Item>
      </Form>
    </Modal>
  );
}
