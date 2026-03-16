FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /app

# Copy sln and projects
COPY *.sln .
COPY src/ApiGateway.Core/*.csproj ./src/ApiGateway.Core/
COPY src/ApiGateway.Infrastructure/*.csproj ./src/ApiGateway.Infrastructure/
COPY src/ApiGateway.API/*.csproj ./src/ApiGateway.API/
COPY tests/ApiGateway.Tests/*.csproj ./tests/ApiGateway.Tests/
COPY tests/ApiGateway.IntegrationTests/*.csproj ./tests/ApiGateway.IntegrationTests/

# Restore dependencies
RUN dotnet restore

# Copy all source code
COPY . .

# Build API project
WORKDIR /app/src/ApiGateway.API
RUN dotnet publish -c Release -o /out

# Build runtime image
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /out ./

# For SQLite to have a persistable directory
RUN mkdir -p /app/data && chown -R $APP_UID:$APP_UID /app/data

# Environment overrides
ENV ConnectionStrings__DefaultConnection="Data Source=/app/data/gateway.db"
ENV ConnectionStrings__HangfireConnection="Data Source=/app/data/hangfire.db"
ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://+:8080

EXPOSE 8080

# Switch to non-root user for security (standard in .NET 8+)
USER $APP_UID
ENTRYPOINT ["dotnet", "ApiGateway.API.dll"]
