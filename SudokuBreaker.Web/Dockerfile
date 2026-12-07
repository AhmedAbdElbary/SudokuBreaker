# SudokuBreaker Blazor Web UI (Interactive Server). Calls the API over HTTP.
# Build context is the repository root:
#   docker build -f SudokuBreaker.Web/Dockerfile -t sudokubreaker-web .

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["SudokuBreaker.Web.Shared/SudokuBreaker.Web.Shared.csproj", "SudokuBreaker.Web.Shared/"]
COPY ["SudokuBreaker.Web/SudokuBreaker.Web.csproj", "SudokuBreaker.Web/"]
RUN dotnet restore "SudokuBreaker.Web/SudokuBreaker.Web.csproj"
COPY SudokuBreaker.Web.Shared/ SudokuBreaker.Web.Shared/
COPY SudokuBreaker.Web/ SudokuBreaker.Web/

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "SudokuBreaker.Web/SudokuBreaker.Web.csproj" -c $BUILD_CONFIGURATION --no-restore -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "SudokuBreaker.Web.dll"]
