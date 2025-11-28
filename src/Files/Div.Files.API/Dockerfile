FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8086

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["src/Files/Div.Files.API/Div.Files.API.csproj", "src/Files/Div.Files.API/"]
RUN dotnet restore "src/Files/Div.Files.API/Div.Files.API.csproj"
COPY . .
WORKDIR "/src/src/Files/Div.Files.API"
RUN dotnet build "./Div.Files.API.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Div.Files.API.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Div.Files.API.dll"]
