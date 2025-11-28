FROM mcr.microsoft.com/dotnet/runtime:9.0 AS base
USER $APP_UID
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["src/Notifications/Div.Notifications.Worker/Div.Notifications.Worker.csproj", "src/Notifications/Div.Notifications.Worker/"]
RUN dotnet restore "src/Notifications/Div.Notifications.Worker/Div.Notifications.Worker.csproj"
COPY . .
WORKDIR "/src/src/Notifications/Div.Notifications.Worker"
RUN dotnet build "./Div.Notifications.Worker.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Div.Notifications.Worker.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Div.Notifications.Worker.dll"]
