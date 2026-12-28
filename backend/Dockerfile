FROM mcr.microsoft.com/dotnet/sdk:10.0 AS compilacion
WORKDIR /codigo
COPY global.json ./
COPY src/AlertaFen.Domain/*.csproj src/AlertaFen.Domain/
COPY src/AlertaFen.Application/*.csproj src/AlertaFen.Application/
COPY src/AlertaFen.Infrastructure/*.csproj src/AlertaFen.Infrastructure/
COPY src/AlertaFen.Api/*.csproj src/AlertaFen.Api/
RUN dotnet restore src/AlertaFen.Api
COPY src src
RUN dotnet publish src/AlertaFen.Api -c Release --no-restore -o /salida

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=compilacion /salida .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "AlertaFen.Api.dll"]
