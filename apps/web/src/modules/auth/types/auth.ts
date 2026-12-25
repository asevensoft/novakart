import type { useAuthForm } from "../hooks/use-auth-form";

export type AuthMode = "login" | "signup";
export type AuthFormState = ReturnType<typeof useAuthForm>;
