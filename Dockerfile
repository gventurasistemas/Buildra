FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/DataBuildra.Cli/DataBuildra.Cli.csproj -c Release -o /app/publish
FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /workspace
COPY --from=build /app/publish /app
USER $APP_UID
ENTRYPOINT ["dotnet", "/app/DataBuildra.Cli.dll"]
