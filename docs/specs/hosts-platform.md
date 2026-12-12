# Contratos: SDK, CLI e Plataforma

Versão: 0.1.0-draft. Estado: especificado; implementação escalonada P17 e P29–P40.

## SDK e CLI

O SDK async expõe parse, compile, plan e run sem subprocesso CLI. A CLI traduz argumentos em casos de uso e não contém regra de domínio. Saídas de máquina vão para stdout; logs sanitizados para stderr. Códigos pretendidos: 0 sucesso, 1 falha de execução/qualidade, 2 argumento/configuração inválidos, 130 cancelamento.

Comandos só podem escrever no banco com opção explícita, target autorizado e plano validado. `compile`/`plan` são sem escrita. `clean` só remove paths gerenciados. A CLI starter atual é limitada e não é ainda a API definida aqui.

## API, worker e scheduler

API futura é REST versionada com ProblemDetails, OpenAPI, paginação, idempotency key e SSE autorizado. Worker usa fila persistente, claim atômico, lease, heartbeat e recuperação; entrega é ao menos uma vez, nunca alegar exactly-once para efeitos de banco. Scheduler usa cron IANA, DST/misfire explícitos e no-overlap padrão, com `TimeProvider` em testes.

## Web e segurança

Web futura: Angular/TypeScript, consumindo API sem duplicar regra de Engine. Autenticação OIDC, RBAC por projeto/ambiente e auditoria server-side são requisitos P32. Segredos não retornam pela API. Nenhum endpoint ou editor executa SQL arbitrário sem autorização.

## Operação e distribuição

Observabilidade é opt-in, sem SQL/PII por padrão. Healthchecks separam liveness/readiness. Containers são non-root e mantêm secrets fora de imagens. Publicação, registro de marca, push e release exigem aprovação humana. Nenhum desses recursos está implementado nesta etapa.
