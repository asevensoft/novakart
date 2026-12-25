import { z } from "zod";

const email = z
  .string()
  .trim()
  .max(256)
  .regex(/^[^\s@]+@[^\s@]+\.[^\s@]+$/);
const password = z
  .string()
  .min(4)
  .max(128)
  .refine((value) => value.trim().length > 0);

export const signinSchema = z.object({ email, password });
export const signupSchema = z.object({
  username: z.string().trim().min(1).max(50),
  email,
  password,
});
