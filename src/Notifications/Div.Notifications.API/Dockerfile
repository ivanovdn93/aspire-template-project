FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["src/Notifications/Div.Notifications.API/Div.Notifications.API.csproj", "src/Notifications/Div.Notifications.API/"]
RUN dotnet restore "src/Notifications/Div.Notifications.API/Div.Notifications.API.csproj"
COPY . .
WORKDIR "/src/src/Notifications/Div.Notifications.API"
RUN dotnet build "./Div.Notifications.API.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Div.Notifications.API.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Div.Notifications.API.dll"]
