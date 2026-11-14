FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props global.json ./
COPY src/BookStore.Domain/BookStore.Domain.csproj src/BookStore.Domain/
COPY src/BookStore.Application/BookStore.Application.csproj src/BookStore.Application/
COPY src/BookStore.Infrastructure/BookStore.Infrastructure.csproj src/BookStore.Infrastructure/
COPY src/BookStore.Api/BookStore.Api.csproj src/BookStore.Api/

RUN dotnet restore src/BookStore.Api/BookStore.Api.csproj

COPY src/ src/
# Khóa license ImageSharp chỉ được mount cho đúng bước publish (BuildKit secret), không nằm trong layer hay image cuối.
# Thiếu khóa thì ImageSharp tự báo lỗi "No Six Labors license found" ở bước này.
RUN --mount=type=secret,id=sixlabors,env=SixLaborsLicenseKey     dotnet publish src/BookStore.Api/BookStore.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /app/logs /app/uploads \
    && chown -R $APP_UID:$APP_UID /app/logs /app/uploads

COPY --from=build /app/publish .

ENV ASPNETCORE_HTTP_PORTS="" \
    PORT=8080

EXPOSE 8080

USER $APP_UID

HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
    CMD sh -c 'curl -fsS "http://localhost:${PORT:-8080}/health" || exit 1'

ENTRYPOINT ["sh", "-c", "export ASPNETCORE_URLS=\"${ASPNETCORE_URLS:-http://+:${PORT:-8080}}\"; exec dotnet BookStore.Api.dll"]
