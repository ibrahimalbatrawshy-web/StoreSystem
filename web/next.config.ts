import type { NextConfig } from "next";
const config: NextConfig = {
  ...(process.env.PUBLIC_DEMO === "true" ? { output: "standalone" as const } : {}),
  poweredByHeader: false,
  distDir:
    process.env.DEMO_PREVIEW === "1"
      ? `.next-preview-${Number(process.env.DEMO_API_PORT || 5186)}`
      : ".next",
  async rewrites() {
    return [
      {
        source: "/api/:path*",
        destination: `http://127.0.0.1:${Number(process.env.DEMO_API_PORT || 5186)}/api/:path*`,
      },
    ];
  },
};
export default config;
