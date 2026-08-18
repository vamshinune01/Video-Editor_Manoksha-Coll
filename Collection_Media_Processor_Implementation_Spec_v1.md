# Collection Media Processor — Product & Engineering Specification
## Version 1.0 — Source of Truth for Implementation

**Status:** Draft for implementation  
**Primary client:** Private/internal collection-agency workflow  
**Mobile:** Flutter  
**Backend:** ASP.NET Core / .NET 8 Web API  
**Cloud:** Google Cloud Platform (new/dedicated GCP account only)  
**Speech-to-text:** Google Cloud Speech-to-Text  
**Video processing:** FFmpeg  
**Persistent database:** None in V1  
**Media retention:** Temporary only; delete after successful delivery and cleanup  
**Primary implementation agent:** Claude Code

---

# 1. Purpose

Build a private mobile application used to process batches of product/collection images.

The application must let a user:

1. Select multiple images from the mobile gallery.
2. Put selected images into an ordered processing pipeline.
3. Open each image one at a time.
4. Tap a microphone and speak a price such as:
   - “350 dollars plus shipping”
   - “220 dollars plus shipping”
   - “120 dollars plus shipping”
5. Convert the spoken input into text in near real time.
6. Normalize the spoken price into a clean display value such as `$350 + Shipping`.
7. Immediately display the price over the current image.
8. Move to the next image quickly, preferably through swipe/Auto Next.
9. Edit the price text manually if necessary.
10. Drag the price text to a better position.
11. Change text size and color.
12. Apply default styling to subsequent images.
13. Review the batch and its completion status.
14. Generate a high-quality video from the processed images.
15. Receive the final video.
16. Delete temporary backend/media data after successful completion.

This is an internal utility, not a public SaaS product.

---

# 2. Critical Constraints

## 2.1 No old GCP account

The implementation MUST NOT automatically use any existing or previously configured GCP project.

The application must be designed to use a NEW, dedicated GCP account/project supplied by the owner.

Claude Code must:

- Never assume an existing GCP project.
- Never search for or reuse old project IDs.
- Never reuse old service accounts.
- Never reuse old API keys.
- Never reuse old storage buckets.
- Never deploy against an existing project without explicit user confirmation.

When a GCP service becomes necessary, Claude Code must stop and ask the owner for the new GCP project/account details.

Credentials must never be committed to source control.

Use environment variables / local secret files ignored by Git / Google Secret Manager where appropriate.

---

# 3. Product Philosophy

Keep the system intentionally simple.

Do NOT introduce:

- User registration
- Login
- Multi-tenant architecture
- Persistent business database
- Customer history
- Cloud media archive
- Social sharing platform
- Payments
- Subscription billing
- Admin dashboard
- AI training
- Complex ML pipelines

The application exists to solve one workflow extremely well:

**Images → Voice Price Entry → Editable Overlay → Ordered Batch → High-Quality Video → Cleanup**

---

# 4. V1 Functional Requirements

## 4.1 Batch Image Selection

The mobile app must allow the user to:

- Open the device gallery.
- Select multiple images.
- Select at least 20–30 images in a batch.
- Support larger batches where device memory permits.
- Preserve the user's selection order where the platform supports it.
- Show thumbnails immediately after selection.
- Reorder images if needed.
- Remove an image from the batch.
- Add additional images before processing begins.

Each image becomes a pipeline item.

### Pipeline states

Each image should have a state:

- `Pending`
- `Editing`
- `Completed`
- `Error`

The UI should visually distinguish these states.

---

# 5. Pipeline UI

The application must provide a batch pipeline view.

Example:

`[Image 1] [Image 2] [Image 3] [Image 4] ...`

The user can:

- Swipe through images.
- Tap any thumbnail.
- Jump directly to an image.
- See which images are completed.
- See which images are pending.
- See which image is currently active.

Recommended indicators:

- Pending = neutral
- Active = highlighted
- Completed = green indicator/check
- Error = red indicator

The exact visual colors may be adjusted during UI implementation.

---

# 6. Image Editing Screen

The active image should occupy most of the screen.

Overlay:

`$350 + Shipping`

The overlay must be draggable.

The user should be able to:

- Drag the overlay.
- Tap/edit the text.
- Change font size.
- Change text color.
- Optionally change font weight.
- Reset position.
- Reset styling.

Do not implement automatic AI object detection for text placement in V1.

Manual drag positioning is sufficient.

---

# 7. Default Text Style

The application must maintain a default text style.

At minimum:

- Font size
- Text color
- Font weight
- Position

The owner will define the preferred default size/style during implementation.

When the default style is changed, the application should support applying the style to:

- Current image only, OR
- Subsequent images, OR
- Entire current batch

The implementation should make this behavior explicit in the UI.

---

# 8. Voice Input

The user taps a microphone button.

Example:

User says:

> “Three hundred fifty dollars plus shipping.”

The application should show interim recognition while the user is speaking when supported.

Final recognized text should be normalized into:

