# Plano de prompts — GO técnico restrito

## Objetivo

Elevar a confiança técnica do DataBuildra por meio de fixtures diferenciais,
auditorias reproduzíveis e documentação verificável. O resultado pretendido é
um **GO técnico restrito**, limitado aos cenários executados e aprovados.

Este plano não autoriza paridade global, publicação de pacotes, criação de
tags/releases, registro de marca ou uso em produção sem aprovação independente.
Cada prompt deve ser executado isoladamente, preservando branch, commits,
artefatos e alterações existentes.

## Regras comuns a todos os prompts

- Não alterar `../dbt-main`.
- Não criar outra branch.
- Não publicar pacotes, tags ou releases.
- Toda célula diferencial exige execução real no dbt e no DataBuildra, em
  ambientes isolados, seguida de comparação verificável de saída, schema,
  linhas, status e artefatos aplicáveis.
- Resultado native-only nunca pode ser promovido a diferencial.
- Falha de ambiente deve ser registrada como bloqueio; não marcar `passed`.
- Atualizar `docs/status.md` somente com fatos reproduzíveis.
- Preservar a decisão histórica GO técnico P41.39 separada das decisões de
  paridade e release.
- Ao final de cada prompt registrar: mudanças, comandos, resultados, artefatos,
  bloqueios, próxima etapa e três decisões GO/NO-GO.

## Prompt GTR-01 — Reconciliação inicial e seleção da primeira lacuna

Leia `AGENTS.md`, `docs/status.md`, `docs/compatibility.md`,
`docs/RELEASE_AUDIT.md`, o plano PDF e este arquivo. Confira branch, HEAD,
alterações locais, upstream e artefatos. Recalcule a matriz canônica e selecione
a primeira célula viável que ainda não tenha evidência bilateral suficiente.

Aceite: diagnóstico documentado, sem repetir célula já comprovada e sem
alteração em `../dbt-main`.

## Prompt GTR-02 — Ampliação de cobertura DuckDB

Escolha a primeira lacuna DuckDB viável entre materializações, incremental,
snapshots, freshness, qualidade, hooks, erros, seletores ou artefatos. Crie uma
fixture mínima e determinística. Execute referência dbt OSS fixada e DataBuildra
com bancos independentes. Compare SQL normalizado, schema, multiset de linhas,
exit codes, status e artefatos relevantes.

Aceite: teste bilateral remoto ou local com ambiente de referência explícito,
comparador verificável, artefato retido e classificação restrita à fixture.

## Prompt GTR-03 — Ampliação PostgreSQL

Selecione a primeira célula PostgreSQL pendente que tenha contrato suportado.
Execute dbt e DataBuildra contra PostgreSQL descartável, com schemas isolados e
dados idênticos. Compare resultado físico, SQL quando aplicável, schema, linhas,
status e artefatos.

Aceite: comparação bilateral real, limpeza do ambiente descartável e nenhuma
generalização além do cenário executado.

## Prompt GTR-04 — Ampliação SQL Server

Audite cada célula SQL Server `not-tested` ou bloqueada. Se houver host,
credenciais e adapter válidos, execute a fixture bilateral em ambiente isolado.
Se não houver, produza diagnóstico reproduzível do bloqueio e não altere a
classificação para `passed`.

Aceite: comparação real ou bloqueio externo documentado com comando, erro,
pré-requisitos e responsável pela próxima ação.

## Prompt GTR-05 — Investigação do `unsupported` P6.04

Verifique o contrato declarado do adapter SQL Server para snapshots e compare-o
com a especificação e a matriz. Determine se existe suporte real implementado,
suporte parcial que deve permanecer fora do contrato, ou requisito inválido.

Aceite: manter `unsupported` com justificativa verificável, ou implementar o
contrato somente se isso estiver autorizado e cobrir o recurso com testes nativos
e diferencial bilateral. Nunca promover native-only por inferência.

## Prompt GTR-06 — Auditoria de erros e diagnósticos

Amplie a matriz de erros observáveis: relação ausente, configuração inválida,
YAML inválido, coluna ausente, falha de teste e cancelamento. Para cada fixture,
compare exit code, diagnóstico não vazio, marcador estável e estado final nos
dois motores, sem exigir texto byte a byte quando isso não for contrato.

Aceite: cada caso tem critério explícito, teste bilateral e classificação
individual; erros não comparados permanecem fora do escopo.

## Prompt GTR-07 — Gate de build e testes reproduzíveis

Execute restore locked, build Release com warnings como erros, testes unitários,
contratuais, diferenciais configurados, CLI e integração proporcional ao escopo.
Separe falhas de código de falhas de ambiente e retenha TRX/logs.

Aceite: comandos e contagens registradas, zero falsa aprovação e bloqueios
externos identificados.

## Prompt GTR-08 — SBOM, dependências e vulnerabilidades

Reconcilie lockfiles NuGet/npm, execute restore locked, gere SBOM CycloneDX ou
SPDX, valide hashes, audite licenças e execute scan de vulnerabilidades. Compare
quantidades e versões com a documentação existente.

Aceite: SBOM retido com digest, inventário reproduzível, advisories registrados
e nenhuma assinatura externa alegada sem evidência.

## Prompt GTR-09 — Rollback e instalação limpa

Valide instalação limpa em Windows/Linux conforme os artefatos disponíveis,
smoke CLI/API/Docker aplicável, checksums e rollback local. Confirme que o
rollback restaura hashes, schema/estado e não remove dados fora do escopo.

Aceite: evidência retida de instalação, rollback e limpeza; nenhuma publicação
externa.

## Prompt GTR-10 — Documentação e diagnóstico operacional

Atualize README, quickstart, CLI help, troubleshooting, compatibilidade,
requisitos de ambiente, exemplos e limitações com base apenas nos resultados
verificados. Diferencie `passed`, `partial`, `unsupported`, `native-only`,
`not-tested` e bloqueios externos.

Aceite: exemplos executados ou marcados como não verificados; documentação sem
promessas globais ou de produção.

## Prompt GTR-11 — Auditoria final da matriz

Recalcule a matriz canônica a partir das linhas, runs, commits, TRX e digests.
Verifique que toda linha `passed` possui comparação bilateral correspondente,
que nenhum artefato foi usado como prova isolada e que os históricos não foram
reclassificados.

Aceite: contagem reconciliada, inconsistências corrigidas e relatório de gaps.

## Prompt GTR-12 — Relatório técnico de GO restrito

Produza `docs/GO_TECNICO_RESTRITO.md` com escopo exato, matriz aprovada,
versões, adapters, comandos, runs, artefatos/digests, limitações, riscos,
bloqueios e recomendações. Declare explicitamente que o GO não significa
paridade global, autorização de produção, clearance de marca ou release público.

Aceite: relatório revisável por humano, links para evidências e três decisões
separadas: GO histórico P41.39, decisão de paridade global e decisão de release.

## Sequenciamento

Executar GTR-01 antes de qualquer célula. Depois, executar uma etapa por vez,
priorizando GTR-02 a GTR-06 conforme a primeira lacuna viável da matriz. Os
prompts GTR-07 a GTR-10 podem ser executados quando o escopo técnico exigir.
GTR-11 e GTR-12 só podem ser concluídos após a matriz e os gates técnicos
correspondentes terem evidência atualizada.
