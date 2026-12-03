FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY ["FitnessApp.csproj", "./"]
RUN dotnet restore "FitnessApp.csproj"

COPY . .
RUN dotnet publish "FitnessApp.csproj" --configuration Release --output /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080

RUN mkdir -p /data && chown "$APP_UID:$APP_UID" /data
COPY --from=build /app/publish .

USER $APP_UID
EXPOSE 8080

ENTRYPOINT ["dotnet", "FitnessApp.dll"]
