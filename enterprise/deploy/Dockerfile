ARG SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0.404
ARG RUNTIME_IMAGE=mcr.microsoft.com/dotnet/aspnet:10.0.15
FROM ${SDK_IMAGE} AS build
WORKDIR /source
COPY src/ src/
COPY tools/Spre.Backup/ tools/Spre.Backup/
RUN dotnet restore src/Spre.Api/Spre.Api.csproj --locked-mode \
 && dotnet restore tools/Spre.Backup/Spre.Backup.csproj --locked-mode \
 && dotnet publish src/Spre.Api/Spre.Api.csproj --no-restore -c Release -o /out/api \
 && dotnet publish tools/Spre.Backup/Spre.Backup.csproj --no-restore -c Release -o /out/backup

FROM ${RUNTIME_IMAGE}
WORKDIR /app
COPY --from=build /out/api ./
COPY --from=build /out/backup /backup/
COPY notices/ /notices/
RUN mkdir -p /data /keys && chown app:app /data /keys
USER app
ENV SPRE_ACCESS_MODE=staging SPRE_REQUIRE_MFA=true SPRE_LOGIN_METHOD=windows-hello SPRE_PORT=8443 \
    SPRE_DATABASE_PATH=/data/spre.db SPRE_KEY_RING_PATH=/keys
EXPOSE 8443
HEALTHCHECK --interval=30s --timeout=10s --start-period=30s --retries=3 CMD ["dotnet", "Spre.Api.dll", "--health-check"]
ENTRYPOINT ["dotnet", "Spre.Api.dll"]
