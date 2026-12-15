# P28-HF.11 — infraestrutura de testes

## Achado e correção

As suites diferenciais retornavam silenciosamente quando dbt OSS ou MiniJinja
não estavam configurados. Esses retornos contavam testes como aprovados sem
executar a comparação. Foram substituídos por falhas explícitas de
infraestrutura; o único teste de indisponibilidade permanece separado e
verifica que `ReferenceRunner` não fabrica resultados.

## Evidência — 14/12/2026

`rg` não encontrou `return;`, `return null`, `options is null` ou `reference is
null` nos diretórios das suites diferenciais. Com as referências oficiais
fixadas, o harness dbt passou 11/11 e Jinja/MiniJinja passou 14/14, sem
ignorados. Build Release passou 0 avisos/0 erros. As referências exigidas são
as identificadas em `docs/REFERENCE_ENVIRONMENT.md`; ausência agora falha em
vez de produzir aprovação indevida.
