import type { Metadata } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: "ExChart",
  description: "Intelligent business intelligence for structured data.",
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en">
      <body>{children}</body>
    </html>
  );
}
