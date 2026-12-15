import { apiFetch } from "@/lib/api/client";

type RouteContext = Readonly<{ params: Promise<{ path: string[] }> }>;

export async function GET(request: Request, context: RouteContext) {
  const { path } = await context.params;
  if (path.length === 0 || path.some((segment) => !/^[\w-]+$/.test(segment))) {
    return Response.json({ code: "invalid_path" }, { status: 400 });
  }
  const url = new URL(request.url);
  const response = await apiFetch(`public/files/${path.map(encodeURIComponent).join("/")}${url.search}`);
  return new Response(response.body, {
    status: response.status,
    statusText: response.statusText,
    headers: response.headers,
  });
}
