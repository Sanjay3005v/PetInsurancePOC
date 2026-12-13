# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["PetInsurance/PetInsurance.csproj", "PetInsurance/"]
RUN dotnet restore "PetInsurance/PetInsurance.csproj"

COPY ["PetInsurance/", "PetInsurance/"]
WORKDIR "/src/PetInsurance"
RUN dotnet publish "PetInsurance.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

EXPOSE 8080

# Koyeb and Render inject PORT; default to 8080 for local Docker runs
ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} exec dotnet PetInsurance.dll"]
