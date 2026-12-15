# P37 — Docker e pipelines

O primeiro artefato é `Dockerfile`, com build multi-stage, publicação Release,
usuário non-root `databuildra` (UID 10001) e workspace separado em
`/workspace`. A validação `docker build` ficou bloqueada porque as imagens base
`mcr.microsoft.com/dotnet/sdk:10.0` e `mcr.microsoft.com/dotnet/runtime:10.0`
não estão disponíveis localmente; não foram baixadas sem autorização.
Compose, CI, scans e SBOM permanecem pendentes.

`docker-compose.yml` agora define somente o PostgreSQL de metadados, com senha
obrigatória por variável, bind local explícito, volume nomeado e healthcheck.
Nenhuma credencial é armazenada no repositório; o Compose não foi iniciado
nesta etapa.

O workflow `.github/workflows/ci.yml` executa restore, build com warnings como
erro, testes, smoke compile/plan e validação sintática do Compose em
`ubuntu-latest` e `windows-latest`, com timeout e `contents: read`. Não houve
execução remota nesta validação local.

Com autorização, Syft 1.57.2 (Windows/amd64, commit `1a72047`) foi baixado e
executado sobre `src`, gerando `target/sbom/databuildra-src.cdx.json` em
CycloneDX JSON. O scan do diretório inteiro foi interrompido por incluir
artefatos de benchmark; o SBOM focalizado em `src` terminou com código 0.
Syft gera inventário, não análise de vulnerabilidades; `trivy`/`grype` ainda
Trivy 0.77.0 também foi executado sobre `databuildra:p37-cli`, gerando
`target/sbom/databuildra-trivy.json` com código 0. Foram detectadas 45
vulnerabilidades (40 medium, 5 low; nenhuma high/critical); o resultado fica
registrado para remediação posterior, sem ocultar findings.

Após a autorização, `docker build -f Dockerfile -t databuildra:p37-cli .`
passou. A imagem usa UID 10001, `dotnet --info` executou como non-root e a
imagem foi identificada pelo digest local
`sha256:2c5eea5f5b21170799a37bff8479fccad0c7005e771e71522f177c64ae4897d4`.
