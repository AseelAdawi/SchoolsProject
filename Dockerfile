FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY backend/src/Schools.Domain/Schools.Domain.csproj backend/src/Schools.Domain/
COPY backend/src/Schools.Infrastructure/Schools.Infrastructure.csproj backend/src/Schools.Infrastructure/
COPY backend/src/Schools.Web/Schools.Web.csproj backend/src/Schools.Web/
RUN dotnet restore backend/src/Schools.Web/Schools.Web.csproj

COPY backend/src backend/src
RUN dotnet publish backend/src/Schools.Web/Schools.Web.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:10000
EXPOSE 10000
COPY --from=build /app/publish .
# Render Free does not support Blueprint preDeployCommand. Run idempotent EF
# migrations before starting the web process instead.
ENTRYPOINT ["sh", "-c", "dotnet Schools.Web.dll --migrate && exec dotnet Schools.Web.dll"]
