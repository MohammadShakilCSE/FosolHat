import { App, Button, Card, Form, Input, Typography } from "antd";
import { useState } from "react";
import { Navigate } from "react-router";
import { fetchClient } from "../api";
import { getErrorMessage } from "../common/errors";
import { isTeamMember, saveSession, useSession } from "./session";

interface PhoneForm {
  phoneNumber: string;
}

interface CodeForm {
  code: string;
}

/**
 * Login in two steps: 1. phone number → the API sends an SMS code, 2. code → tokens.
 * In Development no SMS is sent: the code is in the API console ("Login code for +880...: 123456").
 */
export function LoginPage() {
  const { message } = App.useApp();
  const session = useSession();

  // null = step 1 (enter phone). A number = step 2 (enter the code sent to that number).
  const [phoneNumber, setPhoneNumber] = useState<string | null>(null);
  const [codeRequired, setCodeRequired] = useState(true);
  const [busy, setBusy] = useState(false);

  if (isTeamMember(session)) {
    return <Navigate to="/admin" replace />;
  }

  async function requestCode(values: PhoneForm) {
    setBusy(true);
    const { data, error } = await fetchClient.POST("/auth/otp/request", { body: { phoneNumber: values.phoneNumber } });
    setBusy(false);

    if (error) {
      message.error(getErrorMessage(error));
      return;
    }

    setPhoneNumber(values.phoneNumber);
    setCodeRequired(data.otpRequired);
  }

  async function verifyCode(values: CodeForm) {
    if (phoneNumber === null) {
      return;
    }

    setBusy(true);
    const { data, error } = await fetchClient.POST("/auth/otp/verify", {
      body: { phoneNumber, code: codeRequired ? values.code : null },
    });
    setBusy(false);

    if (error) {
      message.error(getErrorMessage(error));
      return;
    }

    if (data.user.role !== "Admin" && data.user.role !== "Ops") {
      message.error("This app is for the Fosol Hat team. Your account can't use it.");
      return;
    }

    saveSession(data);
  }

  return (
    <div style={{ minHeight: "100vh", display: "flex", alignItems: "center", justifyContent: "center", background: "#f5f5f5" }}>
      <Card style={{ width: 360 }}>
        <Typography.Title level={3} style={{ marginTop: 0 }}>
          Fosol Hat Admin
        </Typography.Title>

        {phoneNumber === null ? (
          <Form<PhoneForm> layout="vertical" onFinish={requestCode} requiredMark={false}>
            <Form.Item
              name="phoneNumber"
              label="Phone number"
              rules={[{ required: true, message: "Enter your phone number" }]}
            >
              <Input placeholder="01XXXXXXXXX" autoFocus inputMode="tel" />
            </Form.Item>
            <Button type="primary" htmlType="submit" loading={busy} block>
              Send code
            </Button>
          </Form>
        ) : (
          <Form<CodeForm> layout="vertical" onFinish={verifyCode} requiredMark={false}>
            <Typography.Paragraph>
              {codeRequired ? `Enter the 6-digit code sent to ${phoneNumber}.` : "No code is needed right now."}
            </Typography.Paragraph>
            {codeRequired && (
              <Form.Item
                name="code"
                label="Code"
                rules={[{ required: true, pattern: /^\d{6}$/, message: "Enter the 6-digit code" }]}
              >
                <Input autoFocus inputMode="numeric" maxLength={6} />
              </Form.Item>
            )}
            <Button type="primary" htmlType="submit" loading={busy} block>
              Log in
            </Button>
            <Button type="link" block onClick={() => setPhoneNumber(null)}>
              Use another number
            </Button>
          </Form>
        )}
      </Card>
    </div>
  );
}