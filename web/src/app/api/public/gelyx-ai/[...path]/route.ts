import { apiFetch } from "@/lib/api/client";

type RouteContext = Readonly<{ params: Promise<{ path: string[] }> }>;

function validPath(path: string[]): boolean {
  return path.length > 0 && path.every((segment) => /^[\w-]+$/.test(segment));
}

export async function GET(_request: Request, context: RouteContext) {
  const { path } = await context.params;
  if (!validPath(path)) return Response.json({ code: "invalid_path" }, { status: 400 });
  const response = await apiFetch(`public/gelyx-ai/${path.map(encodeURIComponent).join("/")}`);
  return new Response(response.body, { status: response.status, statusText: response.statusText, headers: response.headers });
}

export async function POST(request: Request, context: RouteContext) {
  const { path } = await context.params;
  if (!validPath(path)) return Response.json({ code: "invalid_path" }, { status: 400 });
  const response = await apiFetch(`public/gelyx-ai/${path.map(encodeURIComponent).join("/")}`, undefined, {
    method: "POST",
    body: await request.text(),
    headers: { "Content-Type": request.headers.get("content-type") ?? "application/json" },
  });
  // Pass the SSE stream through untouched (status, headers and body).
  return new Response(response.body, { status: response.status, statusText: response.statusText, headers: response.headers });
}
