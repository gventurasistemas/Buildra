# AGENTS.md — DataBuildra

## Missão
Motor ELT SQL-first desenvolvido nativamente em C#/.NET 10, multiplataforma, extensível e 100% open source sob Apache-2.0. Leia `docs/MASTER.md` e `docs/status.md` (crie o segundo se ausente) antes de cada etapa. Consulte `../dbt-main` somente quando necessário para investigação comprovada; nunca altere, publique ou copie literalmente arquivos desse repositório.

## Regras permanentes
- Execute somente a etapa Pnn solicitada, um prompt por vez, respeitando integralmente seu escopo e critérios de aceite; investigue, especifique, escreva testes, implemente e valide antes de avançar.
- Desenvolva o motor nativamente em C# e .NET 10. Não introduza dependência de Python, Rust ou dbt em tempo de execução do produto. SQL, YAML e JSON são permitidos conforme suas finalidades. Angular e TypeScript são a base prevista para o frontend futuro.
- Use arquitetura modular, extensível e multiplataforma, com DI, tipos imutáveis, async e CancellationToken. Aplique SOLID, Clean Code, segurança e testes automatizados. Use ADO.NET e Dapper quando agregarem valor; não use Entity Framework.
- Use REA, SDD, TDD e testes diferenciais quando aplicáveis. Consulte `../dbt-main` apenas quando necessário para obter evidência arquitetural ou comportamental; nunca modifique seus arquivos, não traduza literalmente seu código e respeite licenças, registrando origem e commit quando houver uso como referência.
- Use SQL parametrizado para valores e quoting para identifiers. Nunca execute em produção; use fixtures sintéticas e schemas descartáveis.
- Não invente resultados, APIs, cobertura, paridade ou testes, nem declare funcionalidade concluída sem evidências verificáveis. Se faltar infraestrutura, registre bloqueio. Não esconda falhas. Sem placeholders que simulem funcionalidade.
- Mínimo privilégio, sem secrets no Git/logs, sem telemetria externa default, sem downloads não aprovados, sem publicação/push/registro de marca sem autorização. Não implemente recursos pagos fechados.
- Atualize `docs/specs`, ADRs, `docs/compatibility.md` quando aplicável e `docs/status.md` após cada etapa. Registre arquivos alterados, comandos executados, resultado, riscos, aceite e próxima etapa. Mantenha alterações pequenas e revisáveis.
- Execute `dotnet build` e `dotnet test` quando a solução existir, mais testes específicos; registre comandos e resultados reais. Não marque validado se os critérios não forem comprovados. Se a etapa for grande, subdivida e termine o aceite antes de avançar.

## Autorização sequencial P28
- A autorização vigente abrange exclusivamente P28.00 a P28.30, em ordem estrita e com somente uma etapa ativa. Após o aceite documentado de uma etapa, a seguinte pode iniciar automaticamente, sem nova confirmação.
- Antes de iniciar cada etapa, releia este arquivo, `docs/MASTER.md` e `docs/status.md`. Marque a etapa como **Em andamento**, especifique o trabalho e mantenha o P28 original em andamento até P28.30 ser comprovadamente concluída.
- Se o build, os testes, a referência executável, credenciais ou outra dependência obrigatória falharem, corrija o que estiver no escopo da etapa atual. Quando a correção exigir iniciar uma etapa suspensa ou estiver fora do escopo, registre **Bloqueado** em `docs/status.md` e interrompa a trilha.
- P35–P40 estão suspensos nesta autorização e não podem ser iniciados nem usados para contornar falhas da trilha P28. O diretório `../dbt-main` permanece referência exclusivamente de leitura.

### Exceção temporária P28.00-HF01 — baseline recovery

- Excepcionalmente, P28.00 pode antecipar somente a implementação real necessária para restaurar o baseline quebrado por `AdvancedFeaturesTests` e `DataBuildra.Advanced`. Esta exceção não autoriza executar P35 integralmente, reduzir testes, criar stubs, alterar critérios de aceite ou marcar P35 como concluída.
- Antes de alterar código, investigar fontes removidas, referências e artefatos recuperáveis; especificar o subconjunto antecipado e seus testes em `docs/BASELINE_RECOVERY.md`. Registre a causa raiz, arquivos, resultados reais e a funcionalidade antecipada em `docs/status.md`.
- P35–P40 permanecem suspensos fora desse subconjunto. Após recuperar e validar o baseline, a execução retorna à primeira etapa P28 pendente.

## Starter existente
Leia `docs/STARTER.md` e `docs/FIRST_CODEX_PROMPT.md`. O código inicial não foi compilado neste ambiente; valide antes de expandir. Nenhuma etapa P01–P40 está concluída. Preserve código útil e refatore conforme contratos e testes, sem recomeçar por padrão.
