# P41.20 — State, fingerprints e defer persistentes

`SqliteStateStore` mantém snapshots duráveis em SQLite com chave primária por
versão, índice de ordenação temporal, timeout de busy e upsert dentro de uma
transação explícita. Cancelamento antes da abertura da transação não altera o
snapshot anterior. `StatePlanner.Fingerprints` calcula hashes determinísticos
ordenados por nó e incorpora adapter, versão do compilador e hashes transitivos;
`Modified` retorna somente mudanças diretas e descendentes afetados.

## Evidência

- `StateTests`: 5/5 em Release, incluindo versões concorrentes, substituição,
  cancelamento, alterações transitivas, retry e defer autorizado.
- Build do projeto de testes em Release sem restauração concluído durante a
  execução da suíte.
- O estado durável permanece separado do cache de compilação; não há limpeza
  automática de snapshots versionados.

Crash recovery é fornecido pela transação SQLite (commit atômico e rollback
automático de transação não confirmada). Testes de interrupção de processo real
continuam limitados ao comportamento transacional reproduzível em processo.
