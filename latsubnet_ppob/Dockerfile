# Stage 1: Build Nuxt 4 (Nitro SSR)
FROM node:22-alpine AS build
WORKDIR /app

RUN corepack enable && corepack prepare pnpm@latest --activate

# Copy lockfile & manifest first for dependency layer caching
COPY package.json pnpm-lock.yaml ./
RUN pnpm install --frozen-lockfile

# Copy source & build production Nitro bundle
COPY . ./
RUN pnpm build

# Stage 2: Minimal Runtime Image (only .output)
FROM node:22-alpine AS runtime
WORKDIR /app

ENV NODE_ENV=production \
    HOST=0.0.0.0 \
    PORT=3000

EXPOSE 3000

COPY --from=build /app/.output ./.output

CMD ["node", ".output/server/index.mjs"]
