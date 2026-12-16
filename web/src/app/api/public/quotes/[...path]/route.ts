import { apiFetch } from "@/lib/api/client";

type RouteContext = Readonly<{ params: Promise<{ path: string[] }> }>;

function target(path: string[]): string {
  return `public/quotes/${path.map(encodeURIComponent).join("/")}`;
}

function validPath(path: string[]): boolean {
  return path.length > 0 && path.every((segment) => /^[\w-]+$/.test(segment));
}

function passthrough(response: Response): Response {
  return new Response(response.body, {
    status: response.status,
    statusText: response.statusText,
    headers: response.headers,
  });
}

export async function GET(_request: Request, context: RouteContext) {
  const { path } = await context.params;
  if (!validPath(path)) return Response.json({ code: "invalid_path" }, { status: 400 });
  return passthrough(await apiFetch(target(path)));
}

export async function POST(request: Request, context: RouteContext) {
  const { path } = await context.params;
  if (!validPath(path)) return Response.json({ code: "invalid_path" }, { status: 400 });
  const contentType = request.headers.get("content-type") ?? "application/json";
  // Multipart bodies (receipt files) carry binary data: forward them untouched with their boundary.
  const body = contentType.startsWith("multipart/form-data") ? await request.arrayBuffer() : await request.text();
  return passthrough(await apiFetch(target(path), undefined, {
    method: "POST",
    body,
    headers: { "Content-Type": contentType },
  }));
}
