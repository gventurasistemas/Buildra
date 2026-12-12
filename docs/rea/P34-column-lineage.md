# P34 — Evidência REA de lineage por coluna

Data da inspeção: 11/12/2026. Referência: `../dbt-main`, somente leitura.

## Identidade e limites

- `Cargo.toml` declara workspace `2.0.11`; SHA-256 `871af1c121414b3ae1f9dae0c85b1a30bfe601be825cbda0832b0a6851a8a126`.
- A cópia local não contém `.git`; commit e proveniência exata continuam desconhecidos.
- Nenhum binário ou teste da referência foi executado. A evidência abaixo é exclusivamente estática e não estabelece comportamento runtime nem compatibilidade.

## Observações

| Evidência | Observação | Confiança |
|---|---|---|
| `crates/dbt-lineage-core/src/lib.rs`, `CllEdge` | O contrato aberto representa aresta plana com nó/coluna de origem, nó/coluna de destino e classificação da operação. | Alta, código-fonte; SHA-256 `0e282142651e386d1e71133d525264a9a77907284a7905fac0d319241aa3e934`. |
| `crates/dbt-index-core/src/column_lineage.rs`, `ColumnLineageEdge` | A consulta pública é single-hop e classifica arestas com valores livres como copy/passthrough/transform/join_key. | Alta, código-fonte; SHA-256 `3740ce9b5f25fbb56bce780087b352c0f20d47e463850f9fb2374efa1edadc4e`. |
| Mesmo arquivo, comentário de módulo | O provider concreto citado não faz parte desse crate aberto; o padrão é `UnavailableColumnLineage`. | Alta. Não há base para reconstruir implementação proprietária ou alegar paridade. |
| `crates/dbt-error/src/codes.rs`, códigos 3501/3502 | Coluna inferida ambígua torna lineage incompleto; plano/expressão sem regra produz ausência de lineage. | Alta, código-fonte; SHA-256 `68a4b17fb2803faee0e4bda1ee6d52989a4756989b3edbec7a8e856adae2b491`. |

## Decisões DataBuildra

As observações informam apenas invariantes: arestas tipadas, ambiguidade explícita e ausência segura quando não há regra. A API, AST, parser, algoritmo e formato de artefato do DataBuildra são contratos nativos C# definidos por SDD. Não foi copiado nem traduzido código da referência.

Lacunas mantidas: sem commit, sem runtime executado, sem provider concreto observável e sem teste diferencial. P34 não altera o estado de compatibilidade P28.
