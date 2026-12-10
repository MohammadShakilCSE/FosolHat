"use client";

import { useLocale, useTranslations } from "next-intl";
import { useState, useTransition, type FormEvent } from "react";
import { logIn, requestCode, setPassword, startLogin } from "@/auth/actions";

// "login": mobile number and password (then the SMS code, when codes are switched on).
// "setPassword": for a new account, an account without a password yet, or a forgotten password:
// mobile number → SMS code and the new password.
type Mode = "login" | "setPassword";

/**
 * Login with mobile number and password, plus a 6-digit SMS code while codes are switched on.
 * In Development no SMS is sent: the code is in the API console ("Login code for +880...: 123456").
 */
export function LoginForm() {
  const t = useTranslations();
  const locale = useLocale();

  const [mode, setMode] = useState<Mode>("login");
  const [phoneNumber, setPhoneNumber] = useState("");
  const [password, setPasswordValue] = useState("");
  const [code, setCode] = useState("");
  // false = first step (number, and the password when logging in); true = the code step.
  const [codeSent, setCodeSent] = useState(false);
  const [codeRequired, setCodeRequired] = useState(true);
  const [errorCode, setErrorCode] = useState<string | null>(null);
  const [isBusy, startTransition] = useTransition();

  function submitLogin(event: FormEvent) {
    event.preventDefault();
    startTransition(async () => {
      if (!codeSent) {
        const result = await startLogin(phoneNumber, password);
        setErrorCode(result.errorCode);
        if (result.errorCode !== null) {
          return;
        }
        if (result.codeRequired) {
          setCodeRequired(true);
          setCodeSent(true);
          return;
        }
      }

      // On success logIn() opens the account page and doesn't come back here.
      const result = await logIn(locale, phoneNumber, password, codeSent ? code : null);
      setErrorCode(result.errorCode);
    });
  }

  function submitSetPassword(event: FormEvent) {
    event.preventDefault();
    startTransition(async () => {
      if (!codeSent) {
        const result = await requestCode(phoneNumber);
        setErrorCode(result.errorCode);
        if (result.errorCode === null) {
          setCodeRequired(result.codeRequired);
          setCodeSent(true);
        }
        return;
      }

      const result = await setPassword(locale, phoneNumber, codeRequired ? code : null, password);
      setErrorCode(result.errorCode);
    });
  }

  function switchMode(newMode: Mode) {
    setMode(newMode);
    setCodeSent(false);
    setCode("");
    setPasswordValue("");
    setErrorCode(null);
  }

  // The API's error codes ("otp.expired") are keys in messages/*.json under "Errors".
  const errorMessage = errorCode === null ? null : t.has(`Errors.${errorCode}`) ? t(`Errors.${errorCode}`) : t("Errors.unknown");

  const inputClass =
    "mt-1 w-full rounded-md border border-border bg-surface px-4 py-3 text-lg text-text-primary outline-none transition-colors duration-200 placeholder:text-text-muted focus:border-primary focus:ring-2 focus:ring-primary-light";
  const buttonClass =
    "w-full rounded-md bg-primary px-4 py-3 text-lg font-bold text-text-on-primary shadow-sm transition-colors duration-200 hover:bg-primary-hover disabled:opacity-60";
  const linkClass = "w-full py-2 font-medium text-primary-hover transition-colors duration-200 hover:text-primary-dark hover:underline";

  const phoneField = (
    <label className="block">
      <span className="font-medium">{t("Login.phoneLabel")}</span>
      <input
        type="tel"
        inputMode="tel"
        autoComplete="tel"
        placeholder="01XXXXXXXXX"
        required
        autoFocus
        value={phoneNumber}
        onChange={(event) => setPhoneNumber(event.target.value)}
        className={inputClass}
      />
    </label>
  );

  const codeField = (
    <label className="block">
      <span className="font-medium">{t("Login.codeLabel")}</span>
      <input
        inputMode="numeric"
        autoComplete="one-time-code"
        maxLength={6}
        required
        autoFocus
        value={code}
        onChange={(event) => setCode(event.target.value)}
        className={`${inputClass} tracking-[0.5em]`}
      />
    </label>
  );

  return (
    <div>
      {mode === "login" ? (
        <form onSubmit={submitLogin} className="space-y-4">
          {!codeSent ? (
            <>
              {phoneField}
              <label className="block">
                <span className="font-medium">{t("Login.passwordLabel")}</span>
                <input
                  type="password"
                  autoComplete="current-password"
                  required
                  value={password}
                  onChange={(event) => setPasswordValue(event.target.value)}
                  className={inputClass}
                />
              </label>
            </>
          ) : (
            <>
              <p>{t("Login.codeSentTo", { phone: phoneNumber })}</p>
              {codeField}
            </>
          )}
          <button type="submit" disabled={isBusy} className={buttonClass}>
            {isBusy ? t("Login.pleaseWait") : t("Login.logIn")}
          </button>
          {codeSent ? (
            <button type="button" onClick={() => switchMode("login")} className={linkClass}>
              {t("Login.otherNumber")}
            </button>
          ) : (
            <button type="button" onClick={() => switchMode("setPassword")} className={linkClass}>
              {t("Login.noPassword")}
            </button>
          )}
        </form>
      ) : (
        <form onSubmit={submitSetPassword} className="space-y-4">
          <p className="font-semibold">{t("Login.setPasswordTitle")}</p>
          {!codeSent ? (
            <>
              <p className="text-text-secondary">{t("Login.setPasswordIntro")}</p>
              {phoneField}
            </>
          ) : (
            <>
              <p>{codeRequired ? t("Login.codeSentTo", { phone: phoneNumber }) : t("Login.noCodeNeeded")}</p>
              {codeRequired && codeField}
              <label className="block">
                <span className="font-medium">{t("Login.newPasswordLabel")}</span>
                <input
                  type="password"
                  autoComplete="new-password"
                  required
                  minLength={8}
                  maxLength={128}
                  value={password}
                  onChange={(event) => setPasswordValue(event.target.value)}
                  className={inputClass}
                />
                <span className="mt-1 block text-sm text-text-secondary">{t("Login.passwordRule")}</span>
              </label>
            </>
          )}
          <button type="submit" disabled={isBusy} className={buttonClass}>
            {isBusy ? t("Login.pleaseWait") : codeSent ? t("Login.savePassword") : t("Login.sendCode")}
          </button>
          <button type="button" onClick={() => switchMode("login")} className={linkClass}>
            {t("Login.backToLogin")}
          </button>
        </form>
      )}

      {errorMessage !== null && (
        <p role="alert" className="mt-4 rounded-md border border-danger/30 bg-danger/10 p-3 text-danger">
          {errorMessage}
        </p>
      )}
    </div>
  );
}
