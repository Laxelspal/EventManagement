

#stage 1 build application

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

#working directory	
WORKDIR /src


# Copy the project file and restore dependencies first (optimizes layer caching)
COPY ["EventManagement/EventManagement.csproj", "./"]
RUN dotnet restore "EventManagement.csproj"


# Copy the remaining source code and publish the app
COPY . .
RUN dotnet publish "EventManagement/EventManagement.csproj" -c Release -o /app/publish /p:UseAppHost=false


# Stage 2: Create the lightweight runtime image
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Expose default ASP.NET Core port
EXPOSE 8080

# Copy compiled files from the build stage
COPY --from=build /app/publish .

# Run the application
ENTRYPOINT ["dotnet", "EventManagement.dll"]