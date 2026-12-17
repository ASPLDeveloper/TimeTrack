FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080
USER $APP_UID

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["TimeTrack/TimeTrack.Web.csproj", "TimeTrack/"]
RUN dotnet restore "TimeTrack/TimeTrack.Web.csproj"
COPY TimeTrack/ TimeTrack/
WORKDIR /src/TimeTrack
RUN dotnet publish "TimeTrack.Web.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["/bin/sh", "-c", "ASPNETCORE_HTTP_PORTS=${PORT:-8080} exec dotnet TimeTrack.Web.dll"]
