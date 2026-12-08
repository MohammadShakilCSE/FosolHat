import type { Schema } from "@fosolhat/api-client";
import { App, Form, InputNumber, Modal, Switch, Typography } from "antd";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";

type Setting = Schema<"SettingDto">;

interface Props {
  setting: Setting;
  onClose: () => void;
}

// The API sends and receives every value as text: "true"/"false" or "5". The form uses real types.
interface SettingForm {
  booleanValue?: boolean;
  integerValue?: number;
}

export function SettingFormModal({ setting, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<SettingForm>();
  const updateSetting = api.useMutation("put", "/admin/settings/{key}");

  const isBoolean = setting.type === "Boolean";

  async function save(values: SettingForm) {
    const value = isBoolean ? String(values.booleanValue) : String(values.integerValue);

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

  const initialValues: SettingForm = isBoolean
    ? { booleanValue: setting.value === "true" }
    : { integerValue: Number(setting.value) };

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
      <Form<SettingForm> form={form} layout="vertical" initialValues={initialValues} onFinish={save}>
        {isBoolean ? (
          <Form.Item name="booleanValue" label="On" valuePropName="checked">
            <Switch />
          </Form.Item>
        ) : (
          <Form.Item
            name="integerValue"
            label={`Value (${setting.minimum ?? "no minimum"} to ${setting.maximum ?? "no maximum"})`}
            rules={[{ required: true }]}
          >
            <InputNumber min={setting.minimum ?? undefined} max={setting.maximum ?? undefined} precision={0} autoFocus />
          </Form.Item>
        )}
      </Form>
    </Modal>
  );
}