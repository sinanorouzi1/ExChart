import type { NextConfig } from "next";

const apiBase = process.env.EXCHART_API_URL ?? "http://127.0.0.1:5099";
const allowedOrigin = process.env.NEXT_ALLOWED_DEV_ORIGIN;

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
  ...(allowedOrigin ? { allowedDevOrigins: [allowedOrigin] } : {}),
};

export default nextConfig;
