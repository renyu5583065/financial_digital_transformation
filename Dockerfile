# ---- Build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY RiskDashboard.csproj ./
RUN dotnet restore
COPY . .
RUN dotnet publish RiskDashboard.csproj -c Release -o /app/publish --no-restore

# ---- Runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
# Render 會注入 PORT（預設 10000）；本機執行未設定時改用 8080
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "RiskDashboard.dll"]
