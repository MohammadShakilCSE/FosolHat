import { getTranslations, setRequestLocale } from "next-intl/server";
import { LoginForm } from "./LoginForm";

export default async function LoginPage({ params }: PageProps<"/[locale]/login">) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations("Login");

  return (
    <div className="mx-auto max-w-sm rounded-lg border border-border bg-surface p-6 shadow-md sm:p-8">
      <h1 className="text-2xl font-bold">{t("title")}</h1>
      <p className="mt-1 mb-6 text-text-secondary">{t("intro")}</p>
      <LoginForm />
    </div>
  );
}
