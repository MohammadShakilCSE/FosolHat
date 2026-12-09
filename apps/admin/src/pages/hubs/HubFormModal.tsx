import type { Schema } from "@fosolhat/api-client";
import { App, Form, Input, Modal } from "antd";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";

type Hub = Schema<"HubDto">;
type SaveHubRequest = Schema<"SaveHubRequest">;

interface Props {
  /** The hub to edit, or null to create a new one. */
  hub: Hub | null;
  onClose: () => void;
}

/** Creates a hub, or changes a hub's name and area. */
export function HubFormModal({ hub, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<SaveHubRequest>();
  const createHub = api.useMutation("post", "/admin/hubs");
  const updateHub = api.useMutation("put", "/admin/hubs/{hubId}");

  async function save(values: SaveHubRequest) {
    try {
      if (hub === null) {
        await createHub.mutateAsync({ body: values });
      } else {
        await updateHub.mutateAsync({ params: { path: { hubId: hub.id } }, body: values });
      }
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Hub saved");
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/hubs"] });
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/hubs/{hubId}"] });
    onClose();
  }

  return (
    <Modal
      open
      title={hub === null ? "New hub" : "Edit hub"}
      okText="Save"
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={createHub.isPending || updateHub.isPending}
      destroyOnHidden
    >
      <Form<SaveHubRequest> form={form} layout="vertical" initialValues={hub ?? undefined} onFinish={save}>
        <Form.Item name="name" label="Name" rules={[{ required: true, min: 2, max: 100 }]}>
          <Input autoFocus placeholder="Savar hub" />
        </Form.Item>
        <Form.Item name="area" label="Area" extra="Village, upazila and district" rules={[{ required: true, min: 2, max: 200 }]}>
          <Input placeholder="Bhakurta, Savar, Dhaka" />
        </Form.Item>
      </Form>
    </Modal>
  );
}
