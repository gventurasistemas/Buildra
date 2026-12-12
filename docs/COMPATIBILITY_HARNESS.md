# P28.02 — Infraestrutura de testes diferenciais

## Componentes entregues

O projeto `DataBuildra.CompatibilityTests` foi incluído em `DataBuildra.slnx`. Ele contém:

- `CompatibilitySnapshot` para SQL compilado, schema (nome/tipo/nulabilidade), linhas, multiplicidade e erro;
- `CompatibilityComparer`, que normaliza finais de linha SQL e compara schemas, multiset de linhas preservando `null` e multiplicidade, e erro normalizado;
- `DataBuildraRunner` para adaptação do executor nativo e `ReferenceRunner` que exige executável dbt configurado e falha explicitamente quando indisponível;
- relatório serializável `CompatibilityReport` e fixture identificada `fixtures/simple_model`;
- testes com resultado equivalente, divergência proposital simultânea em SQL/schema/linhas/erro e referência indisponível.

## Referência e execução

Referência identificada: `../dbt-main`, workspace 2.0.11 com licença Apache-2.0. As identidades observáveis são SHA-256 de `Cargo.toml` `871AF1C121414B3AE1F9DAE0C85B1A30BFE601BE825CBDA0832B0A6851A8A126` e de `LICENSE` `AAEC0FC491A8093B76B7301F6168B9AC05B0FD20E8EA717F7D90691B3B7D8772`. Não há `.git`/commit, CLI dbt, binário ou runtime executável na cópia. `ReferenceRunner` não sintetiza saída: sem comando executável, ele lança `ReferenceUnavailableException`. Portanto, a fixture está identificada, mas nenhuma comparação diferencial foi executada e nenhum resultado `not-tested` foi contado como aprovado.

## Resultados reais

| Comando | Resultado |
|---|---|
| `dotnet restore DataBuildra.slnx` | Aprovado; novo projeto restaurado. |
| `dotnet build DataBuildra.slnx --configuration Release --warnaserror` | Aprovado; 0 avisos/0 erros. |
| `dotnet test DataBuildra.slnx --configuration Release --no-build` | Aprovado; 149/149 testes nativos e 3/3 testes do harness. |

## Bloqueio

P28.02 não satisfaz o aceite completo porque faltam runtime/CLI dbt isolado, commit ou identidade imutável equivalente e protocolo de execução da fixture. Fornecer essas dependências é necessário antes de executar o `ReferenceRunner`; até isso ocorrer, a sequência P28 deve parar nesta etapa.
