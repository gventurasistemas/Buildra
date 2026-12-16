# P41.26 — Performance e contratos da API

- Adicionado contrato opt-in de paginação por cursor opaco (`limit` 1–200, cursor `(created_at_utc,id)`), ordenação estável e sem duplicação/perda entre páginas.
- Respostas legadas sem parâmetros permanecem arrays para compatibilidade; clientes que solicitam paginação recebem `{ items, nextCursor }`.
- Runs por projeto usam o mesmo cursor e escopo de autorização; cursor inválido retorna `400`.
- O índice único de idempotência por projeto também evita colisões de execução entre tenants.

Evidência: `ApiTests` 15/15, incluindo paginação de projetos e idempotência; build Release `--warnaserror` 0/0. A medição de p50/p95 sob carga física permanece dependente do ambiente de banco e será registrada no benchmark P41.32.
