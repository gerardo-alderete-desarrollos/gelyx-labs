import { proxyAuthenticatedRequest } from "@/lib/auth/proxy-request";

export function POST(request: Request) {
  return proxyAuthenticatedRequest(request, "notifications/read-all");
}
