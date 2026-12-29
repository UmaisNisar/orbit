# ORBIT

A daily brief for people who want to know what is happening without scrolling for it: the most consequential world and technology stories, a few films and series worth watching, and the internet-culture moments worth understanding.

**Live:** https://orbit-brief.vercel.app

![Next.js](https://img.shields.io/badge/Next.js-16-000000?logo=nextdotjs)
![React](https://img.shields.io/badge/React-19-20232A?logo=react)
![Tailwind CSS](https://img.shields.io/badge/Tailwind%20CSS-4-06B6D4?logo=tailwindcss&logoColor=white)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-EF%20Core-4169E1?logo=postgresql&logoColor=white)

![ORBIT on desktop](docs/screenshots/home.png)

## What it does

- **Today:** a finite brief with a quick and a deep version.
- **World and Tech:** reports of the same event from different outlets are grouped into one story, with a cited summary and links to every source.
- **Film and TV:** a short list with reasons, each built from a measured number such as reader interest or episode ratings.
- **Culture:** what a trend is, where it came from and why it is spreading now, with uncertainty stated.
- Saved items, search, topic preferences, light and dark themes, and an installable PWA with an offline fallback.
- A "How ORBIT decides" page that shows the actual thresholds and weights in use.

## How it is built

```mermaid
flowchart LR
  F[Publisher RSS<br/>44 feeds, 35 outlets] --> J
  W[Wikidata, Wikipedia<br/>TVmaze] --> J
  T[Know Your Meme, Bluesky<br/>Mastodon, Google Trends] --> J
  J[Ingestion jobs<br/>cluster, score, dedupe] <--> G[Gemini<br/>synthesis + validator]
  J --> D[(PostgreSQL)]
  D --> A[ASP.NET Core API]
  A --> N[Next.js<br/>server rendered, cached]
  C[GitHub Actions<br/>every 2 h] -->|wake and refresh| A
```

The API is an ASP.NET Core minimal API on .NET 10 with EF Core and background ingestion. The web app is Next.js 16 with the App Router. Ranking and clustering rules live in `Orbit.Core`, which has no web or database code in it.

### Decisions worth reading

**AI summaries have to prove their claims.** The model sees only numbered headlines and excerpts, and must cite a report number for each fact. A validator then removes any fact with no citation and any fact containing a number that is not in the reports it cites. If the generated headline fails the check, the most credible outlet's own headline is used. See [StorySynthesizer.cs](server/src/Orbit.Api/Providers/Ai/StorySynthesizer.cs). [GeminiClient.cs](server/src/Orbit.Api/Providers/Ai/GeminiClient.cs) handles call pacing, a daily budget and falling back between models when a quota runs out.

**Story grouping without an embedding service.** Reports are compared with TF-IDF cosine similarity, with titles counted twice. Similar wording is not enough on its own: two reports must also share a proper name, or clear a much higher bar. Clustering is incremental, so a story keeps its id, link and saved state as new reports arrive. See [StoryClusterer.cs](server/src/Orbit.Core/News/StoryClusterer.cs).

**The editorial policy is code, and it is published.** Every threshold is in [EditorialOptions.cs](server/src/Orbit.Core/Editorial/EditorialOptions.cs). The API serves the same values at `/api/methodology`, and the app renders them. A story needs two independent outlets, or one highly credible outlet and high impact. Personal topics can reorder the brief, but they cannot remove the top three stories in a category.

**Built to run on free hosting that sleeps.** Next.js keeps a persistent cache and serves the last good data while it refreshes ([api.ts](web/src/lib/api.ts)), so a sleeping API does not mean an empty page. A scheduled workflow wakes the API, and a Postgres advisory lock stops two instances ingesting at once ([IngestionCoordinator.cs](server/src/Orbit.Api/Jobs/IngestionCoordinator.cs)).

## Run it locally

Needs the .NET 10 SDK, Node 24 and a PostgreSQL database.

```bash
# API on http://localhost:5071. Migrations apply on start.
cd server/src/Orbit.Api
dotnet user-secrets set "ConnectionStrings:Postgres" "<your connection string>"
dotnet run --launch-profile http
```

```bash
# Web on http://localhost:3000
cd web
echo "ORBIT_API_URL=http://localhost:5071" > .env.local
npm install
npm run dev
```

The first news run starts shortly after the API does and takes a few minutes. Film and TV follow.

| Variable | Where | Purpose |
|---|---|---|
| `ConnectionStrings__Postgres` | API | Required. Database connection. |
| `AllowedOrigins` | API | Web origins allowed by CORS. |
| `Gemini__ApiKey` | API | Optional. Without it, stories show the most credible outlet's own excerpt. |
| `Admin__RefreshKey` | API | Optional. Enables the protected refresh endpoint. |
| `Tmdb__ApiKey` | API | Optional. Better artwork, audience ratings and availability. |
| `Reddit__ClientId`, `Reddit__ClientSecret` | API | Optional. One extra trend signal. |
| `Scheduling__*`, `Editorial__*` | API | Optional. Override intervals and thresholds. |
| `ORBIT_API_URL` | Web | Required. API address, used only on the server. |
| `ORBIT_REFRESH_KEY` | Web | Optional. Same value as `Admin__RefreshKey`. |

## Tests

```bash
cd server && dotnet test tests/Orbit.Tests
cd web && npm run lint
```

The .NET tests cover clustering, evidence floors, film and TV rules, summary grounding and feed parsing. `web/scripts/shots.mjs` and `web/scripts/qa.mjs` drive the site with Playwright for screenshots and interaction checks. The web app has no unit tests. CI runs the .NET tests, the linter and a type check.

## Project layout

| Path | Contents |
|---|---|
| `server/src/Orbit.Core` | Clustering, scoring, editorial rules, text handling |
| `server/src/Orbit.Api` | Endpoints, data access, source providers, scheduled jobs |
| `server/tests/Orbit.Tests` | xUnit tests |
| `web/src` | Next.js pages and components |
| `.github/workflows` | CI and the scheduled refresh |

## Data sources and attribution

| Source | Used for | Notes |
|---|---|---|
| Publisher RSS feeds | Headlines, excerpts, links, images | Only headlines and short excerpts are stored. Every story links to the original. The full list is in `SourceCatalog.cs`. |
| Wikidata (CC0) | Film candidates, release dates, recorded review scores | Scores for new releases can lag. |
| Wikipedia (CC BY-SA) and Wikimedia page views | Box office, premises, posters, reader interest | Film posters are non-free, low-resolution images, used for identification and credited. |
| TVmaze (CC BY-SA) | TV schedules, artwork, ratings | Credited in the app. |
| Know Your Meme and culture outlets (RSS) | Trend candidates and explanations | Titles, excerpts and links only. |
| Bluesky, Mastodon, Google Trends RSS | Evidence that a trend is spreading | Public endpoints, matched conservatively. |
| Google Gemini | Summaries, topic tags, impact assessment | Output is checked before it is stored. |

## Status and limitations

- Live, on free hosting. When the API has been asleep, content can be several hours old, and the page says when it was last refreshed.
- TikTok, Instagram, X and YouTube offer no open trend data, so they are not covered. The app says so.
- No source publishes verified streaming viewership, so none is shown.
- TMDB and Reddit are supported in code but not switched on in the live site.
- The number check catches invented figures. It cannot catch every way a summary could misread its sources, which is why the links are always there.
