FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS api
WORKDIR /src
COPY global.json .
COPY backend/src/ backend/src/
RUN dotnet publish backend/src/StoreManagement.API -c Release -o /publish -p:UseAppHost=false

FROM node:24-bookworm-slim AS web
WORKDIR /web
COPY web/package*.json ./
RUN npm ci --no-audit --no-fund
COPY web/ ./
ENV NEXT_TELEMETRY_DISABLED=1 NEXT_PUBLIC_STORE_MODE=demo PUBLIC_DEMO=true DEMO_API_PORT=5186
RUN npm run build

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends libatomic1 \
    && rm -rf /var/lib/apt/lists/*
COPY --from=web /usr/local/bin/node /usr/local/bin/node
RUN node --version
COPY --from=api /publish/ ./api/
COPY --from=web --chown=app:app /web/.next/standalone/ ./web/
COPY --from=web /web/.next/static/ ./web/.next/static/
COPY --from=web /web/public/ ./web/public/
COPY deploy/start.mjs .
ENV NODE_ENV=production NEXT_TELEMETRY_DISABLED=1 PORT=3000
USER app
EXPOSE 3000
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 CMD ["node","start.mjs","--health"]
CMD ["node","start.mjs"]
