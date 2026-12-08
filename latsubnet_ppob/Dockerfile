# Stage 1: Build Nuxt 4 (Nitro SSR) natively on $BUILDPLATFORM (no slow QEMU emulation!)
FROM --platform=$BUILDPLATFORM node:22-alpine AS build
WORKDIR /app

# Match packageManager version in package.json (pnpm@12.21.0)
RUN corepack enable && corepack prepare pnpm@12.21.0 --activate

# Copy lockfile, manifest, and workspace config first for dependency layer caching
COPY package.json pnpm-lock.yaml pnpm-workspace.yaml ./
RUN pnpm install --frozen-lockfile --ignore-scripts

# Copy source, run nuxt prepare, & build production Nitro bundle
COPY . ./
RUN pnpm exec nuxt prepare && pnpm build

# Stage 2: Minimal Runtime Image (only .output — pure JS, cross-arch compatible)
FROM node:22-alpine AS runtime
WORKDIR /app

# NODE_OPTIONS: batasi old-space heap V8 agar tidak melampaui container limit (160 MB)
# --max-old-space-size=96 → heap max 96 MB; sisanya (~64 MB) untuk stack, builtins, & overhead Nitro
ENV NODE_ENV=production \
    HOST=0.0.0.0 \
    PORT=3000 \
    NODE_OPTIONS="--max-old-space-size=96"

EXPOSE 3000

COPY --from=build /app/.output ./.output

CMD ["node", ".output/server/index.mjs"]
