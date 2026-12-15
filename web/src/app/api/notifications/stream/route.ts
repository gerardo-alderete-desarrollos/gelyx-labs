import { NextResponse } from "next/server";
import { setAuthCookies } from "@/lib/auth/cookies";
import { expiredSessionResponse } from "@/lib/auth/response";
import { sessionApiRequest } from "@/lib/auth/session-api";

export const dynamic = "force-dynamic";

/**
 * Proxies the SSE stream to the API. Long-lived responses cannot use the
 * regular response helper because the body must be piped without buffering.
 */
export async function GET(request: Request) {
  const result = await sessionApiRequest("notifications/stream", {
    headers: { Accept: "text/event-stream" },
    signal: request.signal,
  });

  if (result.expired) return expiredSessionResponse();

  const response = new NextResponse(result.response.body, {
    status: result.response.status,
    headers: {
      "Content-Type": "text/event-stream",
      "Cache-Control": "no-cache, no-transform",
      Connection: "keep-alive",
    },
  });

  if (result.tokens) setAuthCookies(response, result.tokens);
  return response;
}
