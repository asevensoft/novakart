"use client";

import { useState } from "react";
import { useSession } from "next-auth/react";
import { useLocale } from "next-intl";
import { useRouter, useSearchParams } from "next/navigation";
import { authenticate, register } from "../actions/auth-actions";
import { signinSchema, signupSchema } from "../schemas/auth-schema";
import type { AuthMode } from "../types/auth";

export function useAuthForm(mode: AuthMode) {
  const { update } = useSession();
  const locale = useLocale();
  const router = useRouter();
  const params = useSearchParams();
  const [email, setEmail] = useState(params.get("email") ?? "");
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const callback = params.get("callbackUrl");
  const destination =
    callback &&
    callback.startsWith(`/${locale}/`) &&
    !callback.startsWith("//") &&
    !callback.includes("\\")
      ? callback
      : `/${locale}`;

  async function submit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError("");
    const validation =
      mode === "login"
        ? signinSchema.safeParse({ email, password })
        : signupSchema.safeParse({ username, email, password });
    if (!validation.success) {
      setError("validation");
      return;
    }
    setBusy(true);
    const result =
      mode === "login"
        ? await authenticate(email, password)
        : await register(username, email, password);
    setPassword("");
    setBusy(false);
    if (result !== "ok") {
      setError(result);
      return;
    }
    if (mode === "signup")
      router.push(
        `/${locale}/login?registered=1&email=${encodeURIComponent(email.trim())}`,
      );
    else {
      await update();
      router.push(destination);
      router.refresh();
    }
  }

  return {
    email,
    setEmail,
    username,
    setUsername,
    password,
    setPassword,
    error,
    busy,
    registered: params.get("registered") === "1",
    submit,
  };
}
