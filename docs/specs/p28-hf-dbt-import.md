# P28-HF.02 — integração de projetos dbt

## Problema observado

`DbtProjectImporter.Import` lê a parcela declarativa de `dbt_project.yml`,
`profiles.yml` e propriedades, mas a CLI sempre invoca `ProjectLoader.Load` e
exige `databuildra.yml`. Assim, nenhum projeto dbt pode chegar ao compilador ou
ao Engine.

## Investigação P28-HF.02

Em 14/12/2026, a inspeção de `Program.cs`, `DbtProjectLoader.cs` e da suite
de CLI confirmou que a integração parcialmente adicionada seleciona o loader
dbt quando o projeto não tem `databuildra.yml`, mantendo a precedência do
formato nativo. O teste de processo
`DbtDuckDbProjectRunsThroughCliWithoutChangingInputsAsync` realmente executa
`parse`, `compile`, `run --apply` e `test` contra um arquivo DuckDB temporário
e preserva os hashes das entradas. Ele passou antes de qualquer alteração nova
nesta etapa.

Ainda não há uma comparação ponta a ponta entre esse mesmo projeto importado e
a CLI oficial dbt. A implementação da etapa deve acrescentar essa evidência
contra a distribuição oficial dbt OSS 2.0.11 identificada em
`docs/REFERENCE_ENVIRONMENT.md`, usando bancos DuckDB distintos. Não se deve
contar os testes de compatibilidade que retornam antecipadamente sem a
referência: a remoção estrutural dessas rotas pertence a P28-HF.11.

## Contrato inicial

- A CLI detectará `dbt_project.yml` apenas quando `databuildra.yml` estiver
  ausente; o formato nativo mantém precedência.
- A conversão será somente em memória e nunca escreverá arquivos do projeto
  dbt.
- O primeiro fluxo executável será DuckDB local, usando o `path` do output dbt
  como conexão local validada. Perfis que exigem credenciais ou opções ainda
  não mapeadas falharão explicitamente, sem ler nem registrar segredo.
- Modelos, sources e testes declarativos suportados serão convertidos a tipos
  nativos; recursos sem equivalente deverão falhar com diagnóstico.
- A comparação SQL DuckDB removerá exclusivamente o catálogo físico derivado
  do nome do arquivo da referência (por exemplo, `"reference".`). Os bancos
  de referência e candidato são isolados; esse qualificativo é topologia de
  teste, não semântica do projeto. O teste afirma sua presença no SQL dbt e
  compara o SQL restante, além de schema, multiset e resultados de teste.
- A verificação de imutabilidade hasheia somente entradas do projeto. Diretórios
  de saída `target/`, `reference-target/`, `logs/` e arquivos DuckDB são
  produtos descartáveis dos dois hosts e não fazem parte do conjunto de fonte.

## Aceite

Fixture temporária dbt com modelo, source e teste executa `parse`, `compile` e
`run`/`test` pela CLI DataBuildra contra DuckDB, preserva hashes de entrada e é
comparada à CLI dbt OSS 2.0.11 em bancos isolados.
