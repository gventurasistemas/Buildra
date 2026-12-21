# AGENTS.md — DataBuildra

## Missão
Motor ELT SQL-first desenvolvido nativamente em C#/.NET 10, multiplataforma, extensível e 100% open source sob Apache-2.0. Leia `docs/MASTER.md` e `docs/status.md` (crie o segundo se ausente) antes de cada etapa. Consulte `../dbt-main` somente quando necessário para investigação comprovada; nunca altere, publique ou copie literalmente arquivos desse repositório.

## Contexto permanente do workspace
- DataBuildra é um motor open source de engenharia e transformação de dados ELT.
- O diretório principal de desenvolvimento é `E:\03-Projetos\DBT\DataBuildra`.
- O diretório de referência técnica é `E:\03-Projetos\DBT\dbt-main`.
- Utilize `../dbt-main` exclusivamente como referência técnica em modo somente leitura; todas as alterações de desenvolvimento devem ocorrer no DataBuildra.
- `docs/status.md` é a fonte oficial do progresso e `docs/PROMPTS_P41.md` define a trilha P41 v2.
- Execute uma etapa por vez e valide seus critérios de aceite antes de avançar.
- Utilize REA, SDD, TDD, testes diferenciais, profiling e benchmarks conforme o escopo da etapa.
- Não introduza dependências obrigatórias de Python, Rust ou dbt no runtime do produto.
- Não declare funcionalidades ou otimizações concluídas sem evidências verificáveis.
- Respeite as permissões do ambiente e os limites de segurança aplicáveis.
- Prefira caminhos relativos nas configurações versionadas para preservar a portabilidade entre Windows, Linux e Docker.

## Regras permanentes
- Para cada nova demanda de desenvolvimento ou novo documento de trabalho: confirme que a branch `main` está atualizada (`git switch main` e `git pull --ff-only origin main`), crie uma nova branch descritiva a partir dela e faça todo o trabalho nessa branch. Não reutilize branches de demandas anteriores. Ao concluir, valide, registre a evidência e integre somente por Pull Request; não faça commit direto na `main`.
- Um novo PDF de prompts representa uma nova demanda documental: mantenha um arquivo PDF por demanda, com vários prompts relacionados, sem misturar o conteúdo de PDFs anteriores. O PDF deve registrar escopo, critérios de aceite, dependências e bloqueios externos.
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
- P35–P40 ficaram suspensos durante a trilha P28; após a autorização explícita registrada em 15/12/2026, P39–P40 estão liberados em ordem estrita, com somente uma etapa ativa. O diretório `../dbt-main` permanece referência exclusivamente de leitura.

## Autorização sequencial P28-HF

- Após a conclusão registrada de P28.00–P28.30, a autorização vigente também
  abrange P28-HF.01 a P28-HF.12, em ordem estrita e com somente uma etapa HF
  ativa. Cada etapa deve investigar, especificar, testar e documentar antes da
  seguinte; não reescreva funcionalidades corretas.
- A auditoria HF substitui qualquer alegação de aceite P28 que sua evidência
  refute. Testes diferenciais precisam usar as referências oficiais fixadas em
  `docs/REFERENCE_ENVIRONMENT.md`; `../dbt-main` é somente leitura.
- P35–P40 continuam suspensos. Não publicar, criar tag, fazer push, adicionar
  dependência Python/Rust/dbt de runtime, ocultar retornos antecipados de testes
  diferenciais ou contar verificações não executadas como aprovadas.

## Autorização histórica sequencial P35–P40

- P35, P36, P37, P38 e P39 foram concluídos com aceite registrado. A autorização
  explícita de 15/12/2026 liberou P40 — Auditoria de release; P40 foi concluído
  com decisão NO-GO documentada e não há outra etapa autorizada automaticamente.
- A autorização não permite publicação,
  push, tag, telemetria externa padrão, dependência Python/Rust/dbt de runtime
  ou execução em ambiente de produção.

## Autorização vigente — P41 v2

- Em 15/12/2026 foi autorizada a trilha P41 v2, de P41.00 a P41.39, em
  substituição da proposta anterior de 18 etapas. A autorização é sequencial:
  somente uma etapa P41 pode estar ativa e a etapa seguinte só começa após o
  aceite documentado da anterior.
- P41.00 é a etapa ativa inicial. Ela reconcilia controles e histórico; não
  reabre automaticamente P01–P40, P28 ou P28-HF. P42 e posteriores permanecem
  não autorizadas.
- A trilha P41 exige REA direcionada, SDD, TDD, testes diferenciais,
  profiling e benchmarks reproduzíveis conforme `docs/PROMPTS_P41.md`. Antes
  de otimizar, medir baseline; falhas de infraestrutura ou testes obrigatórios
  ausentes são registradas como falha/bloqueio, nunca como aprovação.
- Preserve o código correto existente. `../dbt-main` é somente leitura e não
  pode ser alterado, copiado literalmente, publicado ou usado como runtime.
  Não publicar, fazer push, criar tag/release, executar em produção ou adicionar
  dependências obrigatórias de Python, Rust ou dbt ao runtime.

## Uso operacional de P34 — Lineage por coluna

- P34 está **Concluído** e pode ser usado pelo comando existente `databuildra docs`
  para produzir `target/lineage.json` com `column_edges` e `column_unknowns`.
  Esse uso é permitido durante a trilha P28-HF e não reabre P34 nem cria uma
  segunda etapa ativa.
- A autorização de consumo não amplia o escopo de P34: a análise continua
  offline, limitada ao subconjunto especificado em `docs/specs/column-lineage.md`.
  Situações ambíguas ou fora desse subconjunto devem permanecer `Unknown`, sem
  arestas de origem inventadas.
- Alterar a implementação, o contrato público ou os limites de P34 requer uma
  etapa P34 explicitamente autorizada e seu aceite próprio. P35–P40 permanecem
  suspensos.

### Exceção temporária P28.00-HF01 — baseline recovery

- Excepcionalmente, P28.00 pode antecipar somente a implementação real necessária para restaurar o baseline quebrado por `AdvancedFeaturesTests` e `DataBuildra.Advanced`. Esta exceção não autoriza executar P35 integralmente, reduzir testes, criar stubs, alterar critérios de aceite ou marcar P35 como concluída.
- Antes de alterar código, investigar fontes removidas, referências e artefatos recuperáveis; especificar o subconjunto antecipado e seus testes em `docs/BASELINE_RECOVERY.md`. Registre a causa raiz, arquivos, resultados reais e a funcionalidade antecipada em `docs/status.md`.
- P35–P40 permanecem suspensos fora desse subconjunto. Após recuperar e validar o baseline, a execução retorna à primeira etapa P28 pendente.

## Histórico do starter
As referências históricas a `docs/STARTER.md` e `docs/FIRST_CODEX_PROMPT.md` descrevem
o estado inicial do projeto e não substituem o estado atual em `docs/status.md`.
O código existente deve ser preservado e validado; não recrie o projeto por padrão.
