# ADR 0002 — Contratos nativos e fronteira de compatibilidade

Status: aceito em 09/12/2026.

## Contexto

P01/P02 mostram uma referência externa heterogênea e sem commit Git local. O produto precisa permanecer C#/.NET 10, open source e independente em runtime.

## Decisão

DataBuildra define contratos próprios em `docs/specs/`. REA informa comportamentos a testar, mas não dita APIs, namespaces, algoritmos ou cópia de código. Core permanece livre de infraestrutura; adapters e hosts dependem de contratos pequenos. Compatibilidade só é declarada por cenário testado na matriz.

## Consequências

Implementações futuras devem anexar testes/diagnósticos aos contratos e registrar desvios por ADR. Nenhum runtime Python, Rust ou dbt é introduzido. Importação/exportação de formatos externos é isolada e futura.
