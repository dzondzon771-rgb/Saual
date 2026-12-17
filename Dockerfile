FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY Saual/Saual.csproj Saual/
RUN dotnet restore Saual/Saual.csproj
COPY Saual/ Saual/
RUN dotnet publish Saual/Saual.csproj -c Release --no-restore -o /out

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /out/ ./
ENV ASPNETCORE_URLS=http://0.0.0.0:10000
ENV SAUAL_DATA=/app/data
EXPOSE 10000
ENTRYPOINT ["dotnet", "Saual.dll"]
