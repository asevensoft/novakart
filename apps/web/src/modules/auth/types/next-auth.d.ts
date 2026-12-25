import "next-auth";
declare module "next-auth" {
  interface User {
    accessToken?: string;
    expiresAt?: number;
  }
  interface Session {
    user: {
      id?: string;
      name?: string | null;
      email?: string | null;
      image?: string | null;
    };
  }
}
