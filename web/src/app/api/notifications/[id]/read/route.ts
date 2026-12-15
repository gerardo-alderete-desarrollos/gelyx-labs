import { proxyAuthenticatedRequest } from "@/lib/auth/proxy-request";

type RouteContext = Readonly<{ params: Promise<{ id: string }> }>;

export async function POST(request: Request, { params }: RouteContext) {
  const { id } = await params;
  return proxyAuthenticatedRequest(request, `notifications/${encodeURIComponent(id)}/read`);
}
