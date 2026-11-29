# Stage 1: Build & Publish
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Copy csproj first for layer caching during restore
COPY LatsubnetBackend.csproj ./
RUN dotnet restore LatsubnetBackend.csproj

# Copy source & publish
COPY . ./
RUN dotnet publish LatsubnetBackend.csproj -c Release -o /app/publish --no-restore

# Stage 2: Minimal Runtime Image
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app

# Lightweight memory settings (<= 1GB total stack budget)
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_GCHeapHardLimit=0x10000000 \
    DOTNET_GCServer=0

EXPOSE 8080

COPY --from=build /app/publish ./

ENTRYPOINT ["dotnet", "LatsubnetBackend.dll"]
