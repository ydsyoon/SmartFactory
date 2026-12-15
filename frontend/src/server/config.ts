import "server-only";

export type AppMode = "live" | "demo";

export const serverConfig = {
  get mode(): AppMode {
    return process.env.SF_MODE === "demo" ? "demo" : "live";
  },
  get coreApiUrl(): string {
    return (process.env.CORE_API_URL ?? "http://localhost:8080").replace(/\/$/, "");
  },
  get batchApiUrl(): string {
    return (process.env.BATCH_API_URL ?? "http://localhost:8082").replace(/\/$/, "");
  },
  get wsUrl(): string {
    return process.env.CORE_WS_URL ?? "ws://localhost:8080/ws";
  },
  get secureCookie(): boolean {
    return process.env.NODE_ENV === "production" && process.env.SF_INSECURE_COOKIE !== "1";
  },
};

export const SESSION_COOKIE = "sf_session";
