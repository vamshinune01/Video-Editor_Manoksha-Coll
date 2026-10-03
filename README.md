# Collection Media Processor

Internal tool: batch product photos → voice-dictated price overlays → one rendered MP4.
See `Collection_Media_Processor_Implementation_Spec_v1.md` (owner's spec) for the full
requirements — that document is the source of truth for this build.

## Status

Backend-only repo — Flutter lives in a separate repository (spec sections 5/6).

Phases 1-4 complete (Backend Foundation, Image/Batch Backend, Price Parsing, FFmpeg Processor),
plus the revised Phase 7 (spec sections 56-67): scheduled cleanup, short-lived (10-minute)
video history, and real Google Cloud integration — Firestore, GCS, and Speech-to-Text are all
wired up and verified end-to-end against the dedicated GCP project (`project-aa5a50e0-6519-47f7-b94`,
`us-central1`). Local dev still works with zero GCP dependency (local in-memory fakes swap in
automatically when `GOOGLE_CLOUD_PROJECT` isn't set — spec section 50).

**Deployed** (spec Phase 9): Cloud Run, verified end-to-end including a real 25-image/1080p
batch. Service URL: `https://collection-media-processor-1048022657751.us-central1.run.app`.
Locked down behind a required `X-Api-Key` header (see "Deployment" below) — the Flutter app
will need this key to call the API.

## Solution layout

```
CollectionMediaProcessor.sln
src/
  CollectionMediaProcessor.Domain/          # entities, enums, value objects — no external dependencies
  CollectionMediaProcessor.Application/     # interfaces (ISpeechToTextService, IVideoProcessor,
                                             # ITemporaryMediaStore, IJobManager, IPriceParser,
                                             # IVideoHistoryRepository, IVideoObjectStore,
                                             # IHistoryCleanupService), config options
  CollectionMediaProcessor.Infrastructure/  # concrete implementations (local-only for now)
  CollectionMediaProcessor.Api/             # ASP.NET Core Web API host
tests/
  CollectionMediaProcessor.Tests/           # unit tests + Integration/ (WebApplicationFactory)
```

## API surface

```
GET    /api/health
POST   /api/jobs
GET    /api/jobs/{jobId}
DELETE /api/jobs/{jobId}
POST   /api/jobs/{jobId}/images
PUT    /api/jobs/{jobId}/images/{imageId}
DELETE /api/jobs/{jobId}/images/{imageId}
POST   /api/jobs/{jobId}/render          # 202 Accepted, runs in the background
GET    /api/jobs/{jobId}/result          # download while the job is still around
POST   /api/jobs/{jobId}/images/{imageId}/speech-price   # audio in, parsed price out

GET    /api/history                      # non-expired completed videos only
GET    /api/history/{jobId}
GET    /api/history/{jobId}/video
DELETE /api/history/{jobId}               # idempotent early deletion
```

A completed video is retained in history for `HistoryRetentionMinutes` (default 10) after
`CompletedAt`, then a background worker (`CleanupBackgroundService`) deletes the video object,
the job's temporary workspace, and the history record together — idempotently, tolerating any
one of those already being gone.

Per-image segments render **concurrently** (bounded by CPU count, `MaxConcurrentRenderSegments`
to override), each `ffmpeg` process pinned to one thread via `-threads` so N concurrent
processes use N threads total instead of each auto-multithreading and oversubscribing the CPU.
Cut a real 25-image/1080p batch from 76s to 44s on 2 vCPUs. This needs headroom above the naive
"1 encode's worth" of memory — deployed at 4Gi after hitting an OOM kill at 2Gi with 2 concurrent
1080p encodes (see git history for the incident). If you raise `MaxConcurrentRenderSegments` or
`VideoWidth`/`VideoHeight`, watch Cloud Run's memory metrics before assuming 4Gi still covers it.

## Requirements

- .NET 8 SDK
- FFmpeg + ffprobe on PATH (`FFMPEG_PATH`/`FFPROBE_PATH`-configurable). Any standard build
  works — video rendering does **not** need `drawtext`/fontconfig/freetype support, since
  price-overlay text is rendered separately as a transparent PNG via SkiaSharp (MIT-licensed)
  and composited by FFmpeg's `overlay` filter. See `Infrastructure/Video/OverlayRenderer.cs`.
- SkiaSharp needs at least one of its font fallbacks (Arial/Helvetica/DejaVu Sans/Liberation
  Sans/...) available on the host. macOS/Windows dev machines have this out of the box; a
  minimal Linux container (the eventual Cloud Run target) will need a font package installed
  (e.g. `fonts-dejavu-core`) — a note for Phase 8 deployment, not needed for local dev.

## Running locally

```bash
dotnet build
dotnet run --project src/CollectionMediaProcessor.Api
```

Then check:

```bash
curl http://localhost:5299/api/health
# {"status":"Healthy"}
```

## Configuration

Defaults live in `src/CollectionMediaProcessor.Api/appsettings.json` under `MediaProcessing`.
They can be overridden with flat environment variables (spec section 41):

```
TEMP_MEDIA_ROOT
MAX_BATCH_IMAGES
MAX_IMAGE_SIZE_MB
VIDEO_WIDTH
VIDEO_HEIGHT
VIDEO_FPS
DEFAULT_IMAGE_DURATION_SECONDS
FFMPEG_PATH
FFMPEG_TIMEOUT_SECONDS
MAX_CONCURRENT_RENDER_SEGMENTS
HISTORY_RETENTION_MINUTES
CLEANUP_INTERVAL_SECONDS
```

## GCP configuration (optional — falls back to local fakes when unset)

```
GOOGLE_CLOUD_PROJECT   # e.g. project-aa5a50e0-6519-47f7-b94 — presence of this is the switch
GCS_BUCKET_NAME        # e.g. project-aa5a50e0-6519-47f7-b94-temp-videos
```

When `GOOGLE_CLOUD_PROJECT` is set, the app uses real Firestore (`videoHistory` collection),
real GCS (objects under `temporary-videos/{jobId}/...` in the configured bucket), and real
Google Cloud Speech-to-Text. When it's unset, `InMemoryVideoHistoryRepository`,
`LocalVideoObjectStore`, and `NotConfiguredSpeechToTextService` are used instead — everything
except voice price entry still works locally with zero GCP dependency (spec section 50).

Authentication is via Application Default Credentials (`gcloud auth application-default login`,
then `gcloud auth application-default set-quota-project <project-id>` — the quota project step
is easy to miss and causes a `PermissionDenied` on Speech-to-Text specifically). No service
account key files are used or should ever be committed — see `.gitignore`.

**No secrets are committed to this repo.** No `GOOGLE_APPLICATION_CREDENTIALS` key file is used
locally (ADC handles it); a real deployment (Cloud Run) would instead use the service's
attached service account — still no key file.

## Media storage & history

Uploaded/generated media is written under `TEMP_MEDIA_ROOT` (default: `temp-media/`,
git-ignored). There is no database and no permanent media archive — completed videos are only
retained for a short (10-minute) history window (spec section 56). `IVideoHistoryRepository`/
`IVideoObjectStore` keep this swappable (spec section 49/65 item 5): local fakes for dev/tests,
real Firestore/GCS when `GOOGLE_CLOUD_PROJECT` is configured. Firestore TTL is enabled on
`videoHistory.expiresAt` as the secondary safety net spec section 60 asks for — the app's own
`CleanupBackgroundService` remains the primary, timely deletion path (Firestore TTL deletion
timing isn't guaranteed to be prompt, and doesn't touch the GCS object at all).

## Deployment

Deployed to Cloud Run in `us-central1` via the repo's `Dockerfile` (Debian-based .NET 8 runtime
image with `ffmpeg` and `fonts-dejavu-core` installed — no drawtext/fontconfig dependency needed
per the note above).

**Use `./scripts/deploy.sh <version>` to deploy** (e.g. `./scripts/deploy.sh v6`) — it builds,
pushes, and deploys in one step, and always re-pins the scaling flags below explicitly. Do not
deploy with a bare `gcloud run deploy` that omits them: Cloud Run deploy flags are sticky, so
leaving `--min-instances` off just carries over whatever the previous revision had. That's
exactly how this service once ended up stuck at `--min-instances=1` (billed 24/7 for weeks)
despite this doc always having said `0` — see git history for the incident. The script is the
single source of truth now; the equivalent raw commands, for reference only, are:

```bash
docker buildx build --platform linux/amd64 \
  -t us-central1-docker.pkg.dev/project-aa5a50e0-6519-47f7-b94/collection-media-processor/api:vN \
  --push .

gcloud run deploy collection-media-processor \
  --image=us-central1-docker.pkg.dev/project-aa5a50e0-6519-47f7-b94/collection-media-processor/api:vN \
  --region=us-central1 \
  --service-account=cmp-cloud-run@project-aa5a50e0-6519-47f7-b94.iam.gserviceaccount.com \
  --cpu=2 --memory=4Gi --no-cpu-throttling --min-instances=0 --max-instances=2 --timeout=300 \
  --allow-unauthenticated
```

(`GOOGLE_CLOUD_PROJECT`, `GCS_BUCKET_NAME`, and `API_KEY` are already set on the live service and
carry over automatically — no need to repeat `--set-env-vars` on routine deploys. Only pass it
again if one of those three actually needs to change.)

Notes on choices made here:

- **`--platform linux/amd64` is required** when building on Apple Silicon — Cloud Run runs
  x86_64, and a locally-built ARM64 image won't run there.
- **`--no-cpu-throttling`** is not optional for this app: `POST /render` returns `202` and keeps
  rendering in a background task after the response is sent. Without CPU always allocated,
  Cloud Run may starve that background work once it considers the request "done".
- **`--memory=4Gi`** — needed for concurrent segment rendering (see the History section above);
  2Gi triggered a real OOM kill under 2 concurrent 1080p encodes.
- **`--min-instances=0`** (scale-to-zero) was chosen over `--min-instances=1` to avoid a
  continuous baseline cost, accepting a small risk that a render could theoretically be cut
  short if the instance is recycled between the `202` and completion. Revisit under real load.
  This flag got silently dropped once already (a deploy without it carried forward a stale
  `min-instances=1` from earlier cold-start testing, running up a real multi-week bill) — always
  deploy via `./scripts/deploy.sh`, which re-asserts it every time, rather than a manual command.
- **`--max-instances=2`** — right-sized for a 2-person home-business tool; no need for Cloud
  Run's default higher headroom when concurrent usage will realistically never exceed 2.
- **`--allow-unauthenticated` is intentional and safe here** — Cloud Run's own IAM layer stays
  open (avoiding the need to build Google ID-token fetching into a not-yet-built Flutter app),
  but the app itself requires a matching `X-Api-Key` header on every request except
  `/api/health` (`Api/Middleware/ApiKeyMiddleware.cs`). `API_KEY` is a Cloud Run env var, never
  committed to this repo. The Flutter app needs this key to call the API. Rotate it with
  `gcloud run services update collection-media-processor --update-env-vars="API_KEY=<new value>"`.
  The check is presence-based — a local dev run without `API_KEY` set stays fully open, exactly
  as before (confirmed by the existing integration test suite, which never sets it).
- The runtime service account (`cmp-cloud-run`) has only `roles/datastore.user` (project-wide,
  Firestore has no narrower grain) and `roles/storage.objectAdmin` scoped to just the one
  temp-videos bucket — not broad Storage/Editor access. No dedicated IAM role is needed for
  Speech-to-Text.

## Testing

```bash
dotnet test
```

Includes unit tests, `WebApplicationFactory`-based API integration tests
(`tests/.../Integration/`), and a real-ffmpeg render test — the latter two no-op (not fail) if
`ffmpeg`/`ffprobe` aren't on PATH, so the suite stays portable.
