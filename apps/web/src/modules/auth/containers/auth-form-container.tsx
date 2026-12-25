"use client";

import { AuthForm } from "../components/auth-form";
import { useAuthForm } from "../hooks/use-auth-form";
import type { AuthMode } from "../types/auth";

export function AuthFormContainer({ mode }: { mode: AuthMode }) {
  const form = useAuthForm(mode);
  return <AuthForm mode={mode} form={form} />;
}
