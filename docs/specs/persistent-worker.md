# Worker persistente (P30)

## Contrato

`IRunQueue` oferece enfileiramento idempotente, claim exclusivo com lease, renovação por heartbeat, leitura de estado e cancelamento. Um claim expira sem heartbeat e pode ser recuperado por outro worker; somente o dono do lease pode finalizar o run.

`PersistentWorker` resolve o trabalho e o delega a `EngineRunExecutor`, que executa o `ExecutionEngine` existente por meio de um `ICompiledRunResolver`. Portanto, o worker não cria um segundo motor de execução.

## Persistência

`PostgresRunQueue` usa Dapper/Npgsql e comandos parametrizados. A migration `002_run_queue.sql` define chave de idempotência, payload JSONB, lease, intenção de cancelamento e índice de claim. O claim PostgreSQL usa `FOR UPDATE SKIP LOCKED`, permitindo que workers concorrentes disputem jobs sem claim duplicado.

`InMemoryRunQueue` existe para testes de contrato. A migration precisa ser aplicada por operação controlada antes de habilitar a implementação PostgreSQL.
