# P41.39 — auditoria final GO/NO-GO

## Decisão

**GO técnico para o gate P41; publicação continua separada.** A trilha P41 v2 (P41.00–P41.38)
tem evidência registrada e o workflow remoto confirmou todos os critérios no
commit `e4a2330` (run [#19](https://github.com/gventurasistemas/Buildra/actions/runs/50075638705)).
Os limites de distribuição permanecem:

1. assinatura comercial/Authenticode/NuGet, se exigida, está fora deste gate;
2. instalações limpas foram confirmadas nos runners hospedados Windows e Ubuntu.

Esses pontos são bloqueios de promoção, não falhas mascaradas. Nenhum pacote,
imagem, tag ou commit foi publicado.

## Evidência consolidada

- `dotnet restore` locked e `dotnet build --configuration Release
  --no-restore --warnaserror -m:1`: 0 avisos/0 erros.
- Gate diferencial/físico: 402/402, zero ignorados, com dbt OSS 2.0.11,
  MiniJinja 2.5.0 e PostgreSQL 17 descartável.
- Docker Compose reconstruído: API live/ready e Web health HTTP 200; regressão
  Angular encontrada no primeiro ensaio foi corrigida e repetida.
- Benchmarks P41.02/P41.17/P41.32, profiling P41.34, publicações P41.33,
  SBOM/hashes/rollback P41.36 e smoke CLI P41.35 estão em suas especificações.
- `git diff --check` foi limpo após remover duas linhas vazias finais; a árvore
  de referência `../dbt-main` permaneceu sem alterações.

## Riscos residuais e limites

Paridade dbt é deliberadamente limitada à matriz documentada; adapters e
packages fora dela falham explicitamente. AOT/trimming agressivo e assinatura
continuam NO-GO. O stack Docker local deve ser removido antes de qualquer
ambiente compartilhado. O próximo trabalho autorizado é P42+ somente após
provisionar assinatura, instalações limpas e repetir P41.38; não há avanço
automático além de P41.39.

## Complemento autorizado — 17/12/2026

Fechamento técnico solicitado sem publicação/tags: workflow ajustado e run
remoto #19 aprovado. Build/test, clean-install Ubuntu/Windows, Docker smoke e
provenance verification passaram. **GO técnico confirmado.**
