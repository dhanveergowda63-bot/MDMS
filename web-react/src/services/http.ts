import axios from "axios";
import { getAccessToken } from "../shared/auth/session";

const API = axios.create({
  // The C# API (backend/Mdms.Api). Set VITE_API_URL in .env.local to point elsewhere.
  baseURL: import.meta.env.VITE_API_URL || "http://localhost:5184",
  headers: {
    "Content-Type": "application/json",
  },
});

// Adds the signed-in user's token to every request.
API.interceptors.request.use((config) => {
  const token = getAccessToken();
  if (token) config.headers.Authorization = `Bearer ${token}`;
  return config;
});

// AuthProvider registers this: a 401 means the token is missing, expired or revoked.
let onUnauthorized: (() => void) | null = null;

export function setUnauthorizedHandler(handler: (() => void) | null): void {
  onUnauthorized = handler;
}

API.interceptors.response.use(
  (response) => response,
  (error: unknown) => {
    const isLoginCall = axios.isAxiosError(error) && Boolean(error.config?.url?.includes("/auth/login"));
    if (axios.isAxiosError(error) && error.response?.status === 401 && !isLoginCall) {
      onUnauthorized?.();
    }
    return Promise.reject(error);
  },
);

export default API;
