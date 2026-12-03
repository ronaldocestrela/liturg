FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
ARG API_PUBLIC_BASE_URL
RUN test -n "$API_PUBLIC_BASE_URL" \
    && printf '%s\n' "{\"Api\":{\"BaseUrl\":\"${API_PUBLIC_BASE_URL}\"}}" \
        > src/Client/Liturg.Web.Client/wwwroot/appsettings.json \
    && dotnet publish src/Client/Liturg.Web/Liturg.Web.csproj \
        -c Release \
        -o /app/publish \
        /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Liturg.Web.dll"]
