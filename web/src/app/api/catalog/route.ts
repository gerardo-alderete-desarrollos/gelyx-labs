import { proxyAuthenticatedRequest } from "@/lib/auth/proxy-request";

export function GET(request: Request) {
  return proxyAuthenticatedRequest(request, "catalog");
}

export function PUT(request: Request) {
  return proxyAuthenticatedRequest(request, "catalog");
}
