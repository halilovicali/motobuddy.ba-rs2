FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY Directory.Build.props ./
COPY src/Motobuddy.Model/Motobuddy.Model.csproj src/Motobuddy.Model/
COPY src/Motobuddy.Services/Motobuddy.Services.csproj src/Motobuddy.Services/
COPY src/Motobuddy.Worker/Motobuddy.Worker.csproj src/Motobuddy.Worker/
RUN dotnet restore src/Motobuddy.Worker/Motobuddy.Worker.csproj
COPY src ./src
RUN dotnet publish src/Motobuddy.Worker/Motobuddy.Worker.csproj --no-restore -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./
USER app
ENTRYPOINT ["dotnet", "Motobuddy.Worker.dll"]
