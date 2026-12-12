# DataBuildra

**Build. Transform. Test. Deliver.**

Independent open-source ELT transformation engine for .NET 10. Alpha version 0.1.0-alpha.1. Validated locally on 10/12/2026; not production-ready. No affiliation with dbt Labs.

## Comece aqui (PT-BR)

1. Instale o SDK .NET 10 (não apenas runtime) e uma versão do Visual Studio com suporte ao .NET 10 e `.slnx`.
2. Extraia o ZIP. Abra `DataBuildra.slnx` no Visual Studio ou execute na raiz:

```powershell
dotnet restore DataBuildra.slnx
dotnet build DataBuildra.slnx
dotnet test DataBuildra.slnx
dotnet run --project src/DataBuildra.Cli -- compile --project-dir examples/sales
dotnet run --project src/DataBuildra.Cli -- plan --project-dir examples/sales
```

Atalho de validação: `powershell -ExecutionPolicy Bypass -File scripts/validate.ps1` (execute apenas se confia no script local). Linux: `bash scripts/validate.sh`. Compile/plan não exigem banco ou senha. SQL compilado e manifesto em `examples/sales/target/`. Resultado esperado do plano: stg_orders antes de order_count e revenue. Para Mermaid, use `lineage` no lugar de `plan`.

## Testar no SQL Server

Use exclusivamente um ambiente descartável. Crie um banco vazio chamado `DataBuildraDemo`, execute `examples/sales/setup.sql` no SSMS conectado a ele e use uma conta limitada aos schemas do exemplo. Para Windows com autenticação integrada local (ajuste servidor e certificado):

```powershell
$env:DATABUILDRA_CONNECTION_STRING = 'Server=localhost;Database=DataBuildraDemo;Integrated Security=True;Encrypt=True;TrustServerCertificate=False'
dotnet run --project src/DataBuildra.Cli -- debug --project-dir examples/sales
dotnet run --project src/DataBuildra.Cli -- build --project-dir examples/sales --apply
```

O adapter SQL Server exige `Encrypt=True` e valida o certificado por padrão. Para um laboratório local com certificado autoassinado, o exemplo traz o target explícito `local`, selecionado por `--target local`, com `local_development: true` e `trust_cert: true`; essa exceção é recusada para hosts remotos e nunca deve ser usada em produção. Com autenticação SQL, defina a conexão por variável de ambiente via mecanismo seguro, sem gravar credenciais em arquivo ou histórico. Execute `examples/sales/verify.sql`: esperam-se os totais 150.00 e 200.00 e 3 pedidos. `build` executa modelos e regras; `test` consulta objetos existentes; `run` não executa regras. `run`/`build` exigem `--apply`. A saída JSON de execução fica em `target/run_results.json`. O comando `build` do exemplo pode ser repetido porque todos os modelos são views; tables create-only falham se já existirem. Não use em produção.

## CLI / local tool

```powershell
dotnet run --project src/DataBuildra.Cli -- --help
dotnet pack src/DataBuildra.Cli -c Release -o artifacts
dotnet tool install --global --add-source ./artifacts DataBuildra.Cli --version 0.1.0-alpha.1
databuildra plan --project-dir examples/sales
```

Comandos disponíveis: `init`, `debug`, `parse`, `compile`, `plan`, `run`, `build`, `test`, `list`, `lineage` e `version`. Flags: `--project-dir`, `--profiles-dir`, `--target`, `--select`, `--exclude`, `--threads`, `--timeout`, `--fail-fast` e `--log-format text|json`. `run` e `build` exigem `--apply`; argumentos/configuração inválidos retornam 2, falha de execução retorna 1 e cancelamento retorna 130. A embalagem e a instalação local foram validadas; publicação global não foi realizada. Para Docker (Linux container): `docker build -t databuildra:dev .`, then mount an absolute local project folder as `/workspace` (read/write for compile; ensure the non-root container user can write): `docker run --rm -v /absolute/path/to/examples/sales:/workspace databuildra:dev plan`. Docker image is not built in this environment.

## Architecture and continuation

- `src/`: Core, Loader, Compiler, Graph, Engine, adapter contract and SQL Server provider, CLI.
- `tests/`: xUnit tests for compiler, graph, SQL rendering, YAML, failures and cancellation.
- `examples/sales/`: synthetic sample and SQL scripts.
- `docs/MASTER.md`, `docs/PROMPTS.md`, `docs/DataBuildra_Documento_Mestre.pdf`: original roadmap and 40 prompts.
- `docs/STARTER.md`, `docs/status.md`: actual scope, limitations, pending validation.
- `AGENTS.md`: instructions for Codex.

First validate the starter, then execute P01–P40 in order. Consult the local upstream reference at `../dbt-main` only when necessary; it is read-only and must never be modified. P05 and subsequent prompts must improve existing code rather than overwrite it. Do not skip REA or specification steps. Suggested first Codex message is in `docs/FIRST_CODEX_PROMPT.md`.

Apache-2.0; review exact dependencies and trademark availability before public release. No cloud, telemetry, Python, Rust or EF required by the starter runtime.
