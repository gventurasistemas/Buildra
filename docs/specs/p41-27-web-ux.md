# P41.27 — Angular e experiência operacional

Implementado no shell Angular: sinais para estado reativo, `track` por ID, feedback de erro/carregamento, `role=alert`, cancelamento de run e proteção contra respostas obsoletas ao trocar de projeto (sequência de seleção). Foi adicionado teste unitário que entrega respostas fora de ordem e confirma que dados do projeto antigo não contaminam o selecionado. O bundle de teste foi gerado com sucesso.

Validação concluída no container Playwright v1.56.0/Chromium 141 com launcher `ChromeHeadlessNoSandbox`: 2/2 testes Angular aprovados, incluindo troca de projeto sem resposta obsoleta. Bundle de produção: 260,74 kB inicial.
