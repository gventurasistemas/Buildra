# P41 — assinatura e gate remoto

Atualização 16/12/2026: `.github/workflows/p41-release-gate.yml` executa por
disparo manual. Build/gate integral em Ubuntu com PostgreSQL e SQL Server;
instalação do mesmo pacote em runners independentes Ubuntu/Windows. São
exigidos bundle Linux de referências aprovado via HTTPS e SHA-256 configurados
nas variáveis `P41_LINUX_REFERENCE_BUNDLE_URL` e
`P41_LINUX_REFERENCE_BUNDLE_SHA256`. Fixtures sintéticas ficam em
`tests/Fixtures/dbt-reference`.

Os cinco TRX devem conter pelo menos 402 testes, todos executados/aprovados.
A instalação usa cache vazio e feed exclusivamente local; valida o hash do
candidato e executa version/help/compile/uninstall. O smoke Docker também é
obrigatório. Somente após esses jobs a proveniência é gerada com OIDC e
verificada por `gh attestation verify` contra repositório/workflow/commit.
Permissões de assinatura ficam restritas ao job de proveniência.

O workflow não publica pacote, imagem, release ou tag. Uma execução remota
produzirá artefatos de CI e atestação; ela não foi disparada nesta tarefa.
Apenas preparar o workflow não satisfaz o aceite. O NO-GO permanece até
execução verde e inspeção das evidências conforme `p41-go-followup.md`.

Parâmetros oficiais de verificação:
https://cli.github.com/manual/gh_attestation_verify
