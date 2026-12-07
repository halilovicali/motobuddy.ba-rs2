FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY Directory.Build.props ./
COPY src/Motobuddy.Model/Motobuddy.Model.csproj src/Motobuddy.Model/
COPY src/Motobuddy.Services/Motobuddy.Services.csproj src/Motobuddy.Services/
COPY src/Motobuddy.WebAPI/Motobuddy.WebAPI.csproj src/Motobuddy.WebAPI/
RUN dotnet restore src/Motobuddy.WebAPI/Motobuddy.WebAPI.csproj
COPY src ./src
RUN dotnet publish src/Motobuddy.WebAPI/Motobuddy.WebAPI.csproj --no-restore -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "Motobuddy.WebAPI.dll"]
