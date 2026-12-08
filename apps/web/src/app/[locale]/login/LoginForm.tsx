"use client";

import { useLocale, useTranslations } from "next-intl";
import { useState, useTransition, type FormEvent } from "react";
import { logIn, requestCode } from "@/auth/actions";

/**
 * Login in two steps: 1. mobile number → the API sends an SMS code, 2. code → logged in, off to /account.
 * In Development no SMS is sent: the code is in the API console ("Login code for +880...: 123456").
 */
export function LoginForm() {
  const t = useTranslations();
  const locale = useLocale();

  const [phoneNumber, setPhoneNumber] = useState("");
  const [code, setCode] = useState("");
  // false = step 1 (enter the number), true = step 2 (enter the code).
  const [codeSent, setCodeSent] = useState(false);
  const [codeRequired, setCodeRequired] = useState(true);
  const [errorCode, setErrorCode] = useState<string | null>(null);
  const [isBusy, startTransition] = useTransition();

  function sendCode(event: FormEvent) {
    event.preventDefault();
    startTransition(async () => {
      const result = await requestCode(phoneNumber);
      setErrorCode(result.errorCode);
      if (result.errorCode === null) {
        setCodeSent(true);
        setCodeRequired(result.codeRequired);
      }
    });
  }

  function checkCode(event: FormEvent) {
    event.preventDefault();
    startTransition(async () => {
      // On success logIn() opens the account page and doesn't come back here.
      const result = await logIn(locale, phoneNumber, codeRequired ? code : null);
      setErrorCode(result.errorCode);
    });
  }

  function useAnotherNumber() {
    setCodeSent(false);
    setCode("");
    setErrorCode(null);
  }

  // The API's error codes ("otp.expired") are keys in messages/*.json under "Errors".
  const errorMessage = errorCode === null ? null : t.has(`Errors.${errorCode}`) ? t(`Errors.${errorCode}`) : t("Errors.unknown");

  const inputClass =
    "mt-1 w-full rounded-md border border-border bg-surface px-4 py-3 text-lg text-text-primary outline-none transition-colors duration-200 placeholder:text-text-muted focus:border-primary focus:ring-2 focus:ring-primary-light";
  const buttonClass =
    "w-full rounded-md bg-primary px-4 py-3 text-lg font-bold text-text-on-primary shadow-sm transition-colors duration-200 hover:bg-primary-hover disabled:opacity-60";

  return (
    <div>
      {!codeSent ? (
        <form onSubmit={sendCode} className="space-y-4">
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
          <button type="submit" disabled={isBusy} className={buttonClass}>
            {isBusy ? t("Login.pleaseWait") : t("Login.sendCode")}
          </button>
        </form>
      ) : (
        <form onSubmit={checkCode} className="space-y-4">
          <p>{codeRequired ? t("Login.codeSentTo", { phone: phoneNumber }) : t("Login.noCodeNeeded")}</p>
          {codeRequired && (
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
          )}
          <button type="submit" disabled={isBusy} className={buttonClass}>
            {isBusy ? t("Login.pleaseWait") : t("Login.logIn")}
          </button>
          <button type="button" onClick={useAnotherNumber} className="w-full py-2 font-medium text-primary-hover transition-colors duration-200 hover:text-primary-dark hover:underline">
            {t("Login.otherNumber")}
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