`$350 + Shipping`

Other examples:

- “Four fifty plus shipping” → `$450 + Shipping`
- “Two hundred twenty dollars plus shipping” → `$220 + Shipping`
- “One twenty plus shipping” → `$120 + Shipping`

The system should support natural spoken price variations.

---

# 9. Speech Processing Architecture

Use Google Cloud Speech-to-Text.

Do not use Azure Speech unless explicitly requested later.

The architecture should support streaming/interim recognition where practical.

Important:

Speech recognition and price normalization are separate responsibilities.

### Speech layer

Audio → recognized text

### Normalization layer

Recognized text → structured price

Example internal model:

```text
PriceValue: 350.00
Currency: USD
ShippingIncluded: true
DisplayText: "$350 + Shipping"
```

Do not store this permanently.

---

# 10. Price Parsing

Create a dedicated price parsing/normalization component.

It must handle:

- Numeric speech
- Number words
- “dollars”
- “bucks”
- “plus shipping”
- “with shipping”
- “shipping”
- Decimal prices where reasonably possible

Examples:

`350 dollars plus shipping`

→

```text
PriceValue = 350
Currency = USD
ShippingIncluded = true
DisplayText = "$350 + Shipping"
```

If recognition confidence is poor or parsing is ambiguous, do NOT silently generate an incorrect price.

Instead:

- Keep the recognized text visible.
- Let the user edit it.
- Allow retry.

---

# 11. Auto Next

V1 should support an Auto Next option.

Recommended flow:

1. User opens Image 1.
2. Taps microphone.
3. Says price.
4. Recognized price appears.
5. User sees the result.
6. After confirmation/short delay, application moves to Image 2.
7. User repeats.

Auto Next must be optional.

Manual mode must also exist.

---

# 12. Undo / Correction

The user must be able to undo the latest price assignment.

At minimum:

- Undo current change.
- Re-record voice.
- Manually edit price.

Do not make a mistaken voice recognition result permanently destructive.

---

# 13. Manual Text Editing

Voice input is the primary method, but manual editing is mandatory.

The user must be able to tap the displayed price and modify it.

Example:

Voice produces:

`$350 + Shipping`

User changes it to:

`$375 + Shipping`

The modified value becomes the current image's final value.

---

# 14. Preview

Before generating the final video, provide a batch review screen.

The user should be able to:

- See processed images.
- See price overlays.
- Verify order.
- Identify incomplete images.
- Return to any image.
- Confirm the batch.

Optional lightweight preview generation can be added if it does not significantly increase infrastructure cost.

Do not generate expensive full-quality video just for preview.

---

# 15. Video Generation

Use FFmpeg.

Each processed image should become a short video segment.

Default duration:

**3 seconds per image**

Example:

30 images × 3 seconds = approximately 90-second video.

The generated video should:

- Preserve good image quality.
- Apply the final text overlay.
- Maintain the chosen text position.
- Maintain the chosen font/color/style.
- Preserve the selected image order.
- Concatenate all segments into one final video.

---

# 16. Video Quality

Quality must be prioritized over unnecessary complexity.

Target:

- 1080p output where source images and processing resources allow.
- H.264 video.
- AAC audio if an audio track is added.
- Appropriate mobile-compatible MP4 container.
- Avoid unnecessary recompression.
- Preserve aspect ratio.
- Avoid image stretching.

If images have different aspect ratios, use a consistent strategy.

Default strategy:

- Preserve the image.
- Fit inside the target canvas.
- Avoid cropping important product content.
- Use a neutral background/padding when required.

The exact canvas strategy should be configurable later.

---

# 17. Optional Future Video Enhancements

Not required for V1:

- Transitions
- Background music
- Zoom/pan effects
- AI image animation
- Image-to-video generation
- Motion effects
- Templates
- Watermarks
- Logo overlays

These belong to V2+ unless explicitly pulled into V1 later.

---

# 18. Background Video Processing

Video generation must NOT block the mobile UI.

The backend should create a processing job.

Conceptually:

```text
Mobile
  |
  | Create video job
  v
.NET API
  |
  v
Temporary media workspace
  |
  v
FFmpeg processor
  |
  v
Final MP4
  |
  v
Mobile download/stream
```

The mobile app should display:

- Uploading
- Processing
- Progress where measurable
- Completed
- Failed

The app must remain responsive.

---

# 19. Job Model

No database is required in V1.

Use an in-memory job manager or equivalent temporary job state.

A job may contain:

```text
JobId
Status
Progress
CreatedAt
UpdatedAt
Error
TemporaryWorkspace
OutputFile
```

The job exists only for the duration of processing.

If the process/server restarts, temporary jobs may be lost.

This is acceptable for V1 because there is no history requirement.

---

# 20. Storage Strategy

Avoid permanent media storage.

Temporary source/intermediate files may exist during processing. The final generated MP4 is
different: it must remain available for the 10-minute history window after successful
generation (see section 56).

Recommended lifecycle:

