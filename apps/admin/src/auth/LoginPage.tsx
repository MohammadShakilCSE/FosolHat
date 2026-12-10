import { App, Button, Card, Col, Form, Input, Row, Typography } from "antd";
import { useState } from "react";
import { Navigate } from "react-router";
import { fetchClient } from "../api";
import { getErrorMessage } from "../common/errors";
import { Brand } from "../layout/Brand";
import { colors, fonts } from "../theme";
import { isFieldUser, isTeamMember, saveSession, useSession, type Session } from "./session";

interface LoginForm {
  phoneNumber: string;
  password: string;
}

interface CodeForm {
  code: string;
}

interface NewPasswordForm {
  code?: string;
  newPassword: string;
}

// "login": phone and password (then the SMS code). "setPassword": first password or forgotten password.
type Mode = "login" | "setPassword";

/**
 * Login with phone number and password, plus a 6-digit SMS code while codes are switched on.
 * "No password yet, or forgot it?" sets one with an SMS code.
 * In Development no SMS is sent: the code is in the API console ("Login code for +880...: 123456").
 */
export function LoginPage() {
  const { message } = App.useApp();
  const session = useSession();

  const [mode, setMode] = useState<Mode>("login");
  // Login: the number and password, kept for the code step. null = first step.
  const [credentials, setCredentials] = useState<LoginForm | null>(null);
  // Setting a password: the number the code was sent to. null = first step.
  const [phoneNumber, setPhoneNumber] = useState<string | null>(null);
  const [codeRequired, setCodeRequired] = useState(true);
  const [busy, setBusy] = useState(false);

  if (isTeamMember(session)) {
    return <Navigate to="/admin" replace />;
  }
  if (isFieldUser(session)) {
    return <Navigate to="/field" replace />;
  }

  function switchMode(newMode: Mode) {
    setMode(newMode);
    setCredentials(null);
    setPhoneNumber(null);
  }

  // Only team members and field staff may use this app; buyers use the website.
  function finish(tokens: Session) {
    if (!isTeamMember(tokens) && !isFieldUser(tokens)) {
      message.error("This app is for the Fosol Hat team. Your account can't use it.");
      return;
    }

    saveSession(tokens);
  }

  async function logIn(values: LoginForm, code: string | null) {
    setBusy(true);
    const { data, error } = await fetchClient.POST("/auth/login", { body: { ...values, code } });
    setBusy(false);

    if (error) {
      message.error(getErrorMessage(error));
      return;
    }

    finish(data);
  }

  async function startLogin(values: LoginForm) {
    setBusy(true);
    const { data, error } = await fetchClient.POST("/auth/login/start", { body: values });
    setBusy(false);

    if (error) {
      message.error(getErrorMessage(error));
      return;
    }

    if (!data.otpRequired) {
      await logIn(values, null);
      return;
    }

    setCredentials(values);
  }

  async function requestCode(values: { phoneNumber: string }) {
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

  async function savePassword(values: NewPasswordForm) {
    if (phoneNumber === null) {
      return;
    }

    setBusy(true);
    const { data, error } = await fetchClient.POST("/auth/password/set", {
      body: { phoneNumber, code: codeRequired ? (values.code ?? null) : null, newPassword: values.newPassword },
    });
    setBusy(false);

    if (error) {
      message.error(getErrorMessage(error));
      return;
    }

    finish(data);
  }

  const codeItem = (
    <Form.Item name="code" label="Code" rules={[{ required: true, pattern: /^\d{6}$/, message: "Enter the 6-digit code" }]}>
      <Input size="large" autoFocus inputMode="numeric" maxLength={6} autoComplete="one-time-code" />
    </Form.Item>
  );

  let form;
  if (mode === "login" && credentials === null) {
    form = (
      <Form<LoginForm> layout="vertical" onFinish={startLogin} requiredMark={false}>
        <Form.Item name="phoneNumber" label="Phone number" rules={[{ required: true, message: "Enter your phone number" }]}>
          <Input size="large" placeholder="01XXXXXXXXX" autoFocus inputMode="tel" autoComplete="tel" />
        </Form.Item>
        <Form.Item name="password" label="Password" rules={[{ required: true, message: "Enter your password" }]}>
          <Input.Password size="large" autoComplete="current-password" />
        </Form.Item>
        <Button type="primary" size="large" htmlType="submit" loading={busy} block>
          Log in
        </Button>
        <Button type="link" block onClick={() => switchMode("setPassword")} style={{ marginTop: 8 }}>
          No password yet, or forgot it?
        </Button>
      </Form>
    );
  } else if (mode === "login" && credentials !== null) {
    form = (
      <Form<CodeForm> layout="vertical" onFinish={(values) => logIn(credentials, values.code)} requiredMark={false}>
        <Typography.Paragraph>Enter the 6-digit code sent to {credentials.phoneNumber}.</Typography.Paragraph>
        {codeItem}
        <Button type="primary" size="large" htmlType="submit" loading={busy} block>
          Log in
        </Button>
        <Button type="link" block onClick={() => switchMode("login")} style={{ marginTop: 8 }}>
          Use another number
        </Button>
      </Form>
    );
  } else if (phoneNumber === null) {
    form = (
      <Form<{ phoneNumber: string }> layout="vertical" onFinish={requestCode} requiredMark={false}>
        <Typography.Paragraph>
          We'll send a code to your phone to check it's yours. Then you choose a new password.
        </Typography.Paragraph>
        <Form.Item name="phoneNumber" label="Phone number" rules={[{ required: true, message: "Enter your phone number" }]}>
          <Input size="large" placeholder="01XXXXXXXXX" autoFocus inputMode="tel" autoComplete="tel" />
        </Form.Item>
        <Button type="primary" size="large" htmlType="submit" loading={busy} block>
          Send code
        </Button>
        <Button type="link" block onClick={() => switchMode("login")} style={{ marginTop: 8 }}>
          Back to log in
        </Button>
      </Form>
    );
  } else {
    form = (
      <Form<NewPasswordForm> layout="vertical" onFinish={savePassword} requiredMark={false}>
        <Typography.Paragraph>
          {codeRequired ? `Enter the 6-digit code sent to ${phoneNumber}.` : "No code is needed right now."}
        </Typography.Paragraph>
        {codeRequired && codeItem}
        <Form.Item
          name="newPassword"
          label="New password"
          extra="At least 8 characters."
          rules={[{ required: true, min: 8, max: 128, message: "Use 8 to 128 characters" }]}
        >
          <Input.Password size="large" autoComplete="new-password" />
        </Form.Item>
        <Button type="primary" size="large" htmlType="submit" loading={busy} block>
          Save password and log in
        </Button>
        <Button type="link" block onClick={() => switchMode("login")} style={{ marginTop: 8 }}>
          Back to log in
        </Button>
      </Form>
    );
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
            {mode === "login" ? "Log in" : "Set your password"}
          </Typography.Title>
          <Typography.Paragraph type="secondary" style={{ marginBottom: 28 }}>
            {mode === "login" ? "With your phone number and password." : "For a first password or a forgotten one."}
          </Typography.Paragraph>

          {form}
        </Card>
      </Col>
    </Row>
  );
}