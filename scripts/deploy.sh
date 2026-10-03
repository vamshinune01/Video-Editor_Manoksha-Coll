#!/usr/bin/env bash
# Builds, pushes, and deploys the API to Cloud Run.
#
# Every scaling/billing flag below is passed explicitly on every run, on purpose.
# Cloud Run deploy flags are "sticky" -- any flag you don't pass just carries over
# unchanged from the previous revision. That's exactly how this service ended up
# pinned at --min-instances=1 (running 24/7) despite the README always having
# documented --min-instances=0: some deploy along the way didn't repeat the flag,
# and nothing after it reasserted it either. This script exists so that can't
# happen silently again -- it always re-states the full scaling config.
#
# Deliberately does NOT pass --set-env-vars: GOOGLE_CLOUD_PROJECT, GCS_BUCKET_NAME
# and API_KEY are already set on the service and carry over as-is. Omitting the
# flag here means this script never needs the API_KEY secret and can't blank it
# out by accident. To rotate the key, use the separate command in README.md.

set -euo pipefail

VERSION="${1:-}"
if [[ -z "$VERSION" ]]; then
  echo "Usage: $0 <version>   e.g. $0 v5" >&2
  exit 1
fi

PROJECT="project-aa5a50e0-6519-47f7-b94"
REGION="us-central1"
SERVICE="collection-media-processor"
SERVICE_ACCOUNT="cmp-cloud-run@${PROJECT}.iam.gserviceaccount.com"
IMAGE="us-central1-docker.pkg.dev/${PROJECT}/collection-media-processor/api:${VERSION}"

echo "==> Building and pushing ${IMAGE}"
docker buildx build --platform linux/amd64 -t "$IMAGE" --push .

echo "==> Deploying to Cloud Run (scaling flags pinned explicitly)"
gcloud run deploy "$SERVICE" \
  --project="$PROJECT" \
  --image="$IMAGE" \
  --region="$REGION" \
  --service-account="$SERVICE_ACCOUNT" \
  --cpu=2 --memory=4Gi --no-cpu-throttling --timeout=300 \
  --min-instances=0 --max-instances=2 \
  --allow-unauthenticated

echo "==> Verifying deployed scaling config"
gcloud run services describe "$SERVICE" \
  --project="$PROJECT" --region="$REGION" \
  --format="yaml(spec.template.metadata.annotations)"