```text
Upload
↓
Temporary workspace
↓
Processing
↓
Final MP4
↓
Store final MP4 temporarily
↓
Create 10-minute history record
↓
Video available to mobile
↓
10-minute expiration
↓
Delete final MP4
↓
Delete Firestore history record
↓
Delete any remaining temporary/intermediate files
```

Cleanup must occur after expiration, explicit deletion, or failure.

Also implement cleanup for failed/abandoned jobs.

Use a scheduled cleanup mechanism where appropriate to remove orphaned temporary files.

See sections 56-61 for the authoritative retention design.

---

# 21. Database Decision — SUPERSEDED BY SECTION 56

The original V1 decision to use no database is no longer fully applicable.

The application now requires short-lived completed-video history.

Use Firebase Firestore only for this temporary history metadata.

There is still no need for PostgreSQL or SQL Server.

See sections 56-67 for the authoritative revised persistence, retention, cleanup, and
deployment requirements.

---

# 22. Backend Technology

Use:

**ASP.NET Core .NET 8 Web API**

Recommended architecture:

```text
CollectionMediaProcessor.Api
CollectionMediaProcessor.Application
CollectionMediaProcessor.Domain
CollectionMediaProcessor.Infrastructure
```

Use Clean Architecture principles, but do not over-engineer.

---

# 23. Backend Responsibilities

The backend should handle:

- Health checks
- Temporary upload handling
- Speech-related orchestration where needed
- Price normalization
- Image processing
- Overlay generation
- Video job creation
- FFmpeg execution
- Job status
- Final output delivery
- Temporary file cleanup
- Error handling
- Logging

The mobile application should handle:

- Gallery selection
- Pipeline UI
- Image preview
- Microphone interaction
- Dragging overlay
- Style controls
- User workflow
- Job progress display

---

# 24. Suggested API Surface

Keep APIs small.

## Health

`GET /api/health`

Response:

```json
{
  "status": "Healthy"
}
```

Used by the mobile connection indicator.

---

## Create Job

`POST /api/jobs`

Creates a temporary processing job.

---

## Upload Image

`POST /api/jobs/{jobId}/images`

Uploads a temporary image.

---

## Update Image Metadata

`PUT /api/jobs/{jobId}/images/{imageId}`

Stores temporary metadata such as:

- Display text
- Position
- Font size
- Color
- Font weight
- Order

No permanent persistence.

---

## Start Video Generation

`POST /api/jobs/{jobId}/render`

Starts FFmpeg processing.

---

## Job Status

`GET /api/jobs/{jobId}`

Returns:

```json
{
  "jobId": "...",
  "status": "Processing",
  "progress": 65
}
```

---

## Download Result

`GET /api/jobs/{jobId}/result`

Returns the generated MP4.

---

## Cleanup

`DELETE /api/jobs/{jobId}`

Explicitly deletes temporary job data.

The server should also automatically clean up after successful delivery.

---

# 25. Connection Indicator

The mobile app must show a small server-status indicator.

States:

- Green = server reachable
- Yellow = checking/connecting
- Red = server unavailable

On application startup:

1. App starts.
2. Call `/api/health`.
3. Show appropriate state.
4. Optionally measure response time.

The indicator should be small and unobtrusive.

Optional tap behavior:

- Connected
- Response time
- Last checked

---

# 26. Flutter Architecture

Use Flutter.

Recommended structure:

```text
lib/
  core/
    config/
    networking/
    errors/
    utilities/
    theme/

  features/
    batch/
      data/
      domain/
      presentation/

    image_editor/
      data/
      domain/
      presentation/

    speech/
      data/
      domain/
      presentation/

    video/
      data/
      domain/
      presentation/

    health/
      data/
      domain/
      presentation/

  shared/
    widgets/
    models/
```

Use a consistent state-management approach.

Do not mix networking, UI, and business logic in widgets.

---

# 27. Mobile Screens

V1 screens:

## 27.1 Home / Batch Selection

Contains:

- Select images
- Current server status
- Batch count

## 27.2 Pipeline / Editor

Contains:

- Main image
- Price overlay
- Microphone
- Recognized text
- Next/Previous
- Thumbnail pipeline
- Drag controls
- Style controls
- Undo
- Auto Next toggle

## 27.3 Review

Contains:

- All images
- Completion state
- Edit button
- Generate Video button

## 27.4 Processing

Contains:

- Progress
- Status
- Cancel if safely supported

## 27.5 Result

Contains:

- Final video preview
- Save/share action
- Finish/Cleanup

---

# 28. Image Overlay Model

Each image needs temporary state similar to:

```text
ImageId
OriginalFile
Order
PriceValue
Currency
DisplayText
PositionX
PositionY
FontSize
TextColor
FontWeight
Status
```

These values exist only during the current batch.

---

# 29. Position System

Do not store raw screen pixels as the only representation.

Use normalized coordinates where possible.

Example:

```text
X = 0.72
Y = 0.15
```

