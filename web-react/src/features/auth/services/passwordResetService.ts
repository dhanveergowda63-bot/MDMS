import { isAxiosError } from "axios";
import API from "../../../services/http";
import { V1 } from "../../../services/api";
import type { ResetLinkProblem, ResetTokenStatus } from "../types/auth";

// Thrown when a reset link can't be used, so the page can say why.
export class ResetLinkError extends Error {
  readonly problem: ResetLinkProblem;

  constructor(problem: ResetLinkProblem) {
    super(`Reset link is ${problem}`);
    this.name = "ResetLinkError";
    this.problem = problem;
  }
}

// Thrown when the API rejects the new password (e.g. too common, contains the email name).
export class WeakPasswordError extends Error {
  readonly messages: string[];

  constructor(messages: string[]) {
    super(messages.join(" "));
    this.name = "WeakPasswordError";
    this.messages = messages;
  }
}

const isLinkProblem = (s: unknown): s is ResetLinkProblem => s === "expired" || s === "used" || s === "invalid";

// POST /api/v1/auth/forgot-password -> 204, the same whether or not the email exists.
export async function requestPasswordReset(email: string): Promise<void> {
  await API.post(`${V1}/auth/forgot-password`, { email });
}

// GET /api/v1/auth/reset-password/{token} -> { status }
export async function checkResetToken(token: string, signal?: AbortSignal): Promise<ResetTokenStatus> {
  const { data } = await API.get<{ status: ResetTokenStatus }>(
    `${V1}/auth/reset-password/${encodeURIComponent(token)}`,
    { signal },
  );
  return data.status;
}

// POST /api/v1/auth/reset-password -> 204, or 400 with linkStatus when the link expired or was used.
export async function resetPassword(token: string, newPassword: string): Promise<void> {
  try {
    await API.post(`${V1}/auth/reset-password`, { token, newPassword });
  } catch (err) {
    const data = isAxiosError(err)
      ? (err.response?.data as { linkStatus?: unknown; errors?: Record<string, string[]> } | undefined)
      : undefined;
    if (isLinkProblem(data?.linkStatus)) throw new ResetLinkError(data.linkStatus);
    const passwordErrors = data?.errors?.NewPassword ?? data?.errors?.newPassword;
    if (passwordErrors?.length) throw new WeakPasswordError(passwordErrors);
    throw err;
  }
}