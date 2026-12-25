"use client";

import Image from "next/image";
import { ArrowLeft, Moon, Sun } from "lucide-react";
import { useTheme } from "@repo/components/lib/theme";
import { useTranslations } from "next-intl";
import type { AuthMode, AuthFormState } from "../types/auth";
import { Link } from "@/i18n/navigation";
import styles from "./glass-panel.module.css";

export function AuthForm({
  mode,
  form,
}: {
  mode: AuthMode;
  form: AuthFormState;
}) {
  const t = useTranslations("auth");
  const tNavigation = useTranslations("navigation");
  const { resolvedTheme, setTheme } = useTheme();
  const {
    email,
    setEmail,
    username,
    setUsername,
    password,
    setPassword,
    error,
    busy,
    registered,
    submit,
  } = form;
  const input =
    "w-full rounded-xl border border-[#adbbb3] bg-[#f8fbf9] px-4 py-2.5 text-base outline-none transition-colors focus:border-[#087748] focus:bg-white focus:ring-3 focus:ring-[#40dc83]/30 dark:border-[#60796c] dark:bg-[#101814] dark:focus:border-[#40dc83] dark:focus:bg-[#14251c]";
  return (
    <div
      className={`${styles.screen} relative isolate grid min-h-dvh items-center bg-[#f3f9f5] px-4 py-8 text-[#161c1a] scheme-light transition-[background-color] duration-700 motion-reduce:transition-none sm:py-16 dark:bg-[#0d1310] dark:text-[#f4f6f2] dark:scheme-dark`}
    >
      <div
        aria-hidden="true"
        className={`${styles.pattern} pointer-events-none absolute inset-0 -z-10 bg-[#087748]/10 transition-colors duration-700 motion-reduce:transition-none dark:bg-[#40dc83]/10`}
      />
      <div className="mx-auto grid w-full max-w-5xl overflow-hidden min-h-[800px] md:min-h-[650px] rounded-3xl border border-[#dce9e0] bg-white shadow-[0_18px_60px_-30px_rgba(12,77,45,0.25)] md:grid-cols-2 dark:border-[#2c4036] dark:bg-[#161c1a] dark:shadow-black/40">
        <div className="relative isolate flex min-h-40 md:min-h-56 transition-colors duration-700 motion-reduce:transition-none flex-col justify-end bg-[#f4f0e8] p-6 sm:p-10 lg:p-12 dark:bg-[#101914]">
          <div aria-hidden="true" className={`${styles.panel} ${styles.light}`}>
            <div className={styles.glass} />
            <div className="absolute inset-0 bg-linear-to-tr from-white/95 via-white/35 to-transparent md:via-white/10" />
          </div>
          <div
            aria-hidden="true"
            className={`${styles.panel} ${styles.dark} opacity-0 transition-opacity duration-700 ease-in-out motion-reduce:transition-none dark:opacity-100`}
          >
            <div className={styles.glass} />
            <div className="absolute inset-0 bg-linear-to-tr from-[#0a1510]/95 via-[#0a1510]/15 to-transparent md:via-transparent" />
          </div>
          <span className="flex items-center gap-3 text-2xl font-extrabold tracking-tight">
            <span className="relative block h-11 w-14 shrink-0">
              <Image
                src="/auth-kart.svg"
                alt=""
                width={56}
                height={44}
                className="absolute inset-0 opacity-100 dark:opacity-0"
              />
              <Image
                src="/auth-kart-dark.svg"
                alt=""
                width={56}
                height={44}
                className="absolute inset-0 opacity-0 dark:opacity-100"
              />
            </span>
            NovaKart
          </span>
          <h1 className="mt-6 text-3xl font-bold tracking-tight lg:text-4xl">
            {t("welcome")}
          </h1>
          <p className="mt-2 max-w-sm transition-colors duration-700 motion-reduce:transition-none text-[#31463a] dark:text-[#d6e7dc]">
            {t("intro")}
          </p>
        </div>
        <div className="relative flex flex-col px-6 pt-16 pb-6 sm:px-10 sm:pt-20 sm:pb-8 lg:px-12">
          <nav className="absolute top-4 right-4 left-4 flex items-center justify-between sm:top-5 sm:right-8 sm:left-8">
            <Link
              href="/"
              aria-label={t("backHome")}
              className="grid size-11 place-items-center rounded-full text-[#164d32] hover:bg-[#e1f7e9] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#087748] dark:text-[#d9f8e5] dark:hover:bg-[#203a2b]"
            >
              <ArrowLeft aria-hidden="true" className="size-5" />
            </Link>
            <button
              type="button"
              aria-label={tNavigation("toggleTheme")}
              onClick={() =>
                setTheme(resolvedTheme === "dark" ? "light" : "dark")
              }
              className="grid size-11 place-items-center rounded-full text-[#164d32] hover:bg-[#e1f7e9] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#087748] dark:text-[#d9f8e5] dark:hover:bg-[#203a2b]"
            >
              <Sun aria-hidden="true" className="hidden size-5 dark:block" />
              <Moon aria-hidden="true" className="size-5 dark:hidden" />
            </button>
          </nav>
          <div className="my-auto">
            <h2 className="text-3xl font-bold tracking-tight">
              {t(mode === "login" ? "signIn" : "signUp")}
            </h2>
            <p className="text-[#52645b] dark:text-[#b4c6bc] mt-2">
              {t(mode === "login" ? "loginIntro" : "signupIntro")}
            </p>
            {registered && mode === "login" && (
              <p role="status" className="mt-5 text-sm">
                {t("registered")}
              </p>
            )}
            <form onSubmit={submit} className="mt-5 space-y-2.5">
              {mode === "signup" && (
                <label className="block text-sm font-medium">
                  {t("username")}
                  <input
                    className={`${input} mt-1`}
                    value={username}
                    onChange={(e) => setUsername(e.target.value)}
                    required
                    maxLength={50}
                    autoComplete="username"
                  />
                </label>
              )}
              <label className="block text-sm font-medium">
                {t("email")}
                <input
                  className={`${input} mt-1`}
                  type="email"
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  required
                  maxLength={256}
                  autoComplete="email"
                />
              </label>
              <label className="block text-sm font-medium">
                {t("password")}
                <input
                  className={`${input} mt-1`}
                  type="password"
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  required
                  minLength={4}
                  maxLength={128}
                  autoComplete={
                    mode === "signup" ? "new-password" : "current-password"
                  }
                  aria-describedby={
                    mode === "signup" ? "password-hint" : undefined
                  }
                />
              </label>
              {mode === "signup" && (
                <p
                  id="password-hint"
                  className="text-[#52645b] dark:text-[#b4c6bc] text-sm"
                >
                  {t("passwordHint")}
                </p>
              )}
              {error && (
                <p
                  role="alert"
                  className="text-[#b42318] dark:text-[#ffaba3] text-sm"
                >
                  {t(
                    error === "credentials"
                      ? "credentials"
                      : error === "conflict"
                        ? "conflict"
                        : error === "validation"
                          ? "validation"
                          : "service",
                  )}
                </p>
              )}
              <button
                disabled={busy}
                className="w-full rounded-xl bg-[#40dc83] px-5 py-2.5 font-bold transition-colors hover:bg-[#35ce77] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#087748] disabled:opacity-60 dark:text-[#101814] dark:focus-visible:outline-[#40dc83]"
              >
                {busy
                  ? t("sending")
                  : t(mode === "login" ? "signIn" : "signUp")}
              </button>
            </form>
            <p className="text-[#52645b] dark:text-[#b4c6bc] mt-4 text-sm">
              {t(mode === "login" ? "newHere" : "alreadyAccount")}{" "}
              <Link
                className="font-bold text-[#087748] underline underline-offset-4 dark:text-[#40dc83]"
                href={mode === "login" ? "/signup" : "/login"}
              >
                {t(mode === "login" ? "signUp" : "signIn")}
              </Link>
            </p>
          </div>
        </div>
      </div>
    </div>
  );
}