This allows the same overlay position to be rendered correctly on different device sizes and video resolutions.

Flutter converts normalized coordinates into screen coordinates.

FFmpeg/rendering converts normalized coordinates into output-video coordinates.

This is important.

---

# 30. Dragging Behavior

The price overlay must be draggable.

Rules:

- Smooth drag.
- Stay inside safe boundaries.
- Do not allow the user to drag the entire overlay outside the image.
- Persist the position for the current image.
- Provide Reset Position.

Optional:

- Snap-to-center
- Snap-to-safe-margin

These are low-cost enhancements.

---

# 31. Batch Style Application

Support:

### Current image

Apply style to current image only.

### Remaining images

Apply style to all images not yet completed.

### Entire batch

Apply style to all current images.

This avoids repetitive work.

---

# 32. Error Handling

Errors must be user-friendly.

Examples:

Speech error:

`Couldn't understand the price. Please try again.`

Server unavailable:

`Server is unavailable. Check your connection.`

Video failure:

`Video generation failed. Your images are still available in this batch.`

Upload failure:

`Image upload failed. Retry this image.`

Never expose raw stack traces to the user.

---

# 33. Logging

Backend logging:

- Request start/end
- Job ID
- Image processing events
- FFmpeg start/end
- Processing duration
- Errors
- Cleanup events

Do NOT log:

- Raw microphone audio
- Sensitive image contents
- Credentials
- API keys

Use structured logging.

---

# 34. Security

Even though this is an internal application:

- Validate uploaded file types.
- Validate file size.
- Generate server-side file names.
- Never trust client file names.
- Prevent path traversal.
- Restrict temporary directories.
- Never execute arbitrary client-provided FFmpeg commands.
- Build FFmpeg arguments from validated values.
- Use HTTPS in deployed environments.
- Keep secrets outside source code.

---

# 35. FFmpeg Security

Never construct shell commands by blindly concatenating user input.

Use a controlled process invocation API.

Validate:

- File paths
- Font paths
- Text length
- Coordinates
- Font size
- Color values

Escape/filter text correctly for FFmpeg.

This is a critical implementation requirement.

---

# 36. Temporary File Cleanup

Cleanup is mandatory.

Cleanup should happen:

1. After successful video delivery.
2. After explicit job deletion.
3. After failed processing.
4. After job timeout.
5. During periodic orphan cleanup.

Do not leave uploaded images on the server indefinitely.

---

# 37. Cost Control

Cost is an explicit architectural requirement.

Do not introduce cloud infrastructure unless necessary.

Use GCP only where it provides real value.

Expected cloud-dependent functionality:

- Google Cloud Speech-to-Text
- Optional cloud compute/storage depending on deployment design

Video processing should avoid unnecessarily expensive GPU infrastructure.

FFmpeg CPU processing is acceptable for V1.

Do not add:

- Kubernetes
- GPU clusters
- BigQuery
- Cloud SQL
- Redis
- Pub/Sub
- Service Bus equivalents
- Complex distributed queues

unless a real requirement emerges.

---

# 38. GCP Deployment

GCP deployment must be designed around the NEW dedicated GCP account.

Possible V1 backend deployment:

- Cloud Run for .NET API
- Temporary filesystem for processing where feasible
- Cloud Storage only if needed for reliable transfer/large temporary files

The implementation must first evaluate whether Cloud Run local temporary storage is sufficient for the expected batch size.

If not, introduce a temporary GCS bucket with lifecycle deletion rules.

Do not create permanent media archives.

---

# 39. GCP Setup Gate

Before any GCP setup:

Claude Code must ask:

1. What is the new GCP project ID?
2. Which billing account should be used?
3. Which region should be used?
4. Confirm that this is the new dedicated project.
5. Confirm required APIs before enabling them.

Do not guess.

Do not enable unrelated APIs.

---

# 40. Required GCP APIs

Only enable services actually required.

Likely:

- Speech-to-Text API
- Cloud Run API
- Artifact Registry API
- Cloud Storage API only if required

Do NOT enable unrelated APIs automatically.

---

# 41. Environment Configuration

Use environment configuration.

Example conceptual variables:

```text
ASPNETCORE_ENVIRONMENT
GOOGLE_CLOUD_PROJECT
GOOGLE_APPLICATION_CREDENTIALS
TEMP_MEDIA_ROOT
FFMPEG_PATH
MAX_BATCH_IMAGES
MAX_IMAGE_SIZE_MB
VIDEO_WIDTH
VIDEO_HEIGHT
VIDEO_FPS
DEFAULT_IMAGE_DURATION_SECONDS
```

Never commit secrets.

---

# 42. Configuration Defaults

Recommended starting defaults:

```text
Default image duration = 3 seconds
Currency = USD
Shipping label = + Shipping
Default output = MP4
Codec = H.264
Target resolution = 1080p where feasible
```

The owner may change these later.

---

# 43. V1 Out of Scope

Do not implement these in V1 unless explicitly approved:

