import axios from "axios";
import type { InternalAxiosRequestConfig } from "axios";
import { API_BASE_URL } from "./apiBase";
import { refreshSession } from "../shared/auth/refresh";
import { accessTokenExpired, loadSession } from "../shared/auth/session";

const API = axios.create({
  baseURL: API_BASE_URL,
  headers: {
    "Content-Type": "application/json",
  },
});

// AuthProvider registers this: called when the session is over (refresh refused or no session).
let onUnauthorized: (() => void) | null = null;

export function setUnauthorizedHandler(handler: (() => void) | null): void {
  onUnauthorized = handler;
}

// Adds the signed-in user's token to every request. An expired access token is swapped
// for a new one first, so the request does not have to fail and be sent again.
API.interceptors.request.use(async (config) => {
  if (config.signal?.aborted) throw new axios.CanceledError();
  let session = loadSession();
  if (session?.token && session.refreshToken && accessTokenExpired(session)) {
    session = await refreshSession(session.token);
    if (config.signal?.aborted) throw new axios.CanceledError();
    if (!session) onUnauthorized?.();
  }
  if (session?.token) config.headers.Authorization = `Bearer ${session.token}`;
  return config;
});

type RetriableConfig = InternalAxiosRequestConfig & { mdmsRetried?: boolean };

const bearerOf = (config: InternalAxiosRequestConfig): string | null => {
  const header = config.headers.Authorization;
  return typeof header === "string" ? header.replace(/^Bearer /, "") : null;
};

API.interceptors.response.use(
  (response) => response,
  async (error: unknown) => {
    if (!axios.isAxiosError(error) || error.response?.status !== 401 || !error.config) {
      return Promise.reject(error);
    }
    const config: RetriableConfig = error.config;
    if (config.signal?.aborted) return Promise.reject(error);
    // Login answers 401 for a wrong password; that is not a lost session.
    if (config.url?.includes("/auth/")) return Promise.reject(error);

    // A 401 with a token that still looked valid (revoked, clock skew): one swap, one retry.
    if (!config.mdmsRetried && loadSession()?.refreshToken) {
      config.mdmsRetried = true;
      let next: Awaited<ReturnType<typeof refreshSession>> | undefined;
      try {
        next = await refreshSession(bearerOf(config));
      } catch {
        // Offline or API down: fail this request but keep the user signed in.
        return Promise.reject(error);
      }
      if (config.signal?.aborted) return Promise.reject(error);
      if (next?.token) {
        config.headers.Authorization = `Bearer ${next.token}`;
        return API(config);
      }
    }
    onUnauthorized?.();
    return Promise.reject(error);
  },
);

export default API;
