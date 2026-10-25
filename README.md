# ORBIT

**Know what's happening. Understand why it matters. Watch only what's worth watching.**

ORBIT is a personal world-awareness app: a calm daily brief of the world's and technology's most consequential stories, the few films and series genuinely worth your time, and the internet-culture moments worth understanding. It's a PWA with distinct desktop and phone compositions.

- **Web** (`web/`): Next.js 16 (App Router), React 19, TypeScript, Tailwind CSS v4. Deployed on Vercel.
- **API** (`server/`): ASP.NET Core (.NET 10) minimal API, EF Core + PostgreSQL, background ingestion. Deployed on Render (Docker).
- **Database**: PostgreSQL on Neon.

## How it works

```
publisher RSS feeds ─┐                       ┌─ /api/briefing, /api/stories ─┐
Wikidata / Wikipedia ─┼─► ingestion jobs ─► Postgres ─► ranking + read models ─┼─► Next.js (server-rendered,
TVmaze, (TMDB)       ─┘   (cluster, score,             (personalised per       │    persistent fetch cache)
Gemini (synthesis)        synthesise, dedupe)           request)               └─ /api/titles, /api/search
```

**News** (`NewsPipeline`): fetch ~45 feeds from 35 publishers → normalise and dedupe URLs → cluster reports of the same event (TF-IDF cosine, gated by shared names) → score each story on impact, corroboration, reach, urgency, freshness, credibility and novelty → AI synthesis for the top stories → merge duplicates the clusterer missed → find lead images → prune.

**AI synthesis** (`StorySynthesizer`): Gemini sees only headlines and publisher excerpts and must cite report numbers for every fact. A validator then drops any fact without a citation and any sentence containing a number that isn't in the cited reporting; ungrounded headlines fall back to the most credible outlet's own headline. Claims and analysis are labelled as such in the UI.

**Internet Culture** (`CulturePipeline`): candidates come only from documentation and reporting — Know Your Meme's confirmed-entry and explainer RSS feeds plus 11 outlets that cover online culture (Daily Dot, The Verge creators/web, Wired culture, Rolling Stone, Vox, Mashable, Polygon, Kotaku, Dexerto, User Mag, Link in Bio, Embedded). Anniversary/retrospective posts are dropped at ingest. Reports are clustered into trends; `TrendWriter` (Gemini) explains each one (what it is, origin with certainty documented/attributed/unclear, meaning, usage, why now), classifies it (is it internet culture at all? meme / viral moment / slang / creator trend / online controversy) and screens it (excluded: harassment, doxxing, intimate imagery, dangerous challenges, anything exposing a private person or a child; sensitive: shown with neutral context, never as the lead, never in the brief). Evidence of spread comes from `ITrendSignalSource` adapters matched strictly by keyword (`TrendMatcher`): Bluesky's public trending topics, Mastodon trending hashtags (7-day usage, so growth is measured), Google's trending-searches RSS (US/CA/GB), and Reddit r/OutOfTheLoop when credentials are configured. `CultureScorer` applies the evidence floor and assigns a status (emerging / spreading / widespread / fading / resurfacing) only when measurements support it. TikTok, Instagram, X and YouTube offer no open trend data; the UI says so.

**Film & TV** (`EntertainmentPipeline`): candidates from Wikidata (films first released in the window, with articles in 12+ Wikipedia languages) and TVmaze (series with episodes airing ±3 weeks). Signals: Wikipedia page views (30-day, 7-day, trend), Wikipedia infobox box office, Rotten Tomatoes / Metacritic scores recorded on Wikidata, TVmaze current-season episode ratings, and (optionally) TMDB audience ratings and JustWatch availability. `TitleScorer` keeps popularity, quality and timing as separate labels; each reason shown is built from a measured number.

All thresholds and weights live in `EditorialOptions` (`server/src/Orbit.Core/Editorial/EditorialOptions.cs`) and can be overridden with configuration (`Editorial__News__MinSources=3`, etc.). `/api/methodology` publishes them and the in-app "How ORBIT decides" page renders them.

## Running locally

Prerequisites: .NET 10 SDK, Node 24, a PostgreSQL database (a Neon branch works well).

```bash
# API (port 5080)
cd server/src/Orbit.Api
dotnet user-secrets set "ConnectionStrings:Postgres" "postgresql://…"
dotnet user-secrets set "Gemini:ApiKey" "…"          # optional
dotnet user-secrets set "Admin:RefreshKey" "…"       # optional, enables POST /api/admin/refresh
ASPNETCORE_URLS=http://localhost:5080 dotnet run
```

Migrations apply on start. The first news cycle runs ~8 s after start and takes a few minutes (synthesis is the slow part); Film & TV runs after it.

```bash
# Web (port 3000)
cd web
printf 'ORBIT_API_URL=http://localhost:5080\nORBIT_REFRESH_KEY=…\n' > .env.local
npm install
npm run dev
```

