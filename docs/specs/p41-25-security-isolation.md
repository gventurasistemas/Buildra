# P41.25 — Segurança e isolamento

## Decisões implementadas

- A idempotência da API é composta por `(project_id, idempotency_key)`, tanto no store em memória quanto no PostgreSQL; o mesmo segredo de idempotência em projetos distintos não gera colisão/IDOR.
- `ProjectRootPolicy` exige workspace absoluto configurado, diretório existente e rejeita reparse points em todos os ancestrais atravessados (symlink/junction).
- Referências de segredo aceitam somente nomes de variáveis (`[A-Za-z_][A-Za-z0-9_]*`), nunca connection strings; a API persiste e devolve apenas a referência.
- A renderização Jinja já aplica limites de expressões, tamanho e profundidade de macro, allowlist explícita de ambiente e callbacks de runtime canceláveis. Extensões/procedures permanecem opt-in e executam fora do processo com timeout, hash, allowlist de ambiente e limite de saída.
- Quotas de execução usam `ExecutionQuota` com cancelamento; autorização JWT/RBAC e escopo de projeto são aplicados antes de cada endpoint protegido.

## Evidências

- `ApiTests`: 14/14 (inclui idempotência por projeto, referências vazias/raw e paths fora do workspace).
- `TemplateTests` e `AdvancedFeaturesTests`: executados no checkpoint; limites de amplificação, allowlist, timeout e limite de saída cobertos.
- Build Release com `--warnaserror`: 0 avisos / 0 erros.

## Limitações explícitas

- A política de permissões SQL é delegada ao usuário do banco configurado; o host não concede DDL adicional nem tenta sandboxar um servidor já privilegiado.
- O isolamento forte por namespace/seccomp/job object depende do ambiente de implantação; o runner de extensões fornece isolamento por processo, mas não promete sandbox do kernel.
- A suíte física PostgreSQL/SQL Server requer credenciais/serviços externos e deve ser executada no perfil de integração correspondente; não é mascarada como aprovação local.
