"use server";

import { AuthError, CredentialsSignin } from "next-auth";
import { signIn } from "@/auth";
import { signinSchema, signupSchema } from "../schemas/auth-schema";

export async function authenticate(
  email: string,
  password: string,
): Promise<string> {
  const parsed = signinSchema.safeParse({ email, password });
  if (!parsed.success) return "validation";
  try {
    await signIn("credentials", { ...parsed.data, redirect: false });
    return "ok";
  } catch (error) {
    if (error instanceof AuthError) {
      if (error instanceof CredentialsSignin)
        return error.code === "service"
          ? "service"
          : error.code === "validation"
            ? "validation"
            : "credentials";
      return "service";
    }
    return "service";
  }
}

export async function register(
  username: string,
  email: string,
  password: string,
): Promise<string> {
  const parsed = signupSchema.safeParse({ username, email, password });
  if (!parsed.success) return "validation";
  try {
    const response = await fetch(`${process.env.API_URL}/api/v1/auth/signup`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ ...parsed.data, phone: null }),
      cache: "no-store",
    });
    if (response.status === 201) return "ok";
    if (response.status === 409) return "conflict";
    if (response.status === 400) return "validation";
    return "service";
  } catch {
    return "service";
  }
}