Tests: `cd server && dotnet test tests/Orbit.Tests` (clustering, scoring floors, film/TV rules, synthesis grounding, feed parsing). Visual QA: `node web/scripts/shots.mjs http://localhost:3000 .shots / /world` (phone and desktop, light and dark; set `SCROLLS=0,800` for viewport captures). Interaction QA: `node web/scripts/qa.mjs http://localhost:3100` against `next start` (brief, depth toggle, save + persistence, scroll restoration on back, theme, preferences, search, watch status, manifest, service worker and offline fallback). Use Playwright's default headless Chromium only.

## Configuration

### API (Render environment)

| Variable | Required | Purpose |
|---|---|---|
| `ConnectionStrings__Postgres` | yes | Postgres connection (URI or key=value). |
| `AllowedOrigins` | yes | Comma-separated web origins for CORS. |
| `Gemini__ApiKey` | no | Enables AI-assisted synthesis and spoiler-free premises. Without it, stories show the most credible outlet's own excerpt and single-outlet stories can't clear the evidence floor. |
| `Gemini__Models__0..n` / `Gemini__DailyCallBudget` / `Gemini__MinIntervalMs` | no | Model chain (default `gemini-2.5-flash` → `gemini-flash-lite-latest` → `gemini-3.5-flash-lite` → `gemini-2.5-flash-lite`; a model whose daily free quota runs out is skipped until the next UTC day), 300 calls/day, 6.5 s between calls. |
| `Tmdb__ApiKey` | no | TMDB v3 key or v4 read token. Adds high-resolution posters/backdrops, TMDB audience ratings and JustWatch availability for CA, US, GB, AU, IN. **Not configured in the current deployment.** |
| `Reddit__ClientId` / `Reddit__ClientSecret` | no | A Reddit app (reddit.com/prefs/apps) for the r/OutOfTheLoop signal via the official Data API. **Not configured**; the adapter stays off without it. |
| `Admin__RefreshKey` | yes for scheduled refresh | Shared secret for `POST /api/admin/refresh` (header `X-Orbit-Key`). |
| `Scheduling__NewsIntervalMinutes` / `Scheduling__EntertainmentIntervalHours` / `Scheduling__CultureIntervalMinutes` | no | Defaults 30 / 8 h / 60. |

### Web (Vercel environment)

| Variable | Purpose |
|---|---|
| `ORBIT_API_URL` | Base URL of the API (server-side only; never sent to browsers). |
| `ORBIT_REFRESH_KEY` | Same secret as `Admin__RefreshKey`, used by the manual Refresh button's route handler. |

### GitHub Actions secrets

`ORBIT_API_URL` and `ORBIT_REFRESH_KEY`, used by `.github/workflows/refresh.yml`, which wakes the API every two hours (the free Render plan sleeps after 15 idle minutes) and triggers whatever is stale.

## Data sources, licences and limits

| Source | Used for | Notes |
|---|---|---|
| Publisher RSS feeds (BBC, Guardian, NYT, NPR, CBC, Globe and Mail, DW, France 24, Al Jazeera, Ars Technica, MIT Technology Review, IEEE Spectrum, The Verge, Wired… full list in `SourceCatalog.cs`) | Headlines, excerpts, links, images | Only headlines, short excerpts and links are stored; every story links to the original. AP and Reuters have no public feeds and aren't included. |
| Google Gemini | Neutral synthesis, topic tags, impact/urgency assessment, film/TV premises | Grounding-checked; free tier limits apply (budgeted per day). |
| Wikidata (CC0) | Film candidates, release dates, recorded RT/Metacritic scores, TVmaze↔Wikipedia mapping | Review scores lag for brand-new releases until Wikidata editors record them. |
| Wikipedia (CC BY-SA) + Wikimedia page views | Box office (infobox), premise source text, poster images, attention signal | Film posters on Wikipedia are non-free and low-resolution; used for identification and credited. Configure TMDB for proper artwork. Page views measure interest, not viewership. |
| Know Your Meme + internet-culture outlets (RSS) | Trend candidates, explanations, images, source links | Titles, short excerpts and links only. |
| Bluesky public API, Mastodon public API, Google Trends RSS | Evidence that a trend is spreading | Public, unauthenticated, documented endpoints; matched conservatively. No TikTok/Instagram/X/YouTube data. |
| TVmaze (CC BY-SA) | TV schedules, artwork, episode ratings, popularity weight | Credited in the UI; hotlinking is permitted by TVmaze. |
| TMDB / JustWatch (optional) | Artwork, audience ratings, streaming availability | Requires a key; without one ORBIT says availability is unverified and links to JustWatch rather than guessing. |

No source provides verified streaming viewership numbers, so ORBIT never shows any.

## Deployment

- **API**: Render web service (Docker, root `server/`, health check `/health`). Pushes to `main` that touch `server/` redeploy. Render environment changes need a manual deploy to apply.
- **Web**: `cd web && vercel deploy --prod`.
- **Database**: Neon project `orbit`; `main` branch for production, `dev` for local work.
