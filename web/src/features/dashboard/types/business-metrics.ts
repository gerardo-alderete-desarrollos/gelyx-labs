export type BusinessMetrics = {
  newLeads: number;
  leadsThisMonth: number;
  upcomingMeetings: number;
  activeProjects: number;
  signedQuotes: number;
  signedQuotesTotal: number;
  pendingReceipts: number;
  pendingIntakes: number;
  leadsByMonth?: { month: string; count: number }[];
  quotesSent?: number;
  receiptsVerified?: number;
  projectsStarted?: number;
};
