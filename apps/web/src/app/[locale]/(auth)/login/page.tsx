import { Suspense } from "react";
import { AuthFormContainer } from "@/modules/auth/containers/auth-form-container";
export default function LoginPage() {
  return (
    <Suspense>
      <AuthFormContainer mode="login" />
    </Suspense>
  );
}