- User accounts
- Authentication
- Database
- Persistent history
- Cloud media archive
- AI object detection
- Automatic empty-space detection
- AI image-to-video generation
- Background music
- Advanced transitions
- Multi-user collaboration
- Billing
- SaaS tenancy
- Analytics dashboard
- Admin portal
- Push notifications
- Social media publishing
- OCR
- Automatic product recognition

---

# 44. V2 Candidates

V2 may include:

1. Smart text placement.
2. AI-based empty-space detection.
3. Product/object detection.
4. Better image-to-video animation.
5. Background music.
6. Transitions.
7. Templates.
8. Watermark/logo.
9. Saved style presets.
10. Video history if actually needed.
11. Cloud job queue for larger workloads.
12. Persistent storage if business requirements change.

---

# 45. Recommended Development Order

Do NOT build everything simultaneously.

## Phase 0 — Specification Freeze

- Confirm requirements.
- Confirm V1/V2 boundary.
- Confirm defaults.
- Confirm architecture.
- Confirm GCP isolation rule.

## Phase 1 — Backend Foundation

Build:

- .NET solution
- Clean project structure
- Configuration
- Dependency injection
- Health endpoint
- Logging
- Error handling
- Temporary workspace manager

No GCP deployment yet.

## Phase 2 — Image/Batch Backend

Build:

- Job creation
- Image upload
- Image metadata
- Temporary file handling
- Validation
- Cleanup

## Phase 3 — Price Normalization

Build:

- Price parsing domain logic
- Unit tests
- Normalization
- Display formatting

This should work independently of Google Speech.

## Phase 4 — FFmpeg Processor

Build:

- Image-to-3-second-video conversion
- Text overlay
- Positioning
- Font size
- Color
- Concatenation
- MP4 output

Test locally first.

## Phase 5 — Flutter UI

Build:

- Gallery selection
- Pipeline
- Image editor
- Drag overlay
- Style controls
- Undo
- Auto Next
- Review screen

## Phase 6 — Flutter ↔ .NET Integration

Connect:

- Health
- Job creation
- Image upload
- Metadata
- Render
- Status
- Download

## Phase 7 — Google Speech-to-Text

Only now configure Google Cloud.

Implement:

- Microphone permission
- Streaming/interim recognition
- Final recognition
- Price normalization
- Error/retry

## Phase 8 — GCP Deployment

Only after local functionality is stable:

- Create/use the NEW dedicated GCP project.
- Enable only required APIs.
- Deploy backend.
- Configure secrets.
- Configure temporary storage.
- Test production endpoint.

## Phase 9 — End-to-End Testing

Test:

- 1 image
- 5 images
- 20 images
- 30 images
- Different image sizes
- Different aspect ratios
- Incorrect speech
- Network interruption
- Server unavailable
- FFmpeg failure
- Cleanup
- Large output
- App restart during processing

## Phase 10 — Optimization

Measure:

- API latency
- Speech latency
- Upload time
- FFmpeg processing time
- Memory usage
- CPU usage
- GCP cost

Only optimize based on measurements.

---

# 46. Testing Requirements

## Unit Tests

Required for:

- Price parser
- Price formatter
- Coordinate conversion
- Configuration validation
- Job state transitions
- File validation

## Integration Tests

Required for:

- API health
- Job creation
- Upload
- Metadata update
- Render
- Status
- Download
- Cleanup

## End-to-End

Required:

```text
Gallery
→ Select 20 images
→ Enter 20 prices by voice
→ Edit at least 2
→ Drag overlays
→ Change style
→ Review
→ Render
→ Download
→ Verify video
→ Verify cleanup
```

---

# 47. Acceptance Criteria

V1 is complete only when all are true:

- User can select multiple gallery images.
- At least 20–30 images can be processed reliably under expected device/server limits.
- Images appear in an ordered pipeline.
- User can navigate image-by-image.
- Microphone captures speech.
- Google Speech-to-Text produces usable text.
- Spoken prices are normalized correctly for supported formats.
- Price appears on the correct image.
- Price can be manually edited.
- Price can be dragged.
- Text size can be changed.
- Text color can be changed.
- Undo works.
- Auto Next works.
- Batch review works.
- FFmpeg generates approximately 3 seconds per image.
- Image order is preserved.
- Output is high-quality MP4.
- Processing does not freeze the Flutter UI.
- Health indicator works.
- Errors are recoverable.
- Temporary backend data is deleted.
- No old GCP project/account is used.
- No permanent database is required.
- No secrets are committed.
- Application can be deployed using the new dedicated GCP project.

---

# 48. Engineering Rules for Claude Code

Claude Code must follow these rules:

