export type ProblemDetails = {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  errors?: Record<string, string[]>;
  traceId?: string;
  code?: string;
};

export type ApiError = {
  status: number;
  code: string;
  message: string;
  details?: Record<string, string[]>;
};

export type Result<T> =
  | { success: true; data: T; error: null }
  | { success: false; data: null; error: ApiError };

export const ok = <T>(data: T): Result<T> => ({
  success: true,
  data,
  error: null,
});
export const fail = (error: ApiError): Result<never> => ({
  success: false,
  data: null,
  error,
});
