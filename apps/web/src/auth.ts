import NextAuth, { CredentialsSignin, type NextAuthResult } from "next-auth";
import Credentials from "next-auth/providers/credentials";
import { signinSchema } from "@/modules/auth/schemas/auth-schema";

class ServiceError extends CredentialsSignin {
  code = "service";
}
class ValidationError extends CredentialsSignin {
  code = "validation";
}

const nextAuth = NextAuth({
  providers: [
    Credentials({
      credentials: { email: {}, password: {} },
      async authorize(credentials) {
        const parsed = signinSchema.safeParse(credentials);
        if (!parsed.success) throw new ValidationError();
        const { email, password } = parsed.data;
        try {
          const response = await fetch(
            `${process.env.API_URL}/api/v1/auth/signin`,
            {
              method: "POST",
              headers: { "Content-Type": "application/json" },
              body: JSON.stringify({ email, password }),
              cache: "no-store",
            },
          );
          if (response.status === 401) return null;
          if (response.status === 400) throw new ValidationError();
          if (!response.ok) throw new ServiceError();
          const token = await response.json();
          if (
            typeof token.accessToken !== "string" ||
            typeof token.expiresIn !== "number" ||
            token.expiresIn <= 0
          )
            throw new ServiceError();
          const expiresAt = Date.now() + token.expiresIn * 1000;
          const profileResponse = await fetch(
            `${process.env.API_URL}/api/v1/auth/me`,
            {
              headers: { Authorization: `Bearer ${token.accessToken}` },
              cache: "no-store",
            },
          );
          if (!profileResponse.ok) throw new ServiceError();
          const profile = await profileResponse.json();
          if (
            typeof profile.id !== "string" ||
            typeof profile.username !== "string" ||
            typeof profile.email !== "string"
          )
            throw new ServiceError();
          return {
            id: profile.id,
            name: profile.username,
            email: profile.email,
            accessToken: token.accessToken,
            expiresAt,
          };
        } catch (error) {
          if (error instanceof CredentialsSignin) throw error;
          throw new ServiceError();
        }
      },
    }),
  ],
  session: { strategy: "jwt" },
  callbacks: {
    jwt({ token, user }) {
      if (user) {
        token.accessToken = user.accessToken;
        token.expiresAt = user.expiresAt;
      }
      if (typeof token.expiresAt !== "number" || Date.now() >= token.expiresAt)
        return null;
      return token;
    },
    session({ session, token }) {
      if (session.user) session.user.id = token.sub ?? "";
      return session;
    },
  },
});
export const handlers: NextAuthResult["handlers"] = nextAuth.handlers;
export const auth: NextAuthResult["auth"] = nextAuth.auth;
export const signIn: NextAuthResult["signIn"] = nextAuth.signIn;
export const signOut: NextAuthResult["signOut"] = nextAuth.signOut;
