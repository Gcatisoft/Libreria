# Imagen para Render / Railway / cualquier servicio con Docker.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Librerias/Librerias.csproj Librerias/
RUN dotnet restore Librerias/Librerias.csproj
COPY Librerias/ Librerias/
RUN dotnet publish Librerias/Librerias.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
# libfontconfig1: la necesita QuestPDF para generar los PDF en Linux
RUN apt-get update && apt-get install -y --no-install-recommends libfontconfig1 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_ENVIRONMENT=Production \
    DATAPROTECTION_DIR=/app/.keys \
    PORT=10000
EXPOSE 10000
# Render indica el puerto en la variable PORT
CMD ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT} exec dotnet Librerias.dll"]
