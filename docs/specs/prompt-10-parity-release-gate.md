# Prompt 10 — gate de paridade e release

Data da decisão: 21/12/2026. Referência: dbt OSS 2.0.11, commit
`32b858a762d6d41c4b254f837fc926587a14c8a2`, conforme
`docs/REFERENCE_ENVIRONMENT.md`.

## Matriz decisória

| Célula observável | Adapter | Evidência executável | Estado | Efeito no gate |
|---|---|---|---|---|
| Identidade da referência e smoke `parse`/`compile`/`run` | DuckDB | `scripts/verify-dbt-reference.ps1`; hashes, versão e fixture imutável | passed | Necessário, mas insuficiente para paridade. |
| Importação, `ref`, fonte, SQL, schema, dados e testes | DuckDB | `ImportedDbtProjectRunsThroughBothClisWithEquivalentDagSqlDataAndTestsAsync` | partial | O comparador registra divergência de DAG/artefatos; não há aprovação global. |
| Projeto, alias, schema, `this`, macro/var local | DuckDB | `ImportedDbtProjectResolvesProjectPathAndInlineRelationsEquivalentlyAsync` | partial | Escopo de fixture; `config` inline permanece `not-tested`. |
| Incremental `delete+insert`, duas cargas | DuckDB | `ConfiguredDbtReferenceMatchesNativeDuckDbIncrementalDataAsync` | partial | Demais estratégias e rollback são `not-tested`. |
| Seed e snapshot `check` | DuckDB | testes configurados dos Prompts 6 | partial | Freshness diferencial e demais estratégias são `not-tested`. |
| Falha e recuperação `not_null` | DuckDB | `ConfiguredDbtReferenceMatchesNativeTestFailureAndRecoveryAsync` | partial | `unique`, singular, hooks e store failures são `not-tested`. |
| Modelo view mínimo (`select 1 as id`) | PostgreSQL | dbt Core 1.12.3 + dbt-postgres 1.11.0, fixture `tests/Fixtures/p41-11-dbt-postgres`, PostgreSQL 17 descartável; ambos os motores executaram `run` em schemas isolados | partial | SQL, schema (`id: integer`) e multiset (`1`) iguais; artefatos de ambos observados. Não cobre a matriz PostgreSQL nem remove o bloqueio multi-adapter. |
| Modelo view mínimo (`select 1 as id`) | SQL Server | dbt Core 1.12.3 + dbt-sqlserver 1.12.3, fixture `tests/Fixtures/p41-11-dbt-sqlserver`, SQL Server 2022 descartável, schema `dbo` | passed | dbt e DataBuildra retornaram exit 0; SQL, schema `dbo.orders:id:int`, linha `1` e artefatos observados coincidiram. O `passed` é somente desta célula; não abre paridade global. |
| Execução automatizada do gate | CI remoto | [Run #2](https://github.com/gventurasistemas/Buildra/actions/runs/50913306862) em `4b7d782`; DuckDB executado e três artefatos preservados | passed | Necessário, mas não remove as células de adapter `not-tested` nem as células DuckDB `partial`. |

`passed` nesta tabela só significa que a evidência daquela célula passou. Não
promove uma célula `partial` ou `not-tested`, nem autoriza uma alegação global
de paridade.

## Decisão

**NO-GO — paridade global e release.** O gate não abre enquanto houver células
obrigatórias sem execução diferencial ou apenas parcial. Em particular, é
preciso ampliar a fixture PostgreSQL, prover e executar a fixture dbt SQL
Server e ampliar/executar a matriz DuckDB fora do sandbox. A execução remota
do workflow diferencial e seus artefatos já foram obtidos, mas não substituem
as células de adapter ainda parciais ou sem comparação real.

O NO-GO também preserva a decisão independente de `docs/RELEASE_AUDIT.md`.
Esta etapa não criou release, tag, push, publicação de pacote, nem execução em
produção.

## Próxima ação condicionada

Não há novo prompt nesta série. A retomada só é autorizada como remediação de
uma célula `not-tested` ou `partial`, começando pela fixture SQL Server e pela
ampliação da PostgreSQL; cada nova execução deve atualizar esta matriz com
comando, resultado e artefato verificável.

## Prompt 8 — fechamento sobre o commit candidato (24/12/2026)

O commit exato `9d8b40e` foi revalidado pelo [run remoto
51596646345](https://github.com/gventurasistemas/Buildra/actions/runs/51596646345).
O gate de release passou com 425/425 testes, zero ignorados, instalação limpa
em Ubuntu e Windows, Docker smoke e verificação OIDC/SLSA. A evidência de
proveniência identifica o workflow P41, a branch
`feat/postgres-snapshot-parity-fixture` e o mesmo commit; não houve publicação.

A decisão não muda a matriz de paridade: 34 linhas, sendo 23 `passed`, 1
`partial`, 7 `not-tested`, 1 `unsupported`, 1 `native-only` e 1 `failed`
histórica. `native-only` permanece separado e nenhum `passed` foi generalizado
para uma família de recursos. O resultado final é **NO-GO para paridade global**
e **NO-GO para release público**. O GO técnico P41.39 é histórico e separado;
o gate técnico verde não é autorização de publicação.

## Atualização de célula P4.03 (24/12/2026)

`P4.03` foi promovida de `partial` para `passed` somente no escopo declarado:
`trim`, `lower`, `upper`, `range` e `join` em uma fixture DuckDB CLI-to-CLI.
O [Run #51602864588](https://github.com/gventurasistemas/Buildra/actions/runs/51602864588),
commit `656dc09`, executou dbt e DataBuildra contra DuckDBs separados e o teste
comparou SQL normalizado, schema, linhas, exit codes e presença de artefatos;
seu TRX teve 33/33 aprovados. O artefato `parity-duckdb-results` tem digest
`sha256:cee61a957dd9d43b413a0a888830892e405a269b64b7033e7d70e033bfe0ea87`.

A matriz passa a ter 24 `passed`, 7 `not-tested`, 1 `unsupported`, 1
`native-only` e 1 falha histórica. Isso não cobre `map`, `select`, `reject` ou
outros filtros e não altera o **NO-GO global**.

### Atualização P4.04 — inline config (24/12/2026)

O [Run #51604943687](https://github.com/gventurasistemas/Buildra/actions/runs/51604943687),
commit `6638cf5`, passou o guard negativo de inline config no job DuckDB (34/34
testes). dbt OSS 2.0.11 rejeitou a statement e o DataBuildra compilou, logo a
fixture foi registrada como `NotTested`; não há equivalência promovida. P4.04
continua `not-tested`, e permanecem **NO-GO** para paridade global e para
release público, com o **GO técnico P41.39** preservado apenas como histórico.

### Atualização P4.05 — diagnósticos de erro (24/12/2026)

O [Run #51606160190](https://github.com/gventurasistemas/Buildra/actions/runs/51606160190),
commit `7df834c`, passou os 10 jobs; o TRX DuckDB registrou 35/35 aprovados.
P4.05 foi promovida a `passed` apenas para a fixture de relação inexistente:
dbt e DataBuildra retornaram exit code não zero e diagnósticos não vazios com o
mesmo marcador estável. Mensagens completas, códigos específicos e outras
classes de erro permanecem não cobertos. O denominador atual é 25 `passed`, 6
`not-tested`, 1 `unsupported`, 1 `native-only` e 1 falha histórica; o **NO-GO
global** e o **NO-GO de release público** permanecem.

### Atualização P5.07 — ephemeral (24/12/2026)

O [Run #51607541194](https://github.com/gventurasistemas/Buildra/actions/runs/51607541194),
commit `9f588c3`, passou os 10 jobs; o TRX DuckDB registrou 36/36 aprovados.
P5.07 foi promovida a `passed` somente para um modelo ephemeral referenciado
por consumidor table: schema/linhas equivalentes, exit codes 0 e ausência da
relação física ephemeral em ambos os bancos. O denominador atual é 26 `passed`,
5 `not-tested`, 1 `unsupported`, 1 `native-only` e 1 falha histórica; os
**NO-GO** global e de release público permanecem.

### Atualização P6.03 — timestamp, tombstone e erro (24/12/2026)

O [Run #51609097933](https://github.com/gventurasistemas/Buildra/actions/runs/51609097933),
commit `e979b40`, passou os 10 jobs; o TRX DuckDB registrou 37/37 aprovados.
P6.03 foi promovida a `passed` somente para a fixture de timestamp com mudança,
tombstone e erro por coluna ausente, comparada entre dbt OSS e o adapter DuckDB.
`dbt_is_deleted` foi normalizado para booleano no comparador. O denominador
atual é 27 `passed`, 4 `not-tested`, 1 `unsupported`, 1 `native-only` e 1
falha histórica; os **NO-GO** global e de release público permanecem.

### P6.05 bloqueado — freshness/SLA/nulo

A fixture fresh/warn/nulo foi preparada com bancos DuckDB isolados. No [Run
#51613749728](https://github.com/gventurasistemas/Buildra/actions/runs/51613749728),
o dbt OSS 2.0.11 retornou exit code 1 no estado fresh e não produziu
`sources.json`; o guard registrou 38 testes, 37 aprovados e 1 falha por
ausência do artefato. O teste permanece explicitamente `Skip` e P6.05 segue
`not-tested`, sem comparação bilateral ou promoção de paridade.

O bloqueio é da referência/ambiente e não altera o denominador: 27 `passed`,
4 `not-tested`, 1 `unsupported`, 1 `native-only` e 1 falha histórica. A
retomada da célula depende de uma execução dbt que produza o artefato de
freshness comparável.

Decisões: **GO técnico P41.39** permanece histórico; **NO-GO para paridade
global** permanece; **NO-GO para release público** permanece.

### Atualização P4.04 — rejeição bilateral de statement config (26/12/2026)

O parser do DataBuildra foi alinhado para rejeitar `{% config(...) %}` e as
fixtures internas passaram a usar a expressão dbt válida `{{ config(...) }}`.
No [Run #51957997525](https://github.com/gventurasistemas/Buildra/actions/runs/51957997525),
commit `2231ade`, os 10 jobs passaram; o TRX DuckDB teve 37/37 testes
executados e aprovados, um ignorado. A fixture
`InlineConfigStatementIsRejectedByBothEnginesAsync` executou dbt OSS 2.0.11 e
DataBuildra e confirmou exit code não zero nos dois motores, com o marcador
`config` no diagnóstico do candidato.

P4.04 é `passed` somente para a rejeição da statement inválida. O denominador
atual é 28 `passed`, 3 `not-tested`, 1 `unsupported`, 1 `native-only` e 1
falha histórica. A decisão permanece **NO-GO para paridade global** e
**NO-GO para release público**; o **GO técnico P41.39** é histórico e separado.

### Atualização P6.05 — freshness/SLA/nulo (26/12/2026)

O contrato da fixture foi ajustado para dbt v2: freshness e `loaded_at_field`
sob `config:`, com `dbt freshness --resource-type source`. No [Run
#51959343764](https://github.com/gventurasistemas/Buildra/actions/runs/51959343764),
commit `9f62382`, os 10 jobs passaram e o TRX DuckDB registrou 38/38 testes
aprovados. A fixture comparou os estados fresh, warn e nulo em bancos DuckDB
isolados; o leitor aceitou `sources.json` ou o `run_results.json` da referência
e normalizou somente a representação de status.

P6.05 é `passed` exclusivamente nesse escopo. A recontagem verificável da
matriz canônica é 39 linhas: 35 `passed`, 1 `not-tested` (`RELEASE`), 1
`unsupported`, 1 `native-only` e 1 falha histórica. O único `not-tested`
restante é um gate externo de autorização pública, não uma célula bilateral
sem execução. Permanecem **NO-GO para paridade global** e **NO-GO para release
público**; o **GO técnico P41.39** continua histórico e separado.
