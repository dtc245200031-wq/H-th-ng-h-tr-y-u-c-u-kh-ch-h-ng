FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["NuGet.Config", "."]
COPY ["SupportApi/SupportApi.csproj", "SupportApi/"]
COPY ["SupportShared/SupportShared.csproj", "SupportShared/"]
RUN dotnet restore "SupportApi/SupportApi.csproj"
COPY . .
RUN dotnet publish "SupportApi/SupportApi.csproj" --configuration Release --output /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "SupportApi.dll"]
