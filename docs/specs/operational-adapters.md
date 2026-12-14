# P28.23 — adapters operacionais PostgreSQL e DuckDB

## Escopo

Cada provider abre sessões ADO.NET reais, com cancelamento, comandos
parametrizados, consulta, transação e catálogo. A materialização segura
suportada nesta etapa é `view` (create/replace por dialeto); `table` e
incremental não são reduzidos a `DROP` + `CREATE` e permanecem P28.24, onde
staging/promoção e estratégias são critérios de aceite.

## Invariantes

- catálogo devolve `null`, tabela ou view e colunas/tipos/nullability reais;
- commit persiste e rollback não persiste em cada provider;
- uma sessão descartada não deixa conexão/arquivo temporário bloqueado;
- identificadores passam pelo dialeto, valores por parâmetros;
- provider sem materialização solicitada falha explicitamente, sem sucesso
  fictício.

## Ambiente de evidência

DuckDB usa arquivo temporário local. PostgreSQL usa somente container
descartável isolado, sem credenciais de produção. O comando, versão e resultado
da execução entram em `docs/status.md` ao fim da etapa.
