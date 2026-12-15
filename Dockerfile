FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore DataBuildra.slnx --ignore-failed-sources
RUN dotnet publish src/DataBuildra.Cli/DataBuildra.Cli.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
RUN useradd --create-home --uid 10001 databuildra
WORKDIR /workspace
COPY --from=build /out /app
RUN chown -R 10001:10001 /app /workspace
USER 10001
ENTRYPOINT ["dotnet", "/app/DataBuildra.Cli.dll"]
