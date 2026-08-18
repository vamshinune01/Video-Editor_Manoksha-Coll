# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Only the Api project and its transitive references — the test project never ships.
COPY src/CollectionMediaProcessor.Domain/CollectionMediaProcessor.Domain.csproj src/CollectionMediaProcessor.Domain/
COPY src/CollectionMediaProcessor.Application/CollectionMediaProcessor.Application.csproj src/CollectionMediaProcessor.Application/
COPY src/CollectionMediaProcessor.Infrastructure/CollectionMediaProcessor.Infrastructure.csproj src/CollectionMediaProcessor.Infrastructure/
COPY src/CollectionMediaProcessor.Api/CollectionMediaProcessor.Api.csproj src/CollectionMediaProcessor.Api/
RUN dotnet restore src/CollectionMediaProcessor.Api/CollectionMediaProcessor.Api.csproj

COPY src/ src/
RUN dotnet publish src/CollectionMediaProcessor.Api/CollectionMediaProcessor.Api.csproj \
    -c Release -o /app --no-restore

# Debian-based runtime: apt-get gives us ffmpeg + a font (SkiaSharp needs at least one
# available system font — see Infrastructure/Video/OverlayRenderer.cs's fallback list).
# No drawtext/fontconfig dependency needed for ffmpeg itself (spec section 35 note in README).
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends ffmpeg fonts-dejavu-core \
    && rm -rf /var/lib/apt/lists/*

RUN groupadd -r appuser && useradd -r -g appuser appuser \
    && mkdir -p /tmp/collection-media && chown -R appuser:appuser /tmp/collection-media /app

COPY --from=build /app .
RUN chown -R appuser:appuser /app

USER appuser

ENV ASPNETCORE_ENVIRONMENT=Production
ENV MediaProcessing__TempMediaRoot=/tmp/collection-media
ENV PORT=8080

# Cloud Run injects PORT at runtime; bind to whatever value it provides.
ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://+:$PORT exec dotnet CollectionMediaProcessor.Api.dll"]