1. Read the entire specification before modifying code.
2. Treat this document as the source of truth.
3. Do not invent requirements.
4. Do not silently add infrastructure.
5. Do not introduce a database unless explicitly approved.
6. Do not use the old GCP account/project.
7. Ask for new GCP details when GCP setup is required.
8. Do not hard-code secrets.
9. Do not commit credentials.
10. Do not implement V2 features during V1 unless explicitly requested.
11. Prefer simple solutions over distributed architecture.
12. Keep media temporary.
13. Add tests for business-critical logic.
14. Do not rewrite working modules without a reason.
15. Before major architectural changes, explain the reason and wait for approval.
16. Keep API contracts explicit.
17. Keep UI independent from backend implementation details.
18. Keep video processing isolated behind an interface.
19. Keep speech recognition isolated behind an interface.
20. Make cloud services replaceable.

---

# 49. Abstraction Requirements

Create interfaces so cloud dependencies can be replaced.

Examples:

```text
ISpeechToTextService
IVideoProcessor
ITemporaryMediaStore
IJobManager
IPriceParser
```

Implementations may include:

```text
GoogleSpeechToTextService
FfmpegVideoProcessor
LocalTemporaryMediaStore
InMemoryJobManager
PriceParser
```

This makes local development possible without requiring GCP.

---

# 50. Local Development Mode

The system must support local development before GCP deployment.

Local development should allow:

- Local .NET API
- Local FFmpeg
- Local temporary files
- Mock/fake speech provider if required
- Flutter connected to local API

This reduces cloud cost during development.

---

# 51. Architecture Diagram

```text
                    ┌─────────────────────┐
                    │    Flutter Mobile   │
                    │                     │
                    │ Gallery             │
                    │ Pipeline            │
                    │ Image Editor        │
                    │ Voice UI            │
                    │ Review              │
                    └──────────┬──────────┘
                               │ HTTPS
                               ▼
                    ┌─────────────────────┐
                    │ ASP.NET Core .NET 8 │
                    │       Web API       │
                    │                     │
                    │ Health              │
                    │ Jobs                │
                    │ Media               │
                    │ Price Parser        │
                    │ Rendering           │
                    │ Cleanup             │
                    └──────┬───────┬──────┘
                           │       │
                ┌──────────┘       └─────────────┐
                ▼                                ▼
       ┌─────────────────┐              ┌─────────────────┐
       │ Google Speech   │              │ FFmpeg Processor│
       │   to Text       │              │                 │
       └─────────────────┘              └────────┬────────┘
                                                  │
                                                  ▼
                                         ┌─────────────────┐
                                         │ Temporary Media │
                                         │ Workspace       │
                                         └────────┬────────┘
                                                  │
                                                  ▼
                                         ┌─────────────────┐
                                         │ Final MP4       │
                                         └────────┬────────┘
                                                  │
                                                  ▼
                                           Flutter Mobile

After successful delivery:
Temporary files → DELETE
```

---

# 52. Important Architectural Decision

Do not create a heavy distributed system.

For the expected internal workload, the simplest architecture is preferred:

**Flutter → .NET API → temporary processing → FFmpeg → MP4 → Flutter → cleanup**

Google Speech-to-Text is the only mandatory external AI/cloud dependency.

Everything else should remain as simple and local as practical.

---

# 53. Final Implementation Principle

The goal is not to build the biggest system.

The goal is to build the smallest reliable system that makes this workflow extremely fast:

**Select images → speak price → verify → next → repeat → render → receive video → delete temporary data.**

Every technical decision must be evaluated against that workflow.

If a proposed technology does not materially improve reliability, speed, quality, or cost, do not add it.

---

# 54. Claude Code Execution Protocol

Claude Code should implement this specification phase-by-phase.

At the beginning of each phase:

1. State what phase is being implemented.
2. List files/modules to be created or changed.
3. Implement only that phase.
4. Run tests/build.
5. Report results.
6. Identify blockers.
7. Do not proceed to GCP setup without asking for the new GCP details.

At the end of each phase, provide:

- Completed work
- Files changed
- Tests run
- Test results
- Known issues
- Next phase

Do not claim a phase is complete without verifying it.

---

# 55. First Task for Claude Code

Start with **Phase 0 — Specification Freeze**.

Then implement **Phase 1 — Backend Foundation** locally.

Do NOT:

- Configure the old GCP account.
- Deploy to GCP.
- Enable cloud services.
- Request credentials yet.

When the implementation reaches the point where Google Cloud Speech-to-Text or GCP deployment is required, stop and ask the owner for the NEW dedicated GCP project/account details.

This specification is the source of truth unless the owner explicitly changes a requirement.

---

# 56. Video History and Retention

## 56.1 Overview

A successfully generated video is not deleted immediately. It becomes part of a short-lived
"recent history" so the user can retrieve it shortly after rendering.

## 56.2 Ten-Minute Retention

A successfully generated video must remain available in the application's recent history for
10 minutes after video generation completes.

The lifecycle is:

```text
Images uploaded
↓
Processing
↓
Final video generated
↓
Video becomes available
↓
History record created
↓
10-minute retention window
↓
History record expires
↓
Video file/object is deleted
↓
Temporary source/intermediate files deleted
↓
Firestore record deleted
```

