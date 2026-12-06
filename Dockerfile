# Vercel has no first-party .NET runtime, so the app ships its own: Vercel builds this file into an
# image and runs it as a Function (Container runtime). Traffic arrives on $PORT, over HTTP from
# Vercel's proxy, so Kestrel listens on all interfaces and forwarded headers are trusted.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore before copying the source, so editing a view or a controller does not re-download packages.
COPY CovenantMedia.csproj ./
RUN dotnet restore CovenantMedia.csproj -r linux-x64

COPY . .
RUN dotnet publish CovenantMedia.csproj -c Release -r linux-x64 --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./

# The container file system is writable but not durable: uploads and recordings need external
# storage. HTTPS is terminated by Vercel, so the app must read X-Forwarded-Proto.
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
    PORT=80
EXPOSE 80

ENTRYPOINT ["/bin/sh", "-c", "exec dotnet CovenantMedia.dll --urls http://+:${PORT:-80}"]
