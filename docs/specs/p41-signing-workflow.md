# P41 — assinatura e gate remoto

O workflow `.github/workflows/p41-release-gate.yml` prepara a execução em
runners novos `ubuntu-latest` e `windows-latest`, executa restore locked,
build Release com `--warnaserror`, testes, empacotamento, hashes e smoke Docker.
O passo `actions/attest-build-provenance@v2` usa as permissões OIDC e
`attestations: write` para gerar proveniência Sigstore do `.nupkg`.

O workflow é deliberadamente bloqueante: se as referências diferenciais
obrigatórias não forem provisionadas no runner, o job falha e P41.39 continua
NO-GO. A auditoria só pode ser alterada para GO após uma execução verde no
repositório remoto e verificação da atestação publicada.
