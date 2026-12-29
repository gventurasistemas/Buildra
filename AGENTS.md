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

## Histórico do starter
As referências históricas a `docs/STARTER.md` e `docs/FIRST_CODEX_PROMPT.md` descrevem
o estado inicial do projeto e não substituem o estado atual em `docs/status.md`.
O código existente deve ser preservado e validado; não recrie o projeto por padrão.
