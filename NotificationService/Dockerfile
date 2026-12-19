FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["NuGet.Config", "."]
COPY ["NotificationService/NotificationService.csproj", "NotificationService/"]
COPY ["SupportShared/SupportShared.csproj", "SupportShared/"]
RUN dotnet restore "NotificationService/NotificationService.csproj"
COPY . .
RUN dotnet publish "NotificationService/NotificationService.csproj" --configuration Release --output /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "NotificationService.dll"]
