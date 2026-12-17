# P28-HF.01 — baseline e reconciliação documental

Data: 14/12/2026.

## Fatos observados

- A trilha P28.00–P28.30 está documentada como concluída, com escopo
  diferencial limitado a dbt OSS 2.0.11 e DuckDB.
- O build e a execução integral configurada passam 302 testes, sem avisos.
- `MiniJinjaDifferentialTests`, `JinjaContractCompatibilityTests` e parte de
  `CompatibilityHarnessTests` retornam sem falhar quando a referência não é
  configurada. Isso não é evidência diferencial válida e deve ser removido na
  P28-HF.11.

## Decisões

- P28-HF é uma sequência corretiva, não uma autorização para P35–P40.
- Apenas execuções com binários/fixtures oficiais identificados em
  `REFERENCE_ENVIRONMENT.md` são contabilizadas como diferenciais.
- As lacunas são preservadas para as etapas donas: importação (HF.02), macros
  (HF.03), relações/runtime/SQL/build/artefatos/adapters/segurança (HF.04–10)
  e infraestrutura de testes (HF.11).

## Critério de aceite observado

Documentação de controle sincronizada, baseline executado em infraestrutura
descartável e lacunas reais registradas sem alterar funcionalidade.
