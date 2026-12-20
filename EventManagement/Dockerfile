# Stage 1: Build and publish the application
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build-env

WORKDIR /src

# Copy project files and restore dependencies
COPY EventManagement/EventManagement.csproj EventManagement/
COPY EventManagement.Application/EventManagement.Application.csproj EventManagement.Application/
COPY EventManagement.Domain/EventManagement.Domain.csproj EventManagement.Domain/
COPY EventManagement.Infrastructure/EventManagement.Infrastructure.csproj EventManagement.Infrastructure/

RUN dotnet restore EventManagement/EventManagement.csproj

# Copy remaining source code
COPY EventManagement/ EventManagement/
COPY EventManagement.Application/ EventManagement.Application/
COPY EventManagement.Domain/ EventManagement.Domain/
COPY EventManagement.Infrastructure/ EventManagement.Infrastructure/

# Publish application
RUN dotnet publish EventManagement/EventManagement.csproj -c Release -o /app/publish 

# Stage 2: Build runtime image
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

WORKDIR /app

# Copy published application
COPY --from=build-env /app/publish ./

# Expose application port
EXPOSE 8080

# Start application
ENTRYPOINT ["dotnet", "EventManagement.dll"]


