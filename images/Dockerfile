FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/FileProcessing.App/FileProcessing.App.csproj src/FileProcessing.App/
RUN dotnet restore src/FileProcessing.App/FileProcessing.App.csproj
COPY src/ src/
RUN dotnet publish src/FileProcessing.App/FileProcessing.App.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app .
# Sem argumentos abre o menu interativo (use -it). Com argumentos executa o comando.
ENTRYPOINT ["dotnet", "FileProcessing.App.dll"]
