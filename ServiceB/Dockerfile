FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["ServiceB/ServiceB.csproj", "ServiceB/"]
RUN dotnet restore "ServiceB/ServiceB.csproj"

COPY ServiceB/ "ServiceB/"

WORKDIR /src/ServiceB
RUN dotnet publish "ServiceB.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish .
ENV Kestrel__Endpoints__Grpc__Url=http://+:8080
ENV Kestrel__Endpoints__Grpc__Protocols=Http2
EXPOSE 8080

ENTRYPOINT ["dotnet", "ServiceB.dll"]