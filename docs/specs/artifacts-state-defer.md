# P28.28 — artefatos, state e defer

## Estado observado

O motor já produz artefatos nativos versionados (`manifest.json`,
`run_results.json`, `catalog.json`, `freshness.json` e `lineage.json`) e
persiste snapshots locais SQLite com fingerprints transitivos. Esses formatos
não são artefatos dbt e não há importador de versões dbt nem aplicação de
relações diferidas no compilador.

## Contrato desta etapa

- importação aceita somente versões dbt explicitamente reconhecidas, valida
  schema/tamanho e rejeita formato, versão ou campos incompatíveis;
- exportação preserva o formato nativo atual e declara a versão sem se passar
  por artefato dbt;
- `state:modified` compara fingerprints persistidos e atuais, incluindo
  descendentes afetados, em ordem determinística;
- `defer` só resolve uma relação presente em manifesto autorizado, nunca
  caminho ou SQL arbitrário, e registra a origem da relação;
- fixtures precisam cobrir round-trip, incompatibilidade, seleção por estado e
  relação deferida. Nenhum resultado de referência indisponível é simulado.

## Implementação validada

`DbtArtifactImport` aceita exclusivamente o schema de manifesto dbt v12 e
extrai somente `unique_id` e `relation_name`; formato desconhecido, duplicata
e campos ausentes são erros. Os artefatos emitidos pelo motor continuam sendo
artefatos nativos v1 e são validados por `ArtifactSchemas`; não são rotulados
nem exportados como artefatos dbt.

O CLI persiste o snapshot `current` em `target/state.db` após `run` completo e
bem-sucedido. O snapshot contém hashes transitivos e relações tipadas. O
seletor `--select state:modified --state-version <identificador>` lê somente
esse armazenamento local e seleciona modelos cujos hashes, incluindo os de
dependentes, mudaram. `--defer-state-version <identificador>` disponibiliza
somente relações de modelo presentes no snapshot e rejeita snapshots ausentes,
sem relações ou identificadores inválidos; o compilador nunca recebe SQL ou
caminhos externos como defer.

## P28-HF.08 — integração aos hosts e limites

O host CLI também aceita `--defer-manifest <caminho>`. O arquivo é limitado a
1 MiB, não pode ser link/reparse point e é lido com cancelamento. Somente um
manifesto dbt v12 com relações de modelos representáveis como `schema.name`
entra no catálogo deferido; JSON malformado, schema desconhecido, identificador
duplicado, relação com catálogo de três partes e campos ausentes resultam em
erro controlado. `--defer-manifest` e `--defer-state-version` são mutuamente
exclusivos.

O formato nativo v1 continua sendo a única exportação: `manifest.json`,
`run_results.json`, `catalog.json`, `freshness.json` e `lineage.json` são
validados pelos esquemas nativos e não recebem rótulos dbt. Esta etapa não
importa `run_results`, `catalog` ou `sources` de dbt porque não há contrato de
conversão versionado e seguro; eles permanecem explicitamente fora do escopo,
em vez de serem aceitos parcialmente.

Evidências em 14/12/2026: contratos cobrem persistência/substituição do SQLite,
fingerprints transitivos para `state:modified`, round-trip dos artefatos
nativos, manifesto v12 incompatível/malformado e a resolução CLI de uma relação
deferida. Build Release passou sem avisos/erros; a regressão configurada passou
319/319, sem ignorados (203 motor + 11 compatibilidade + 75 Jinja + 14
compatibilidade Jinja + 16 dbt-layer), usando PostgreSQL 17 descartável, dbt
OSS 2.0.11 e MiniJinja 2.5.0.
