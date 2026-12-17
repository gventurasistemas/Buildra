# P28.22 — registry e seleção de adapters

## Fatos REA

O contrato `IDataBuildraAdapter` já expõe sessão, dialeto, catálogo e
capacidades. Porém, em 13/12/2026, `ProjectLoader.LoadProfile` aceitava apenas
`sqlserver` e o CLI instanciava `SqlServerAdapter` diretamente para seed,
debug e execução. Isso impede seleção por profile e mistura composição de host
com provider concreto.

## Contrato

`IAdapterFactory` pertence a `DataBuildra.Adapters.Abstractions`; cada provider
implementa uma fábrica com nome canônico. `AdapterRegistry` é imutável,
case-insensitive, rejeita nomes duplicados e falha com diagnóstico explícito
para adapter não registrado. A fábrica recebe somente opções já selecionadas
pelo profile (connection string, timeout e trust-cert).

O loader valida nomes reconhecidos (`sqlserver`, `postgres`, `duckdb`) e regras
genéricas de timeout. `trust_cert` continua permitido somente para SQL Server
em desenvolvimento local. O CLI compõe factories uma vez e solicita o adapter
pelo profile; não instancia provider diretamente.

## Limite entre P28.22 e P28.23

O registry torna a seleção possível, mas não simula execução. Enquanto um
provider não implementar materialização/qualidade da interface legada do
Engine, `run/build/test/seed` devem falhar explicitamente antes de executar
SQL. A operacionalização física de PostgreSQL/DuckDB permanece P28.23.

## Aceite testável

- seleção por profile retorna a fábrica esperada;
- duplicata e adapter desconhecido falham;
- quoting continua pertencendo ao dialeto de cada provider;
- SQL Server preserva validação TLS e smoke CLI;
- loader não possui mais a restrição fixa a SQL Server.
