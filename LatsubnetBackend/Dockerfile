# Stage 1: Build & Publish natively on $BUILDPLATFORM (no slow QEMU emulation!)
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Copy csproj first for layer caching during restore
COPY LatsubnetBackend.csproj ./
RUN dotnet restore LatsubnetBackend.csproj

# Copy source & publish portable framework-dependent IL
COPY . ./
RUN dotnet publish LatsubnetBackend.csproj -c Release -o /app/publish --no-restore

# Stage 2: Minimal Runtime Image (non-root + OS security updates)
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app

# Apply latest OS-level security patches
USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && apt-get upgrade -y --no-install-recommends \
    && rm -rf /var/lib/apt/lists/*

# Memory tuning untuk VPS RAM rendah + swap 8 GB
# GCHeapHardLimit = 192 MB (0xC000000) — hard cap heap .NET
# GCServer=0       → Workstation GC (1 heap, bukan N heap per CPU core)
# GCConserveMemory=9 → GC paling agresif memulangkan memori ke OS setelah collect
# TieredPGO=0      → matikan Profile-Guided Optimization agar tidak menyimpan
#                    profil JIT di memori saat traffic rendah
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_GCHeapHardLimit=0xC000000 \
    DOTNET_GCServer=0 \
    DOTNET_GCConserveMemory=9 \
    DOTNET_TieredPGO=0

EXPOSE 8080

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish ./

# Run as non-root user ($APP_UID) to mitigate Elevation of Privilege (e.g. CVE-2026-40372)
USER $APP_UID

ENTRYPOINT ["dotnet", "LatsubnetBackend.dll"]
