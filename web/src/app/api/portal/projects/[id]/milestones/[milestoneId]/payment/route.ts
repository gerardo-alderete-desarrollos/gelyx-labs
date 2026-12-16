import { proxyAuthenticatedRequest } from "@/lib/auth/proxy-request";

type RouteContext = Readonly<{ params: Promise<{ id: string; milestoneId: string }> }>;

export async function POST(request: Request, context: RouteContext) {
  const { id, milestoneId } = await context.params;
  if (!/^[\w-]+$/.test(id) || !/^[\w-]+$/.test(milestoneId)) {
    return Response.json({ code: "invalid_path", message: "La ruta solicitada no es válida." }, { status: 400 });
  }
  return proxyAuthenticatedRequest(request, `portal/projects/${encodeURIComponent(id)}/milestones/${encodeURIComponent(milestoneId)}/payment`);
}
