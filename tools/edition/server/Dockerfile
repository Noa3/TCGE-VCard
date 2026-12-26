# The dedicated server of an edition tree in a container. Build from the edition tree's root:
#   docker build -f tools/edition/server/Dockerfile -t tcge-server .
#   docker run -p 5000:5000 -v tcge-data:/data tcge-server
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/TCGEngine.Server/TCGEngine.Server.csproj -c Release \
    -p:DebugType=none -o /out

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /out .
ENV HOME=/data
VOLUME /data
EXPOSE 5000
ENTRYPOINT ["dotnet", "tcgengine-server.dll", "--host", "0.0.0.0", "--port", "5000"]
