// Mirrors server/src/Orbit.Api/Contracts/Dtos.cs.

export type Category = "world" | "tech";
export type TitleKind = "movie" | "tv";

export interface SourceRef { id: string; name: string; tier: number }
export interface TopicRef { key: string; label: string }

export interface StoryCard {
  id: string;
  category: Category;
  headline: string;
  summary: string;
  imageUrl: string | null;
  imageCredit: string | null;
  topics: TopicRef[];
  sourceCount: number;
  sources: SourceRef[];
  firstSeenAt: string;
  lastReportAt: string;
  lastMaterialChangeAt: string;
  developing: boolean;
  whyItMatters: string | null;
  background: string | null;
  changeNote: string | null;
  reasons: string[];
  synthesized: boolean;
  canadaRelevant: boolean;
  significance: "major" | "significant" | "notable";
}

export interface ReportDto {
  sourceId: string;
  sourceName: string;
  tier: number;
  region: string;
  title: string;
  url: string;
  excerpt: string;
  publishedAt: string;
  updatedAt: string | null;
}

export interface FactDto { text: string; kind: "fact" | "claim"; sources: SourceRef[] }
export interface PerspectiveDto { source: SourceRef; angle: string }
export interface AssessmentDto { impact: string; urgency: string; reach: string; development: string }

export interface StoryDetail {
  story: StoryCard;
  keyFacts: FactDto[];
  whatChanged: string | null;
  uncertain: string[];
  implications: string | null;
  watchNext: string[];
  perspectives: PerspectiveDto[];
  assessment: AssessmentDto;
  reports: ReportDto[];
  related: StoryCard[];
  synthesisModel: string | null;
  synthesizedAt: string | null;
}

export interface LabelDto { key: string; label: string }
export interface ReviewDto { outlet: string; display: string; normalized: number; asOf: string | null }
export interface ProviderDto { name: string; type: string; logoUrl: string | null }

export interface TitleCard {
  id: string;
  kind: TitleKind;
  name: string;
  year: number | null;
  posterUrl: string | null;
  backdropUrl: string | null;
  imageCredit: string | null;
  genres: string[];
  runtimeMinutes: number | null;
  overview: string | null;
  labels: LabelDto[];
  reasons: string[];
  receptionNote: string | null;
  reviews: ReviewDto[];
  status: string | null;
  network: string | null;
  networkIsStreaming: boolean;
  format: string | null;
  releaseDate: string | null;
  upcoming: boolean;
  currentSeason: number | null;
  nextEpisodeDate: string | null;
  /** Availability by region code; a missing region means "not verified", never "unavailable". */
  providers: Record<string, ProviderDto[]>;
  firstQualifiedAt: string;
  updatedAt: string;
}

export interface EvidenceDto {
  viewsLast30: number | null;
  viewsLast7: number | null;
  viewsPrior: number | null;
  sitelinks: number | null;
  worldwideGross: number | null;
  grossAsOf: string | null;
  tvmazeWeight: number | null;
  seasonRating: number | null;
  seasonRatedEpisodes: number | null;
  viewsSeries: number[];
}

export interface TitleDetail {
  title: TitleCard;
  directors: string[];
  cast: string[];
  links: { label: string; url: string }[];
  evidence: EvidenceDto;
  seasonPremiere: string | null;
  lastEpisodeDate: string | null;
  nextEpisodeLabel: string | null;
  overviewSource: string | null;
  providersSource: string | null;
  qualifies: boolean;
}

export interface DataStatus {
  mode: "live" | "demo";
  newsUpdatedAt: string | null;
  entertainmentUpdatedAt: string | null;
  cultureUpdatedAt: string | null;
  aiSynthesis: boolean;
  streamingAvailability: boolean;
  stale: boolean;
  notices: string[];
}

export interface Briefing {
  generatedAt: string;
  depth: "quick" | "deep";
  readingMinutes: number;
  lead: StoryCard | null;
  top: StoryCard[];
  alsoNotable: StoryCard[];
  screen: TitleCard[];
  culture: TrendCard[];
  worldCount: number;
  techCount: number;
  status: DataStatus;
}

export interface StoryFeed {
  category: Category;
  stories: StoryCard[];
  topics: TopicRef[];
  total: number;
  page: number;
  pageSize: number;
  status: DataStatus;
}

export interface TitleFeed {
  kind: TitleKind;
  titles: TitleCard[];
  upcoming: TitleCard[];
  candidatesConsidered: number;
  status: DataStatus;
}

export interface SearchHit {
  type: "story" | "movie" | "tv" | "trend";
  id: string;
  title: string;
  subtitle: string | null;
  imageUrl: string | null;
  date: string | null;
  category: Category | "culture" | null;
}

export interface SearchResults { query: string; hits: SearchHit[] }

export interface TopicInfo { key: string; label: string; category: Category }

export interface SystemStatus {
  data: DataStatus;
  recentRuns: { job: string; startedAt: string; finishedAt: string | null; status: string; items: number; detail: string | null }[];
  feeds: { sourceId: string; sourceName: string; url: string; lastSuccessAt: string | null; lastErrorAt: string | null; lastError: string | null; lastItemCount: number }[];
  newsRunning: boolean;
  entertainmentRunning: boolean;
}

export interface Methodology {
  editorial: Record<string, Record<string, unknown>>;
  culture: TrendCoverage;
  sources: { id: string; name: string; homepage: string; tier: number; region: string; feeds: number }[];
  topics: TopicInfo[];
}

export type TrendStatus = "emerging" | "spreading" | "widespread" | "fading" | "resurfacing";
export type TrendKind = "meme" | "viral-moment" | "slang" | "creator-trend" | "online-controversy";

export interface SignalDto { platform: string; label: string; detail: string; rising: boolean; url: string | null; series: number[] | null }

export interface TrendCard {
  id: string;
  name: string;
  kind: TrendKind | null;
  summary: string;
  imageUrl: string | null;
  imageCredit: string | null;
  status: TrendStatus | null;
  signals: SignalDto[];
  sourceCount: number;
  sources: SourceRef[];
  documentedByKym: boolean;
  sensitive: boolean;
  resurfacing: boolean;
  firstSeenAt: string;
  lastReportAt: string;
}

export interface TrendDetail {
  trend: TrendCard;
  whatItIs: string;
  origin: { text: string; certainty: "documented" | "attributed" | "unclear"; sourceName: string | null; url: string | null } | null;
  meaning: string | null;
  howUsed: string | null;
  whyNow: string | null;
  safetyNote: string | null;
  reasons: string[];
  reports: ReportDto[];
  related: TrendCard[];
  qualifies: boolean;
  model: string | null;
  explainedAt: string | null;
}

export interface TrendCoverage { checked: string[]; notConfigured: string[]; notAvailable: string[] }

export interface TrendFeed { trends: TrendCard[]; considered: number; coverage: TrendCoverage; status: DataStatus }
