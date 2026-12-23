# Build a partir da RAIZ do repositório: docker build -f src/Wallet.Api/Dockerfile .
# (o contexto precisa dos Directory.*.props e do global.json)

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restaura primeiro, copiando só os arquivos de projeto: a camada de pacotes fica em cache
# enquanto o código muda.
# O .editorconfig entra junto: é nele que ficam as regras dos analisadores (avisos viram erros no build).
COPY .editorconfig Directory.Build.props Directory.Packages.props global.json ./
COPY src/Wallet.Domain/Wallet.Domain.csproj src/Wallet.Domain/
COPY src/Wallet.Application/Wallet.Application.csproj src/Wallet.Application/
COPY src/Wallet.Infrastructure/Wallet.Infrastructure.csproj src/Wallet.Infrastructure/
COPY src/Wallet.Api/Wallet.Api.csproj src/Wallet.Api/
RUN dotnet restore src/Wallet.Api/Wallet.Api.csproj

COPY src/ src/
RUN dotnet publish src/Wallet.Api/Wallet.Api.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

# Imagem final "chiseled": sem shell nem gerenciador de pacotes, roda como usuário não-root.
# A variante "-extra" traz tzdata e ICU: o limite diário usa o fuso America/Sao_Paulo e o dinheiro é
# formatado em pt-BR. Na chiseled comum a API cai ao subir (TimeZoneNotFoundException).
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "Wallet.Api.dll"]
