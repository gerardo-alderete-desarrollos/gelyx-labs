import "server-only";

import { z } from "zod";
import { fetchServerApi } from "@/lib/api/server-client";
import type { UsersSummary } from "@/features/dashboard/types/dashboard";
import type { BusinessMetrics } from "@/features/dashboard/types/business-metrics";

const usersSummarySchema = z.object({
  total: z.coerce.number().int().nonnegative(),
  active: z.coerce.number().int().nonnegative(),
  inactive: z.coerce.number().int().nonnegative(),
  deleted: z.coerce.number().int().nonnegative(),
  recentLogins: z.array(
    z.object({
      id: z.string().uuid(),
      email: z.email(),
      fullName: z.string().nullable(),
      lastLoginAt: z.iso.datetime({ offset: true }),
    }),
  ),
});

export async function getUsersSummary(): Promise<{ summary: UsersSummary | null; error: boolean }> {
  const response = await fetchServerApi("users/summary");
  if (!response.ok) {
    return { summary: null, error: true };
  }

  return {
    summary: usersSummarySchema.parse(await response.json()),
    error: false,
  };
}

const businessMetricsSchema = z.object({
  newLeads: z.coerce.number().int().nonnegative(),
  leadsThisMonth: z.coerce.number().int().nonnegative(),
  upcomingMeetings: z.coerce.number().int().nonnegative(),
  activeProjects: z.coerce.number().int().nonnegative(),
  signedQuotes: z.coerce.number().int().nonnegative(),
  signedQuotesTotal: z.coerce.number().nonnegative(),
  pendingReceipts: z.coerce.number().int().nonnegative(),
  pendingIntakes: z.coerce.number().int().nonnegative(),
  invoicedTotal: z.coerce.number().nonnegative().optional(),
  collectedTotal: z.coerce.number().nonnegative().optional(),
  pendingTotal: z.coerce.number().nonnegative().optional(),
  overdueTotal: z.coerce.number().nonnegative().optional(),
});

export async function getBusinessMetrics(): Promise<{ metrics: BusinessMetrics | null; error: boolean }> {
  const response = await fetchServerApi("dashboard");
  if (!response.ok) {
    return { metrics: null, error: true };
  }
  return { metrics: businessMetricsSchema.parse(await response.json()), error: false };
}
