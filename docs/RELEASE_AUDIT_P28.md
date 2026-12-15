# P28.30 — auditoria final de release

Data da execução: 14/12/2026. Esta é uma auditoria técnica; não publica
artefatos, pacote ou repositório.

## Evidência disponível

- arquitetura: Core continua sem infraestrutura; Jinja permanece em assembly
  separado e a CLI compõe adapters por registry;
- segurança: identificadores são validados/quoted, valores usam parâmetros nos
  adapters, paths de state/defer não são aceitos por CLI e falhas de referência
  não são simuladas;
- regressão: o portão final passou 302 testes com PostgreSQL descartável e
  referências dbt/MiniJinja configuradas: 189 testes do motor, 9 diferenciais,
  75 de Jinja, 14 de compatibilidade Jinja e 15 da camada dbt;
- compatibilidade: o escopo observável é dbt OSS 2.0.11 com DuckDB. PostgreSQL
  e SQL Server não são declarados equivalentes.

## Benchmark executado

`dotnet run --project benchmarks/DataBuildra.Jinja.Benchmarks/DataBuildra.Jinja.Benchmarks.csproj --configuration Release --no-restore -- --job short --filter *`

Ambiente: Windows 11 10.0.26300.10251, .NET SDK 10.0.401, runtime .NET
10.0.12, x64 RyuJIT AVX2, Concurrent Workstation GC, BenchmarkDotNet 0.14.0,
ShortRun (1 launch, 3 warmups, 3 iterações).

| Operação | Média | Alocado/operação |
|---|---:|---:|
| Parse Jinja | 1.909 us | 7.39 KB |
| Compile bytecode Jinja | 502.7 ns | 2.07 KB |
| Render frio | 9.653 us | 28.05 KB |
| Render com bytecode cacheado | 6.166 us | 18.63 KB |

## Benchmark do motor

O mesmo projeto agora mede compilação SQL, DAG, execução in-memory e composição
inicial, também com `MemoryDiagnoser` (perfil de alocação gerenciado antes de
qualquer otimização):

| Operação | Média | Alocado/operação |
|---|---:|---:|
| Compilação SQL (2 modelos) | 13.035 us | 34.20 KB |
| Ordenação DAG (2 nós) | 663.2 ns | 3.05 KB |
| Execução in-memory (2 nós) | 1.696 us | 6.50 KB |
| Composição inicial do registry | 10.98 ns | 104 B |

Esses números são ShortRun e servem como baseline reproduzível, não como meta
de produção. A execução física de banco continua coberta por testes de
integração, não por este microbenchmark.

## Decisão

**Proposta técnica 0.2.0 aprovada, com escopo limitado.** O portão final
`dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror`
passou sem avisos/erros e a suíte integral passou 302/302. A evidência
diferencial permanece limitada a dbt OSS 2.0.11 com DuckDB; PostgreSQL e SQL
Server não são equivalentes declarados. Esta decisão não publica artefatos,
não cria tag, não faz push e não inicia P35–P40.

## P28-HF.12 — reauditoria final (14/12/2026)

O gate complementar passou com as referências oficiais identificadas em
`docs/REFERENCE_ENVIRONMENT.md`: build Release 0 avisos/0 erros e 321/321
testes aprovados, sem ignorados (204 motor, 11 compatibilidade dbt, 76 Jinja,
14 compatibilidade Jinja e 16 dbt-layer). PostgreSQL 17 foi descartável e o
container foi removido. Não houve publicação, tag ou push.

A evidência diferencial continua limitada a dbt OSS 2.0.11 com DuckDB.
PostgreSQL possui contratos físicos nativos; SQL Server não tem banco
descartável autorizado. Benchmarks ShortRun acima são baselines reproduzíveis,
não alegação de desempenho de produção.
