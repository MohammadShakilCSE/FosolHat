import { App, Button, Card, Col, Form, Input, Row, Typography } from "antd";
import { useState } from "react";
import { Navigate } from "react-router";
import { fetchClient } from "../api";
import { getErrorMessage } from "../common/errors";
import { Brand } from "../layout/Brand";
import { colors, fonts } from "../theme";
import { isFieldUser, isTeamMember, saveSession, useSession } from "./session";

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
  if (isFieldUser(session)) {
    return <Navigate to="/field" replace />;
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

    if (!isTeamMember(data) && !isFieldUser(data)) {
      message.error("This app is for the Fosol Hat team. Your account can't use it.");
      return;
    }

    saveSession(data);
  }

  return (
    <Row style={{ minHeight: "100vh" }}>
      {/* Left: the brand on dark green. Hidden on small screens, where only the form is shown. */}
      {/* (The flex layout is on the inner div: a display style on the Col itself would undo xs={0}.) */}
      <Col xs={0} lg={12} style={{ background: `linear-gradient(160deg, ${colors.primaryDark} 0%, ${colors.primary} 100%)` }}>
        <div style={{ height: "100%", padding: 56, display: "flex", flexDirection: "column", justifyContent: "space-between" }}>
          <Brand onDark size={44} />
          <div>
            <div style={{ color: colors.accent, fontSize: 12, fontWeight: 600, letterSpacing: "0.14em", textTransform: "uppercase" }}>
              For the Fosol Hat team
            </div>
            <Typography.Title style={{ color: "#ffffff", fontFamily: fonts.display, fontSize: 44, margin: "12px 0 16px" }}>
              From the field to the family table.
            </Typography.Title>
            <Typography.Text style={{ color: "rgba(255, 255, 255, 0.75)", fontSize: 16 }}>
              Manage products, weekly cycles and settings in one place.
            </Typography.Text>
          </div>
          <Typography.Text style={{ color: "rgba(255, 255, 255, 0.5)" }}>© Fosol Hat</Typography.Text>
        </div>
      </Col>

      {/* Right: the login form. */}
      <Col
        xs={24}
        lg={12}
        style={{ display: "flex", alignItems: "center", justifyContent: "center", padding: 24, background: colors.background }}
      >
        <Card style={{ width: "100%", maxWidth: 400 }} styles={{ body: { padding: 36 } }}>
          <Typography.Title level={2} style={{ marginTop: 0, marginBottom: 4, fontFamily: fonts.display, color: colors.primaryDark }}>
            Log in
          </Typography.Title>
          <Typography.Paragraph type="secondary" style={{ marginBottom: 28 }}>
            We'll send a 6-digit code to your phone.
          </Typography.Paragraph>

          {phoneNumber === null ? (
            <Form<PhoneForm> layout="vertical" onFinish={requestCode} requiredMark={false}>
              <Form.Item
                name="phoneNumber"
                label="Phone number"
                rules={[{ required: true, message: "Enter your phone number" }]}
              >
                <Input size="large" placeholder="01XXXXXXXXX" autoFocus inputMode="tel" />
              </Form.Item>
              <Button type="primary" size="large" htmlType="submit" loading={busy} block>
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
                  <Input size="large" autoFocus inputMode="numeric" maxLength={6} />
                </Form.Item>
              )}
              <Button type="primary" size="large" htmlType="submit" loading={busy} block>
                Log in
              </Button>
              <Button type="link" block onClick={() => setPhoneNumber(null)} style={{ marginTop: 8 }}>
                Use another number
              </Button>
            </Form>
          )}
        </Card>
      </Col>
    </Row>
  );
}