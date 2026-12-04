# Build context: repository root.  docker build -f src/ColdStore.Api/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ColdStore.slnx ./
COPY src/ColdStore.Domain/ColdStore.Domain.csproj src/ColdStore.Domain/
COPY src/ColdStore.Infrastructure/ColdStore.Infrastructure.csproj src/ColdStore.Infrastructure/
COPY src/ColdStore.Api/ColdStore.Api.csproj src/ColdStore.Api/
RUN dotnet restore src/ColdStore.Api/ColdStore.Api.csproj
COPY src/ src/
RUN dotnet publish src/ColdStore.Api/ColdStore.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "ColdStore.Api.dll"]
