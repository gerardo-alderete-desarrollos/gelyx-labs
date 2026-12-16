import "server-only";

import { expiredSessionResponse, responseFromApi } from "@/lib/auth/response";
import { sessionApiRequest } from "@/lib/auth/session-api";

export async function proxyAuthenticatedRequest(request: Request, path: string): Promise<Response> {
  const url = new URL(request.url);
  const contentType = request.headers.get("content-type");
  const isMultipart = contentType?.startsWith("multipart/form-data") ?? false;
  const body = ["GET", "HEAD"].includes(request.method)
    ? undefined
    : isMultipart
      ? await request.arrayBuffer()
      : await request.text();
  const result = await sessionApiRequest(`${path}${url.search}`, {
    method: request.method,
    body,
    headers: isMultipart && contentType ? { "Content-Type": contentType } : undefined,
  });

  if (result.expired) {
    return expiredSessionResponse();
  }

  return responseFromApi(result.response, result.tokens);
}