The exact expiration timestamp must be calculated from `CompletedAt`, not from job creation time.

Example:

```text
CompletedAt = 10:30:00
ExpiresAt   = 10:40:00
```

At 10:40 or shortly after, the item must no longer be available.

## 56.3 Important Interpretation

The phrase "video should stay" means:

The final generated video must remain available for the 10-minute history window.

It is NOT permanent storage.

After the 10-minute retention period:

- Video must be deleted.
- Firestore history record must be deleted.
- Any remaining temporary source/intermediate files must be deleted.
- The video must no longer be retrievable through the API.

This keeps storage costs and data retention intentionally low.

## 56.4 Video Storage

The final video must be stored somewhere retrievable during the 10-minute window.

Preferred approach:

Google Cloud Storage with lifecycle/explicit cleanup, using a dedicated temporary bucket/path.

The Firestore record stores only a reference to the video object, not the binary video itself.

Example conceptual record:

```json
{
  "jobId": "abc123",
  "status": "Completed",
  "completedAt": "...",
  "expiresAt": "...",
  "outputObject": "temporary-videos/abc123/output.mp4",
  "imageCount": 30,
  "durationSeconds": 90
}
```

Do not make the bucket a permanent media archive.

---

# 57. Cleanup Architecture — Revised

The previous `ITemporaryMediaStore.DeleteOrphanedWorkspacesAsync` requirement remains.

In addition, implement a scheduled cleanup service that handles BOTH:

1. Orphaned temporary processing workspaces.
2. Expired completed-video history.

Recommended implementation:

```text
IHostedService
    ↓
Periodic Cleanup Worker
    ↓
Expired Jobs / History
    ├── Delete GCS final video
    ├── Delete temporary images
    ├── Delete intermediate files
    └── Delete Firestore record
```

The cleanup worker must be safe to run repeatedly.

Cleanup must be idempotent.

If the video is already deleted, cleanup should continue and remove the Firestore record.

If the Firestore record is already gone, cleanup should not crash.

---

# 58. History API

Add short-lived history endpoints.

## Get Recent History

`GET /api/history`

Return only non-expired completed videos.

Example:

```json
[
  {
    "jobId": "abc123",
    "completedAt": "2026-08-17T20:10:00Z",
    "expiresAt": "2026-08-17T20:20:00Z",
    "imageCount": 30,
    "durationSeconds": 90
  }
]
```

The API must never return expired records.

## Get History Item

`GET /api/history/{jobId}`

Return the completed-video metadata only if it is still within the 10-minute retention period.

## Download/Stream History Video

`GET /api/history/{jobId}/video`

Return/stream the final MP4 while it is still valid.

If expired:

Return an appropriate `404`/not-found response.

Do not resurrect expired jobs.

## Delete History Item

`DELETE /api/history/{jobId}`

Allow explicit early deletion.

This should delete:

- Final video object
- Temporary media if any remains
- Firestore history record

The operation must be idempotent.

---

# 59. Firestore Data Model

Use a dedicated collection such as:

```text
videoHistory
```

Document ID:

```text
jobId
```

Recommended fields:

```text
jobId
status
completedAt
expiresAt
outputObject
imageCount
durationSeconds
createdAt
```

Keep the document small.

Do not store:

- Image binaries
- Video binaries
- Audio recordings
- Raw microphone audio
- Full image data
- Large FFmpeg logs

---

# 60. Firestore Expiration Strategy

Use `expiresAt` as the authoritative expiration field.

Firestore TTL may be configured as an additional safety mechanism for automatic deletion of
expired metadata.

However, Firestore TTL alone is NOT sufficient for media cleanup because deletion timing is not
the same thing as an application-level media lifecycle guarantee.

The backend cleanup worker must explicitly delete the corresponding Cloud Storage object.

Therefore:

```text
Firestore expiresAt
        +
Scheduled cleanup worker
        +
GCS object deletion
```

All three should work together.

---

# 61. Revised Backend Architecture

The revised architecture is:

```text
                    Flutter Mobile
                          |
                         HTTPS
                          |
                          v
                 ASP.NET Core .NET 8
                          |
          ┌───────────────┼────────────────┐
          |               |                |
          v               v                v
      Job Manager     Firestore       Speech Service
          |          short-lived           |
          |             history            |
          v                                 v
 Temporary Workspace                 Google Speech-to-Text
          |
          v
       FFmpeg
          |
          v
   Final MP4 in GCS
          |
          v
  10-minute availability
          |
          v
 Scheduled Cleanup Worker
     |             |
     v             v
 Delete GCS    Delete Firestore
 video/object      record
```

---

# 62. Revised Development Phases

The original phase list must be updated.

## Phase 0 — Specification Freeze

Complete.

## Phase 1 — Backend Foundation

Complete/continue.

## Phase 2 — Image/Batch Backend

Complete/continue.

## Phase 3 — Price Normalization

Complete/continue.

## Phase 4 — FFmpeg Processor

Complete/continue.

## Phase 5 — Flutter UI

