import { Suspense } from "react";
import { AuthFormContainer } from "@/modules/auth/containers/auth-form-container";
export default function SignupPage() {
  return (
    <Suspense>
      <AuthFormContainer mode="signup" />
    </Suspense>
  );
}
