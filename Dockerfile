FROM node:24-bookworm-slim AS frontend
WORKDIR /src
COPY frontend/package*.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS backend
WORKDIR /src
COPY backend/MesaClara.Api/MesaClara.Api.csproj ./
RUN dotnet restore
COPY backend/MesaClara.Api/ ./
RUN dotnet publish --configuration Release --no-restore --output /publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS app
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=backend /publish/ ./
COPY --from=frontend /src/dist/ ./wwwroot/
RUN mkdir -p /app/.local-data && chown "$APP_UID" /app/.local-data
USER $APP_UID
ENTRYPOINT ["dotnet", "MesaClara.Api.dll"]
