FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
ARG TARGET_PROJECT=src/DataBuildra.Cli/DataBuildra.Cli.csproj
RUN dotnet restore ${TARGET_PROJECT} --ignore-failed-sources
RUN dotnet publish ${TARGET_PROJECT} -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
RUN useradd --create-home --uid 10001 databuildra
WORKDIR /workspace
COPY --from=build /out /app
RUN chown -R 10001:10001 /app /workspace
USER 10001
ENTRYPOINT ["dotnet"]
CMD ["/app/DataBuildra.Cli.dll"]
