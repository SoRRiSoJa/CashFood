# Imagem única para API e Web: docker build --build-arg PROJETO=CashFood.API .
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG PROJETO
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY CashFood.Domain/*.csproj CashFood.Domain/
COPY CashFood.Application/*.csproj CashFood.Application/
COPY CashFood.Infrastructure/*.csproj CashFood.Infrastructure/
COPY CashFood.API/*.csproj CashFood.API/
COPY CashFood.Web/*.csproj CashFood.Web/
RUN dotnet restore ${PROJETO}/${PROJETO}.csproj
COPY Sql/ Sql/
COPY CashFood.Domain/ CashFood.Domain/
COPY CashFood.Application/ CashFood.Application/
COPY CashFood.Infrastructure/ CashFood.Infrastructure/
COPY CashFood.API/ CashFood.API/
COPY CashFood.Web/ CashFood.Web/
RUN dotnet publish ${PROJETO}/${PROJETO}.csproj -c Release -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0
ARG PROJETO
ENV PROJETO=${PROJETO} ASPNETCORE_HTTP_PORTS=8080
WORKDIR /app
COPY --from=build /app .
# O volume das chaves de sessão do Web nasce com o dono certo.
RUN mkdir -p /chaves && chown $APP_UID /chaves
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "exec dotnet $PROJETO.dll"]
