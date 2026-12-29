# --- build stage: SDK slika, prevodi i objavljuje servis ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Prvo samo .csproj fajlovi i restore: ovaj sloj se menja samo kad se menjaju paketi,
# pa izmena koda ne pokreće ponovo preuzimanje paketa (keš slojeva, kao u Domaćem 6)
COPY src/Shared/Shared.csproj src/Shared/
COPY src/IngestionService/IngestionService.csproj src/IngestionService/
RUN dotnet restore src/IngestionService/IngestionService.csproj

# Zatim ostatak koda
COPY src/Shared/ src/Shared/
COPY src/IngestionService/ src/IngestionService/
RUN dotnet publish src/IngestionService/IngestionService.csproj -c Release -o /app/publish /p:UseAppHost=false

# --- final stage: samo runtime, bez SDK-a ---
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "IngestionService.dll"]