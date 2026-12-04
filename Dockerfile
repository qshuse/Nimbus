# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY global.json Nimbus.slnx ./
COPY Nimbus.Domain/Nimbus.Domain.csproj Nimbus.Domain/
COPY Nimbus.Infrastructure/Nimbus.Infrastructure.csproj Nimbus.Infrastructure/
COPY Nimbus.API/Nimbus.API.csproj Nimbus.API/
RUN dotnet restore Nimbus.API/Nimbus.API.csproj
COPY . .
RUN dotnet publish Nimbus.API/Nimbus.API.csproj -c Release -o /app --no-restore

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Nimbus.API.dll"]
