"use client";

import { useTranslations } from "next-intl";
import { useState, useTransition, type FormEvent } from "react";
import { changePassword } from "@/auth/actions";

/**
 * "Change password" on the account page: current password and a new one. Other devices are logged out; this one
 * stays logged in. A forgotten password is set from the login page with an SMS code instead.
 */
export function ChangePasswordForm() {
  const t = useTranslations();
  const [open, setOpen] = useState(false);
  const [currentPassword, setCurrentPassword] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [errorCode, setErrorCode] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);
  const [isBusy, startTransition] = useTransition();

  function submit(event: FormEvent) {
    event.preventDefault();
    startTransition(async () => {
      const error = await changePassword(currentPassword, newPassword);
      setErrorCode(error);
      if (error === null) {
        setSaved(true);
        setOpen(false);
        setCurrentPassword("");
        setNewPassword("");
      }
    });
  }

  const errorMessage = errorCode === null ? null : t.has(`Errors.${errorCode}`) ? t(`Errors.${errorCode}`) : t("Errors.unknown");
  const inputClass =
    "mt-1 w-full rounded-md border border-border bg-surface px-4 py-2.5 outline-none transition-colors duration-200 focus:border-primary focus:ring-2 focus:ring-primary-light";

  return (
    <section className="rounded-lg border border-border bg-surface p-5 shadow-sm">
      <div className="flex items-center justify-between gap-4">
        <div>
          <h2 className="text-lg font-bold">{t("Account.password")}</h2>
          <p className="text-sm text-text-secondary">{t("Account.passwordHint")}</p>
        </div>
        {!open && (
          <button
            type="button"
            onClick={() => {
              setOpen(true);
              setSaved(false);
              setErrorCode(null);
            }}
            className="shrink-0 rounded-md border border-border px-4 py-2 text-sm font-semibold transition-colors duration-200 hover:bg-surface-secondary"
          >
            {t("Account.changePassword")}
          </button>
        )}
      </div>

      {saved && (
        <p role="status" className="mt-3 rounded-md bg-primary-light/40 p-3 text-sm text-primary-dark">
          {t("Account.passwordChanged")}
        </p>
      )}

      {open && (
        <form onSubmit={submit} className="mt-4 space-y-3">
          <label className="block">
            <span className="text-sm font-medium">{t("Account.currentPassword")}</span>
            <input
              type="password"
              autoComplete="current-password"
              required
              autoFocus
              value={currentPassword}
              onChange={(event) => setCurrentPassword(event.target.value)}
              className={inputClass}
            />
          </label>
          <label className="block">
            <span className="text-sm font-medium">{t("Login.newPasswordLabel")}</span>
            <input
              type="password"
              autoComplete="new-password"
              required
              minLength={8}
              maxLength={128}
              value={newPassword}
              onChange={(event) => setNewPassword(event.target.value)}
              className={inputClass}
            />
            <span className="mt-1 block text-sm text-text-secondary">{t("Login.passwordRule")}</span>
          </label>
          <div className="flex gap-2">
            <button
              type="submit"
              disabled={isBusy}
              className="rounded-md bg-primary px-5 py-2.5 font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover disabled:opacity-60"
            >
              {isBusy ? t("Login.pleaseWait") : t("Account.savePassword")}
            </button>
            <button
              type="button"
              onClick={() => setOpen(false)}
              className="rounded-md border border-border px-4 py-2.5 font-semibold transition-colors duration-200 hover:bg-surface-secondary"
            >
              {t("Organization.cancel")}
            </button>
          </div>
        </form>
      )}

      {errorMessage !== null && (
        <p role="alert" className="mt-3 rounded-md bg-danger/10 p-3 text-sm text-danger">
          {errorMessage}
        </p>
      )}
    </section>
  );
}
