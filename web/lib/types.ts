export type Session = {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  refreshExpiresAt: string;
  user: { id: string; email: string; displayName: string };
  organization: { id: string; name: string; slug: string; role: string };
  role: string;
};

export type Me = {
  id: string;
  email: string;
  displayName: string;
  organizationId: string;
  role: string;
  sessionId: string;
  emailVerified: boolean;
};

export type Membership = {
  id: string;
  name: string;
  slug: string;
  role: string;
  joinedAt: string;
};

export type DashboardSummary = {
  id: string;
  datasetVersionId: string;
  title: string;
  subtitle: string;
  status: string;
  versionNumber: number;
  createdAt: string;
  publishedAt: string | null;
};

export type WidgetValue = {
  metricKey: string;
  dimensionValue: string | null;
  periodStart: string | null;
  value: number;
  recordCount: number;
};

export type DashboardWidget = {
  id: string;
  ordinal: number;
  title: string;
  kind: string;
  dimensionKey: string | null;
  rationale: string;
  metricKeys: string[];
  values: WidgetValue[];
};

export type DashboardSection = {
  id: string;
  ordinal: number;
  title: string;
  description: string | null;
  widgets: DashboardWidget[];
};

export type DashboardFilter = {
  ordinal: number;
  label: string;
  dimensionKey: string | null;
  metricKey: string | null;
  control: string;
  isGlobal: boolean;
};

export type DashboardInsight = {
  ordinal: number;
  title: string;
  detail: string;
  severity: string;
};

export type Dashboard = {
  id: string;
  datasetVersionId: string;
  title: string;
  subtitle: string;
  primaryTemporalDimensionKey: string | null;
  status: string;
  versionNumber: number;
  createdByUserId: string;
  createdAt: string;
  updatedAt: string | null;
  publishedAt: string | null;
  publishedByUserId: string | null;
  sections: DashboardSection[];
  filters: DashboardFilter[];
  insights: DashboardInsight[];
};

export type Revision = {
  versionNumber: number;
  isPublished: boolean;
  createdByUserId: string;
  createdAt: string;
};

export type DatasetVersionSummary = {
  id: string;
  versionNumber: number;
  sheetName: string;
  rowCount: number;
  columnCount: number;
  qualityScore: number;
  createdAt: string;
};

export type DatasetDetail = {
  id: string;
  name: string;
  sourceFileName: string;
  createdByUserId: string;
  createdAt: string;
  updatedAt: string;
  versions: DatasetVersionSummary[];
};

export type ImportJob = {
  id: string;
  datasetId: string | null;
  datasetVersionId: string | null;
  dashboardId: string | null;
  versionNumber: number | null;
  fileName: string;
  sheetName: string | null;
  status: string;
  errorMessage: string | null;
  createdAt: string;
  startedAt: string | null;
  completedAt: string | null;
};

export type ImportResult = {
  importJobId: string;
  datasetId: string;
  datasetVersionId: string;
  dashboardId: string;
  versionNumber: number;
  reusedExisting: boolean;
};

export type Member = {
  userId: string;
  email: string;
  displayName: string;
  role: string;
  joinedAt: string;
};

export type Invitation = {
  id: string;
  email: string;
  role: string;
  createdAt: string;
  expiresAt: string;
  isPending: boolean;
  token?: string;
};

export const ROLES = [
  "Owner",
  "Administrator",
  "DataAdministrator",
  "Analyst",
  "DashboardEditor",
  "Viewer",
] as const;
