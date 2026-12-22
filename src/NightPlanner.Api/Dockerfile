FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/NightPlanner.Domain/NightPlanner.Domain.csproj src/NightPlanner.Domain/
COPY src/NightPlanner.DataGen/NightPlanner.DataGen.csproj src/NightPlanner.DataGen/
COPY src/NightPlanner.Planning/NightPlanner.Planning.csproj src/NightPlanner.Planning/
COPY src/NightPlanner.Api/NightPlanner.Api.csproj src/NightPlanner.Api/
RUN dotnet restore src/NightPlanner.Api/NightPlanner.Api.csproj
COPY src/NightPlanner.Domain/ src/NightPlanner.Domain/
COPY src/NightPlanner.DataGen/ src/NightPlanner.DataGen/
COPY src/NightPlanner.Planning/ src/NightPlanner.Planning/
COPY src/NightPlanner.Api/ src/NightPlanner.Api/
RUN dotnet publish src/NightPlanner.Api/NightPlanner.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "NightPlanner.Api.dll"]