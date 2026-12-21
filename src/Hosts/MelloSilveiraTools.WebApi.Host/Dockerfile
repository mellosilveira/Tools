FROM node:22-alpine AS legal-webui-build
WORKDIR /legal-webui
ARG VITE_BASE_PATH=/legal/
ARG VITE_API_BASE_URL=
ENV VITE_BASE_PATH=${VITE_BASE_PATH}
ENV VITE_API_BASE_URL=${VITE_API_BASE_URL}

COPY src/Hosts/MelloSilveiraTools.Legal.WebUi/package.json src/Hosts/MelloSilveiraTools.Legal.WebUi/package-lock.json* ./
RUN if [ -f package-lock.json ]; then npm ci; else npm install; fi
COPY src/Hosts/MelloSilveiraTools.Legal.WebUi/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props NuGet.Config README.md CHANGELOG.md LICENSE ./
COPY src/ src/
RUN dotnet restore src/Hosts/MelloSilveiraTools.WebApi.Host/MelloSilveiraTools.WebApi.Host.csproj
RUN dotnet publish src/Hosts/MelloSilveiraTools.WebApi.Host/MelloSilveiraTools.WebApi.Host.csproj -c Release -o /app/publish --self-contained true -p:EnableReadyToRun=true -p:GeneratePackageOnBuild=false

FROM mcr.microsoft.com/dotnet/runtime-deps:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Docker
ENV ASPNETCORE_URLS="http://+:26324"
EXPOSE 26324
EXPOSE 24263
RUN mkdir -p /app/storage
COPY --from=build /app/publish .
COPY --from=legal-webui-build /legal-webui/dist ./wwwroot/legal
ENTRYPOINT ["./MelloSilveiraTools.WebApi.Host"]
