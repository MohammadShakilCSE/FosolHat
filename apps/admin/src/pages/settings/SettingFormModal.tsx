import type { Schema } from "@fosolhat/api-client";
import { App, Form, InputNumber, Modal, Typography } from "antd";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";

type Setting = Schema<"SettingDto">;

interface Props {
  /** A number setting; on/off settings are switched straight from the list. */
  setting: Setting;
  onClose: () => void;
}

interface SettingForm {
  value: number;
}

/** Changes a number setting within its allowed range. */
export function SettingFormModal({ setting, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<SettingForm>();
  const updateSetting = api.useMutation("put", "/admin/settings/{key}");

  async function save(values: SettingForm) {
    // The API sends and receives every value as text, e.g. "5".
    const value = String(values.value);

    try {
      await updateSetting.mutateAsync({ params: { path: { key: setting.key } }, body: { value } });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success(`${setting.key} changed to ${value}`);
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/settings"] });
    onClose();
  }

  return (
    <Modal
      open
      title={setting.key}
      okText="Save"
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={updateSetting.isPending}
      destroyOnHidden
    >
      <Typography.Paragraph type="secondary">{setting.description}</Typography.Paragraph>
      <Form<SettingForm> form={form} layout="vertical" initialValues={{ value: Number(setting.value) }} onFinish={save}>
        <Form.Item
          name="value"
          label={`Value (${setting.minimum ?? "no minimum"} to ${setting.maximum ?? "no maximum"}; default ${setting.defaultValue})`}
          rules={[{ required: true }]}
        >
          <InputNumber min={setting.minimum ?? undefined} max={setting.maximum ?? undefined} precision={0} autoFocus />
        </Form.Item>
      </Form>
    </Modal>
  );
}
