# P41.21 — Lineage por coluna escalável

O analisador de lineage agora usa cache content-addressed limitado a 256
resultados, com chave formada por SQL, dialeto, relação de destino e catálogo
normalizado. O resultado é imutável (`ImmutableArray`) e pode ser compartilhado
sem alterar a semântica. Entradas acima de 1 MiB continuam retornando `Unknown`.

As fixtures existentes cobrem SQL Server, PostgreSQL e DuckDB, aliases, CTEs,
estrelas, comentários, quoting e SQL dinâmico. Ambiguidades, operações não
suportadas e fontes sem catálogo permanecem `Unknown` sem arestas inventadas.

Evidência: `ColumnLineageTests` 19/19 em Release, incluindo reutilização do
resultado cacheado; build Release com `--warnaserror` validado nas mudanças da
etapa. O limite de cache evita crescimento ilimitado, e o custo da análise é
separado do custo de renderização dos artefatos.