Separate Flutter repository.

## Phase 6 — Flutter ↔ .NET Integration

Separate Flutter repository.

## Phase 7 — Firebase Firestore + Temporary Video History

This is now required before final production integration.

Implement:

- Firestore repository abstraction
- `videoHistory` collection
- History model
- `expiresAt`
- History APIs
- GCS final-video storage
- Download/stream endpoint
- Explicit delete
- Cleanup integration
- Firestore TTL configuration where appropriate
- Tests

Firebase/GCP project details are still subject to the NEW dedicated GCP account/project gate.

## Phase 8 — Google Speech-to-Text

Requires the NEW dedicated GCP project and owner approval/details.

## Phase 9 — GCP Deployment

Deploy:

- .NET API
- Cloud Run
- GCS
- Firestore
- Speech-to-Text
- Secrets/configuration

Only after the new GCP project is explicitly supplied.

## Phase 10 — Full End-to-End Testing

Includes:

- Flutter
- Speech
- 20–30 image batch
- Video generation
- History
- 10-minute expiration
- Cleanup
- Download
- Failure/retry

## Phase 11 — Cost and Performance Optimization

Measure actual usage before optimizing.

---

# 63. Revised Acceptance Criteria

Add these requirements to the existing acceptance criteria:

- Final generated video remains available after rendering.
- Completed video appears in recent history.
- History retention is exactly intended as a 10-minute window from `CompletedAt`.
- History API excludes expired records.
- Video can be downloaded/streamed during the 10-minute window.
- Video becomes unavailable after expiration.
- Firestore metadata is deleted after expiration.
- GCS final video is deleted after expiration.
- Temporary source/intermediate files are deleted.
- Explicit manual deletion works before expiration.
- Cleanup is idempotent.
- Cleanup survives partial failure.
- No permanent video archive is created.
- No image binaries are stored in Firestore.
- No raw microphone audio is stored.
- Firestore TTL is treated as a secondary metadata cleanup mechanism, not the sole media
  cleanup mechanism.

---

# 64. Revised Claude Code Rules

The previous database prohibition is superseded by this section.

Claude Code MUST:

1. Use Firestore for short-lived video history.
2. Not introduce PostgreSQL/SQL Server.
3. Not store binary media in Firestore.
4. Store final video in temporary Cloud Storage only when deployed to GCP.
5. Give every completed video an `expiresAt`.
6. Treat `expiresAt` as authoritative for application behavior.
7. Implement explicit cleanup of GCS + temporary files + Firestore.
8. Implement idempotent cleanup.
9. Add automated tests for expiration and cleanup.
10. Do not make videos permanent.
11. Do not retain source images after processing/cleanup.
12. Do not retain raw microphone audio.
13. Do not use the old GCP account/project.
14. Ask for the NEW dedicated GCP project/account details before any GCP/Firebase setup.
15. Do not enable unrelated GCP APIs.
16. Do not proceed to production deployment without explicit confirmation of the new project.

---

# 65. Immediate Backend Work — Items 1-4 Plus New Requirement

The next backend implementation should now be:

## Item 1

Implement `IHostedService` scheduled cleanup.

## Item 2

Implement API integration tests using `WebApplicationFactory`.

## Item 3

Run a real 20–30 image backend load/end-to-end batch.

## Item 4

Add direct unit tests for:

- Image size-limit rejection.
- Invalid file types.
- Invalid job transitions.
- Duplicate render attempts.
- Completed-job render attempts.

## Item 5 — NEW

Implement the short-lived video history design locally first:

- Firestore abstraction/interface.
- History domain model.
- Expiration calculation.
- History API contracts.
- Cleanup orchestration.
- Local fake/in-memory implementation for tests.

Do NOT connect the real Firebase/GCP project yet.

## Item 6 — Later

When the system reaches actual GCP integration:

STOP and ask the owner for:

- New GCP project ID.
- Billing account.
- Region.

Do not use any previous GCP project.

---

# 66. Synchronization Rule Between Backend and Flutter Repositories

The backend and Flutter repositories must share the same API contract.

The backend is authoritative for:

- Endpoint paths
- HTTP methods
- Request schemas
- Response schemas
- Error codes
- Job statuses
- History statuses
- Expiration semantics

Flutter must not invent a different contract.

Any API contract change must be reflected in both repositories.

Recommended shared documentation:

```text
/docs/api-contract.md
```

Keep it synchronized with the backend implementation.

---

# 67. Current Recommended Next Step

Do NOT start GCP setup yet.

The immediate sequence is:

```text
1. Finish backend items 1-4
2. Add short-lived history architecture
3. Add automated tests
4. Verify 20-30 image batch
5. Verify local video retention/history behavior
6. Verify cleanup
7. Then integrate Flutter
8. Then request NEW GCP details
9. Configure Firestore + GCS + Speech-to-Text
10. Deploy
11. Run full end-to-end test
```

This avoids locking the project to cloud infrastructure before the local backend is proven.
