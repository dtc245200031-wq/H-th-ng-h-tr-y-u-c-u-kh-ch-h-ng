FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["NuGet.Config", "."]
COPY ["AssignmentWorker/AssignmentWorker.csproj", "AssignmentWorker/"]
COPY ["SupportShared/SupportShared.csproj", "SupportShared/"]
RUN dotnet restore "AssignmentWorker/AssignmentWorker.csproj"
COPY . .
RUN dotnet publish "AssignmentWorker/AssignmentWorker.csproj" --configuration Release --output /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "AssignmentWorker.dll"]
