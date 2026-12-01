/**
 * Returns the in-app path from ?returnTo=, or null when it is missing or unsafe.
 * Only same-origin paths are allowed, so the login page cannot be used as an open redirect
 * (e.g. ?returnTo=//evil.example or ?returnTo=https://evil.example).
 */
export function safeReturnTo(value: string | null): string | null {
  if (!value) return null;
  if (!value.startsWith("/") || value.startsWith("//") || value.startsWith("/\\")) return null;
  // eslint-disable-next-line no-control-regex
  if (/[\u0000-\u001f\u007f]/.test(value)) return null;
  if (value === "/login" || value.startsWith("/login?")) return null;
  return value;
}

export const loginPathFor = (returnTo: string): string =>
  `/login?returnTo=${encodeURIComponent(returnTo)}`;
