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
automatically when `GOOGLE_CLOUD_PROJECT` isn't set — spec section 50). Cloud Run deployment
(spec Phase 9) hasn't happened yet.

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
real Firestore/GCS when `GOOGLE_CLOUD_PROJECT` is configured.

## Testing

```bash
dotnet test
```

Includes unit tests, `WebApplicationFactory`-based API integration tests
(`tests/.../Integration/`), and a real-ffmpeg render test — the latter two no-op (not fail) if
`ffmpeg`/`ffprobe` aren't on PATH, so the suite stays portable.
