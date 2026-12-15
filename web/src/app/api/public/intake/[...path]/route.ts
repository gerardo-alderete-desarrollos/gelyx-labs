import { apiFetch } from "@/lib/api/client";

type RouteContext = Readonly<{ params: Promise<{ path: string[] }> }>;

function target(path: string[]): string {
  return `public/intake/${path.map(encodeURIComponent).join("/")}`;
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

export async function PUT(request: Request, context: RouteContext) {
  const { path } = await context.params;
  if (!validPath(path)) return Response.json({ code: "invalid_path" }, { status: 400 });
  const body = await request.text();
  return passthrough(await apiFetch(target(path), undefined, {
    method: "PUT",
    body,
    headers: { "Content-Type": "application/json" },
  }));
}

export async function POST(request: Request, context: RouteContext) {
  const { path } = await context.params;
  if (!validPath(path)) return Response.json({ code: "invalid_path" }, { status: 400 });
  const contentType = request.headers.get("content-type") ?? "";
  if (contentType.startsWith("multipart/form-data")) {
    const body = await request.arrayBuffer();
    return passthrough(await apiFetch(target(path), undefined, {
      method: "POST",
      body,
      headers: { "Content-Type": contentType },
    }));
  }
  const body = await request.text();
  return passthrough(await apiFetch(target(path), undefined, {
    method: "POST",
    body,
    headers: { "Content-Type": "application/json" },
  }));
}
