FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props NuGet.Config README.md CHANGELOG.md LICENSE ./
COPY src/Common/MelloSilveiraTools.Core/MelloSilveiraTools.Core.csproj src/Common/MelloSilveiraTools.Core/
COPY src/Common/MelloSilveiraTools.Database/MelloSilveiraTools.Database.csproj src/Common/MelloSilveiraTools.Database/
COPY src/Common/MelloSilveiraTools.Database.Migrator/MelloSilveiraTools.Database.Migrator.csproj src/Common/MelloSilveiraTools.Database.Migrator/
RUN dotnet restore src/Common/MelloSilveiraTools.Database.Migrator/MelloSilveiraTools.Database.Migrator.csproj

COPY src/Common/MelloSilveiraTools.Core/ src/Common/MelloSilveiraTools.Core/
COPY src/Common/MelloSilveiraTools.Database/ src/Common/MelloSilveiraTools.Database/
COPY src/Common/MelloSilveiraTools.Database.Migrator/ src/Common/MelloSilveiraTools.Database.Migrator/
RUN dotnet publish src/Common/MelloSilveiraTools.Database.Migrator/MelloSilveiraTools.Database.Migrator.csproj -c Release -o /app/publish --self-contained true -p:EnableReadyToRun=true -p:GeneratePackageOnBuild=false

FROM mcr.microsoft.com/dotnet/runtime-deps:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["./MelloSilveiraTools.Database.Migrator"]
