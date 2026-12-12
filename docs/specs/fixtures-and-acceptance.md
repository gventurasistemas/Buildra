# Fixtures e aceitação transversais

Versão: 0.1.0-draft. Todas as fixtures são sintéticas e descartáveis.

| Fixture | Dados mínimos | Casos a cobrir |
|---|---|---|
| `sales-basic` | `raw.orders`, `raw.customers`, modelos staging/marts | load, `ref`, `source`, DAG diamante, compile sem I/O, lineage de tabela. |
| `invalid-project` | YAML duplicado/inválido, path escapando, secret | diagnósticos com localização, redaction, nenhuma escrita. |
| `graph-failures` | referência ausente, ciclo, dependência falha | caminho de ciclo, bloqueio de descendente, independente continua. |
| `sqlserver-disposable` | schema exclusivo e credencial limitada | quoting, view, table staging/swap, rollback, cancelamento e cleanup. |
| `quality` | nulos, duplicatas, valores/relacionamentos inválidos | violação vs erro de execução, contagem sem PII, store failures opt-in. |
| `incremental-snapshot` | inserts, updates, late rows, deleções | idempotência, lookback, schema change, SCD2, timestamps UTC. |
| `state-artifacts` | mudança de SQL/YAML/macro/env | hash, invalidação, artefato atômico, secret ausente. |
| `differential` | subconjunto documentado de cada cenário | resultado normalizado, DAG, SQL quando aplicável, erro e artefato. |

Critérios comuns: resultado deve ser determinístico; ordenação só é comparada quando garantida; conjuntos SQL são comparados como multiset; decimais/timezones possuem tolerância explícita; schemas e objetos temporários são removidos pela fixture; produção nunca é alvo de teste.

Pirâmide: unitário para tipos/parsers/grafo; contrato para adapter; integração para banco real; E2E para hosts; diferencial somente após referência/commit/adapter definidos. Uma falha de infraestrutura é bloqueio registrado, não sucesso presumido.
