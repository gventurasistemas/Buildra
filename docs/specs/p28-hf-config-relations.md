# P28-HF.04 — configurações e relações

## Investigação inicial

O fluxo atual mistura três decisões: `DbtProjectLoader` escolhe schema e
materialização antes de compilar; `DbtJinjaConfigResolver` pode depois alterar
schema/alias; e `ModelCompiler` monta o mapa de relações antes de aplicar essas
configurações efetivas. Consequentemente, `this` pode usar a relação original,
enquanto `ref()` de outro modelo pode usar uma relação ainda não resolvida.
`source()` usa schema declarado ou o schema do target, mas a representação
`Relation` não transporta database/catalog. O renderizador também contém uma
regra própria por adapter, fora de um catálogo de relações tipado.

## Contrato proposto

- Descoberta não executa template nem I/O de banco; produz modelos e camadas
  declarativas. Resolução aplica precedência do projeto/caminho/inline antes de
  criar o catálogo de relações final.
- `ref`, `source` e `this` recebem apenas relações resolvidas, renderizadas pelo
  dialeto selecionado. Alias/schema/target precisam ser observáveis no CLI e
  em comparação diferencial DuckDB.
- Database/catalog sem representação nativa explícita continua rejeitado ou
  documentado como qualificativo de ambiente; não será silenciosamente perdido.
- Casos cruzados, precedência e target devem ter teste CLI e fixture diferencial
  em bancos isolados antes do aceite.

## Implementação e evidência

`DbtProjectLoader` preserva as camadas de configuração declarativas por modelo;
as camadas `models`, `models/<projeto>` e de caminho/recurso são aplicadas em
ordem, inclusive quando o último segmento é o nome do arquivo SQL. `database`
explícito é rejeitado, pois `Relation` não possui catalog/database. O compilador
faz uma descoberta sem I/O para todas as configurações, constrói o catálogo de
relações efetivas e somente então renderiza cada modelo. Assim `ref()` e `this`
recebem aliases e schemas resolvidos; a configuração inline continua tendo a
maior precedência.

O teste nativo `ResolvesProjectAndInlineRelationsBeforeRenderingCrossModelReferences`
prova a precedência projeto → inline e relações cruzadas. O teste E2E diferencial
`ImportedDbtProjectResolvesProjectPathAndInlineRelationsEquivalentlyAsync`
executa `parse`, `compile` e `run` nas duas CLIs, em DuckDB isolado, e compara
SQL normalizado, schema e linhas para configuração de projeto/caminho, alias,
schema, `ref()` e `this`.

Limite observado: dbt OSS 2.0.11 da referência fixa rejeita `{% config(...) %}`
como statement (`dbt1502 unknown statement config`), portanto precedência inline
tem evidência nativa e não é declarada como equivalência diferencial dessa
release. O catalog físico DuckDB também é normalizado somente no SQL de
comparação; ele não é parte de `Relation` e configurações explícitas de database
são recusadas.
