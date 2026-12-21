FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/NightPlanner.Web/NightPlanner.Web.csproj src/NightPlanner.Web/Tailwind.targets src/NightPlanner.Web/
RUN dotnet restore src/NightPlanner.Web/NightPlanner.Web.csproj
#A separate layer keeps the ~100 MB Tailwind CLI cached between source changes.
RUN dotnet msbuild src/NightPlanner.Web/NightPlanner.Web.csproj -t:DownloadTailwind
COPY src/NightPlanner.Web/ src/NightPlanner.Web/
RUN dotnet publish src/NightPlanner.Web/NightPlanner.Web.csproj -c Release -o /app --no-restore

FROM nginx:1.29-alpine
COPY src/NightPlanner.Web/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/wwwroot /usr/share/nginx/html