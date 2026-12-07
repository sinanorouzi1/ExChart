import type { NextConfig } from "next";

const apiBase = process.env.EXCHART_API_URL ?? "http://127.0.0.1:5099";
const allowedOrigins = (process.env.NEXT_ALLOWED_DEV_ORIGIN ?? "")
  .split(",")
  .map((origin) => origin.trim())
  .filter(Boolean);

const nextConfig: NextConfig = {
  // The API is same-origin through this proxy, so the browser never needs CORS.
  async rewrites() {
    return [
      {
        source: "/api/:path*",
        destination: `${apiBase}/api/:path*`,
      },
    ];
  },
  ...(allowedOrigins.length ? { allowedDevOrigins: allowedOrigins } : {}),
};

export default nextConfig;
