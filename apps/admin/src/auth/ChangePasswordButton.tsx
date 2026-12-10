import { KeyOutlined } from "@ant-design/icons";
import { App, Button, Form, Input, Modal, Tooltip } from "antd";
import { useState } from "react";
import { fetchClient } from "../api";
import { getErrorMessage } from "../common/errors";
import { saveSession } from "./session";

interface ChangePasswordForm {
  currentPassword: string;
  newPassword: string;
}

interface ChangePasswordButtonProps {
  /** Icon only, for the narrow field-app header. */
  compact?: boolean;
}

/**
 * "Change password" in the header: current password and a new one. The API logs out every other device and returns
 * new tokens for this one, which replace the stored session.
 */
export function ChangePasswordButton({ compact = false }: ChangePasswordButtonProps) {
  const { message } = App.useApp();
  const [open, setOpen] = useState(false);
  const [busy, setBusy] = useState(false);
  const [form] = Form.useForm<ChangePasswordForm>();

  async function save(values: ChangePasswordForm) {
    setBusy(true);
    const { data, error } = await fetchClient.POST("/auth/password/change", { body: values });
    setBusy(false);

    if (error) {
      message.error(getErrorMessage(error));
      return;
    }

    saveSession(data);
    setOpen(false);
    form.resetFields();
    message.success("Password changed. Your other devices have been logged out.");
  }

  return (
    <>
      {compact ? (
        <Tooltip title="Change password">
          <Button icon={<KeyOutlined />} aria-label="Change password" onClick={() => setOpen(true)} />
        </Tooltip>
      ) : (
        <Button icon={<KeyOutlined />} onClick={() => setOpen(true)}>
          Change password
        </Button>
      )}
      <Modal
        title="Change password"
        open={open}
        onCancel={() => setOpen(false)}
        onOk={() => form.submit()}
        okText="Save new password"
        confirmLoading={busy}
        destroyOnHidden
      >
        <Form<ChangePasswordForm> form={form} layout="vertical" onFinish={save} requiredMark={false} preserve={false}>
          <Form.Item name="currentPassword" label="Current password" rules={[{ required: true, message: "Enter your current password" }]}>
            <Input.Password autoFocus autoComplete="current-password" />
          </Form.Item>
          <Form.Item
            name="newPassword"
            label="New password"
            extra="At least 8 characters. Your other devices will be logged out."
            rules={[{ required: true, min: 8, max: 128, message: "Use 8 to 128 characters" }]}
          >
            <Input.Password autoComplete="new-password" />
          </Form.Item>
        </Form>
      </Modal>
    </>
  );
}
