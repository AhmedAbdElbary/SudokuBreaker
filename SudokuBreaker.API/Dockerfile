# SudokuBreaker HTTP API (solver, screenshot analysis, SQLite history).
# Build context is the repository root:
#   docker build -f SudokuBreaker.API/Dockerfile -t sudokubreaker-api .

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
RUN mkdir -p /app/data && chown -R $APP_UID /app/data
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080 \
	ConnectionStrings__SudokuBreaker="Data Source=/app/data/sudokubreaker.db"
EXPOSE 8080
VOLUME ["/app/data"]

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["SudokuBreaker.Domain/SudokuBreaker.Domain.csproj", "SudokuBreaker.Domain/"]
COPY ["SudokuBreaker.Application/SudokuBreaker.Application.csproj", "SudokuBreaker.Application/"]
COPY ["SudokuBreaker.ImageProcessing/SudokuBreaker.ImageProcessing.csproj", "SudokuBreaker.ImageProcessing/"]
COPY ["SudokuBreaker.Infrastructure/SudokuBreaker.Infrastructure.csproj", "SudokuBreaker.Infrastructure/"]
COPY ["SudokuBreaker.API/SudokuBreaker.Api.csproj", "SudokuBreaker.API/"]
RUN dotnet restore "SudokuBreaker.API/SudokuBreaker.Api.csproj"
COPY SudokuBreaker.Domain/ SudokuBreaker.Domain/
COPY SudokuBreaker.Application/ SudokuBreaker.Application/
COPY SudokuBreaker.ImageProcessing/ SudokuBreaker.ImageProcessing/
COPY SudokuBreaker.Infrastructure/ SudokuBreaker.Infrastructure/
COPY SudokuBreaker.API/ SudokuBreaker.API/

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "SudokuBreaker.API/SudokuBreaker.Api.csproj" -c $BUILD_CONFIGURATION --no-restore -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "SudokuBreaker.Api.dll"]
