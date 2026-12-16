# P41.39 — fechamento complementar, 16/12/2026

## Decisão

NO-GO técnico mantido até execução remota comprovada. O usuário autorizou
ajustar o workflow, validar instalação/proveniência e repetir o gate, sem
publicação, push ou tags. Nenhuma execução remota foi disparada.

## Alterações

- Workflow manual, sem trigger de push. Gate integral Linux com PostgreSQL 17
  e SQL Server 2022 descartáveis; restore locked, build com warnings como
  erros e validação de cinco TRX, mínimo 402 testes, todos executados/aprovados.
- Referências externas provisionadas por bundle HTTPS com SHA-256 aprovado,
  checagem de versões dbt 2.0.11/MiniJinja 2.5.0 e fixtures versionadas.
  As fixtures são cenários sintéticos já usados pelo harness local; não foram
  copiadas de `../dbt-main`. Python/Rust/dbt não entram no runtime do produto.
- O mesmo nupkg é instalado em runners novos Windows/Linux, em tool-path e
  cache NuGet vazios, com fontes remotas de pacotes desabilitadas; executa
  version/help/compile e desinstala. Hash e commit são conferidos antes.
- Proveniência somente após testes, instalações e Docker aprovados. Verificação
  exige repositório, workflow assinante, commit fonte e runner hospedado.
  O JSON de verificação é preservado. Não há push de pacote, imagem ou tag.

## Evidências locais

Diretório: `target/p41-go/` (ignorado pelo Git).

- `dotnet restore DataBuildra.slnx --locked-mode`: aprovado (`restore.log`).
- Build Release `--no-restore --warnaserror -m:1`: 0 avisos/0 erros (`build.log`).
- `dotnet test DataBuildra.slnx -c Release --no-build --no-restore`: 402/402,
  zero ignorados; cinco TRX em `tests/`, resumo em `tests.log`.
  Referências oficiais locais dbt/MiniJinja, PostgreSQL 17 no container
  exclusivo `databuildra-p41-go-pg` e SQL Server local configurado pelo harness.
- Pack local aprovado (`pack.log`). SHA-256 do nupkg:
  `451EF4FC68350C66965FE9799742BCA2F5063E437B75A67B3766D806F099349F`.
- Windows: instalação em cache vazio, version/help, compile de três modelos
  e desinstalação aprovados (`install-windows/result.json`). É o host de
  desenvolvimento, não uma máquina independente.
- Linux: mesmos comandos aprovados em container SDK .NET 10 novo
  (`install-linux.log`); imagem com digest
  `sha256:8e275ae10c1e25bad09a33afd15ae38a96fb8c7b7183b3a158a35d58e4dd46da`.
  Container não substitui o aceite de máquina Linux independente.
- Medição incidental do teste de seeds preservada em `seed-memory.json`;
  baseline histórico de performance mantido.
- Ensaios preliminares: instalação iniciou antes do pack terminar e rejeitou
  o pacote incompleto; repetição após término passou. Fixture mínima inicial
  foi rejeitada por identificador SQL; substituída pelo exemplo sales,
  sem copiar target pré-existente. Leitura de TRX corrigida para LiteralPath
  porque nomes gerados contêm colchetes. Nenhuma falha foi contada como aceite.

## Bloqueios externos e retomada

1. Disponibilizar bundle Linux x64 aprovado contendo `dbt` e `minijinja-cli`
   na raiz, com origem oficial/licenças e SHA-256 verificados. Configurar
   `P41_LINUX_REFERENCE_BUNDLE_URL` e `P41_LINUX_REFERENCE_BUNDLE_SHA256` como
   variáveis do repositório. Sem isso o provisionamento falha explicitamente.
2. Disponibilizar esta revisão no remoto por procedimento autorizado fora
   desta tarefa; não foi feito push. Executar workflow_dispatch com Actions,
   OIDC e attestations disponíveis no repositório.
3. Guardar run URL/commit, TRX, relatórios de instalação Windows/Linux e JSON
   de `gh attestation verify` aprovado. Verificar qualquer falha específica
   dos runners; a configuração remota ainda não foi executada.
4. Atualizar P41.38/P41.39 e status somente após todas essas evidências.
   Uma atestação Sigstore não equivale a assinatura Authenticode/NuGet; se
   exigida assinatura embutida do pacote, também depende de certificado e
   serviço autorizados. Não há certificado ou atestação local disponível.

A referência para os parâmetros de verificação é
https://cli.github.com/manual/gh_attestation_verify. Hash local comprova
integridade, não proveniência criptográfica. Nenhum GO foi inferido de scripts
preparados ou testes não executados.

## Verificações auxiliares

Parser PowerShell: três scripts sem erros de sintaxe. `actionlint` validou o
workflow sem diagnósticos (shellcheck desativado; comandos PowerShell foram
validados separadamente). Guardas negativos rejeitaram diretório TRX vazio e
SHA-256 inválido antes de download. `git diff --check` sem erros.
Essas verificações estáticas não substituem uma execução em GitHub Actions.

## Regressão encontrada no smoke com volume vazio

O primeiro Compose reconstruído retornou HTTP 200 nos três endpoints, mas o
Worker encerrou (139), com PostgreSQL 42P01: `databuildra_run_jobs` inexistente.
Log preservado em `docker-first-attempt.log`. Os endpoints sozinhos eram um
critério insuficiente; esse ensaio não foi aceito como gate Docker.

`docker-compose.yml` agora monta as cinco migrações existentes, em ordem,
como scripts de inicialização do PostgreSQL para volume novo. O healthcheck
usa TCP para aguardar o servidor final, após a inicialização, em vez do
servidor temporário que aceita apenas socket. Não houve alteração do motor.
O workflow exige os cinco serviços ativos após os endpoints e preserva logs
mesmo em falha. A mudança inicializa instalações novas; volumes preexistentes
continuam dependendo do procedimento de migração, sem remoção automática de
dados existentes. Apenas volumes exclusivos deste ensaio foram recriados.

Reensaio final com volume novo aprovado: cinco serviços ativos e HTTP 200
em live/ready/Web (`docker-services.log`, `docker-health.json`,
`docker-final.log`). Compose e PostgreSQL exclusivos deste ensaio foram
removidos, incluindo o volume temporário (`cleanup.log`). Outros projetos
Docker permaneceram intactos. Gate local concluído; NO-GO externo mantido.
