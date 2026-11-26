FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Kopírujeme přímo z aktuální složky
COPY ["CtuApp.Backend.csproj", "./"]
RUN dotnet restore "./CtuApp.Backend.csproj"

COPY . .
RUN dotnet publish "CtuApp.Backend.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

EXPOSE 8080
ENTRYPOINT ["dotnet", "CtuApp.Backend.dll"]