import axios from "axios";
import { clearSession, getToken } from "../utils/sessionStorage";
import type { DashboardStats, UserProfile } from "../types";

export const api = axios.create({
  baseURL: "http://localhost:5176/api",
});

api.interceptors.request.use(async (config) => {
  const token = await getToken();
  if (token) {
    config.headers = config.headers ?? {};
    config.headers.Authorization = `Bearer ${token}`;
  }
  return config;
});

export interface RegisterPayload {
  fullName: string;
  email: string;
  password: string;
}

export interface LoginPayload {
  email: string;
  password: string;
}

export interface AuthResponse {
  token: string;
  fullName: string;
  email: string;
  role: string;
}

export const registerUser = (data: RegisterPayload) =>
  api.post<AuthResponse>("/auth/register", data);

export const loginUser = (data: LoginPayload) =>
  api.post<AuthResponse>("/auth/login", data);

export const getMe = () => api.get<UserProfile>("/auth/me");

export const getDashboardStats = () => api.get<DashboardStats>("/dashboard/stats");

export function getApiErrorMessage(err: unknown, fallback = "An unexpected error occurred."): string {
  if (axios.isAxiosError(err)) {
    if (!err.response) return "Connection error: Unable to reach the server.";
    const data = err.response.data as { detail?: string; title?: string; message?: string } | undefined;
    if (data?.detail) return data.detail;
    if (data?.message) return data.message;
    if (data?.title) return data.title;
    return `Request failed (${err.response.status}).`;
  }
  return fallback;
}

function extractBearerToken(err: unknown): string | undefined {
  if (!axios.isAxiosError(err) || !err.config?.headers) return undefined;
  const headers = err.config.headers as {
    get?: (name: string) => unknown;
    Authorization?: unknown;
    authorization?: unknown;
  };
  const raw =
    typeof headers.get === "function"
      ? headers.get("Authorization")
      : headers.Authorization ?? headers.authorization;
  if (typeof raw === "string" && raw.startsWith("Bearer ")) {
    return raw.slice(7).trim() || undefined;
  }
  return undefined;
}

export async function handleUnauthorized(err: unknown, expectedToken?: string): Promise<boolean> {
  if (axios.isAxiosError(err) && err.response?.status === 401) {
    const tokenToClear = extractBearerToken(err) ?? expectedToken;
    try {
      const result = await clearSession(tokenToClear);
      if (result === "different") return false;
    } catch {
      // ignore storage cleanup failure and continue sign-out flow
    }
    return true;
  }
  return false;
}