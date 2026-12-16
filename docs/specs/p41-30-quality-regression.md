# P41.30 — Qualidade e regressão integrada

Checkpoint Release executado com PostgreSQL físico e referências fixadas. O gate integral passou: `DataBuildra.Tests` 282/282, `DataBuildra.CompatibilityTests` 11/11, `DataBuildra.Jinja.CompatibilityTests` 14/14, `DataBuildra.Jinja.Tests` 79/79 e `DataBuildra.Jinja.Dbt.Tests` 16/16 (402/402, zero ignorados). Foram usados dbt OSS 2.0.11, MiniJinja CLI 2.5.0 (SHA-256 registrado em `docs/JINJA_COMPATIBILITY.md`) e PostgreSQL 17 descartável em `127.0.0.1:55432`. A execução anterior sem as variáveis de ambiente falhou por infraestrutura; não foi contada como evidência.

O mesmo commit foi compilado em Release com `--warnaserror --no-restore`; não houve avisos ou erros. TRX foi gerado pelos projetos durante a execução e os testes físicos encerraram sem deixar o container de banco ativo.
