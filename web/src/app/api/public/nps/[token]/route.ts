import { apiFetch } from "@/lib/api/client";

type RouteContext = Readonly<{ params: Promise<{ token: string }> }>;

function target(token: string): string {
  return `public/nps/${encodeURIComponent(token)}`;
}

function passthrough(response: Response): Response {
  return new Response(response.body, {
    status: response.status,
    statusText: response.statusText,
    headers: response.headers,
  });
}

export async function GET(_request: Request, context: RouteContext) {
  const { token } = await context.params;
  return passthrough(await apiFetch(target(token)));
}

export async function POST(request: Request, context: RouteContext) {
  const { token } = await context.params;
  const body = await request.text();
  return passthrough(await apiFetch(target(token), undefined, {
    method: "POST",
    body,
    headers: { "Content-Type": "application/json" },
  }));
}
