FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY ["Dockwise.API/Dockwise.API.csproj", "Dockwise.API/"]
RUN dotnet restore "Dockwise.API/Dockwise.API.csproj"
COPY . .
RUN dotnet build "Dockwise.API/Dockwise.API.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Dockwise.API/Dockwise.API.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:9.0
WORKDIR /app
COPY --from=publish /app/publish .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "Dockwise.API.dll"]