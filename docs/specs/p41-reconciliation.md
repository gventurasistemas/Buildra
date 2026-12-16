# P41.00 — reconciliação e escopo

Data: 2026-12-15. Etapa: P41.00. Estado: concluída.

## Contrato

- P41.00–P41.39 é a única autorização nova e substitui a proposta anterior de
  18 etapas sem apagar seu mapeamento em `docs/PROMPTS_P41.md`.
- Há uma única etapa P41 ativa, em ordem estrita. P42+ não são autorizadas.
- P01–P40 e P28-HF permanecem histórico; não são reabertos automaticamente.
- O NO-GO de `docs/RELEASE_AUDIT.md` permanece vigente.

## Lacunas e bloqueios identificados

- O build Release com `--no-restore --warnaserror -m:1` falhou com 28 erros
  `NETSDK1004` porque os `obj/project.assets.json` não estão presentes. Isso
  é falha de baseline/infrastrutura, não aprovação. P41.01 deve restaurar ou
  declarar bloqueio reproduzível antes do gate de testes.
- A comparação diferencial continua limitada ao ambiente oficial fixado em
  `docs/REFERENCE_ENVIRONMENT.md`.
- O artefato legado `artifacts/p17-tool/databuildra.exe` foi inspecionado por
  REA; a evidência `ev_658581486a313586ef1e3cf407b9b38b57c5ad4249fe62678bb27f5875537803`
  identifica PE x64 sem diretório CLI. Portanto ele não comprova o estado do
  assembly .NET atual; a limitação é preservada.

## Aceite

A autorização, a tabela canônica, os limites de execução e o baseline inicial
estão registrados sem alteração em `../dbt-main`. O baseline de assets foi
resolvido em P41.01 sem alterar a referência.

## P41.01 — validação do runner

O restore e build passaram com SDK 10.0.405. O gate sem referências externas
passou apenas as suítes locais e falhou explicitamente nos portões dependentes
de dbt/MiniJinja/PostgreSQL. Após configurar as referências documentadas e um
PostgreSQL 17 descartável, o mesmo commit/árvore passou 336/336, sem skips.
Os resultados TRX permanecem em `tests/**/TestResults/`; a etapa não altera
critérios nem transforma falhas de infraestrutura em sucesso.
