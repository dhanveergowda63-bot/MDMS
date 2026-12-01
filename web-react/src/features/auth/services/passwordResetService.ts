import type { ResetLinkProblem, ResetTokenStatus } from "../types/auth";

// TEMPORARY: these three functions pretend to be the .NET API until its
// endpoints exist. Later only the inside of each function changes to a real
// request. The pages that call them stay exactly the same.

// Thrown when a reset link can't be used, so the page can say why.
export class ResetLinkError extends Error {
  readonly problem: ResetLinkProblem;

  constructor(problem: ResetLinkProblem) {
    super(`Reset link is ${problem}`);
    this.name = "ResetLinkError";
    this.problem = problem;
  }
}

// Waits a little, like a real network request. Stops early if cancelled.
function fakeDelay(signal?: AbortSignal): Promise<void> {
  return new Promise((resolve, reject) => {
    const timer = setTimeout(resolve, 600);
    signal?.addEventListener("abort", () => {
      clearTimeout(timer);
      reject(new DOMException("Aborted", "AbortError"));
    });
  });
}

// Will be: POST /api/auth/forgot-password  { email }  ->  204 No Content.
// The server answers the same way whether or not the email exists.
export async function requestPasswordReset(email: string): Promise<void> {
  await fakeDelay();
  console.info(`[fake API] reset link requested for ${email}`);
}

// Will be: GET /api/auth/reset-password/{token}  ->  { status }.
// Demo tokens until then: "expired-demo" and "used-demo".
// Anything shorter than 8 characters is invalid; anything else is valid.
export async function checkResetToken(
  token: string,
  signal?: AbortSignal,
): Promise<ResetTokenStatus> {
  await fakeDelay(signal);
  if (token === "expired-demo") return "expired";
  if (token === "used-demo") return "used";
  if (token.length < 8) return "invalid";
  return "valid";
}

// Will be: POST /api/auth/reset-password  { token, newPassword }  ->  204,
// or 400 { status } when the link is expired, used or invalid.
export async function resetPassword(
  token: string,
  newPassword: string,
): Promise<void> {
  const status = await checkResetToken(token);
  if (status !== "valid") throw new ResetLinkError(status);
  console.info(
    `[fake API] new password saved (${newPassword.length} characters)`,
  );
}