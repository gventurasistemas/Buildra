# P41.37 — documentação e governança open source

## Auditoria

Os caminhos públicos foram revisados e exercitados com os artefatos atuais:

- `README.md` aponta quickstart, CLI/API, adapters, operações, migração,
  compatibilidade e distribuição, e deixa explícito que alpha não é produção.
- `docs/quickstart.md` executa restore/build/test/compile/plan offline e descreve
  SQL Server descartável; `docs/cli-reference.md`, `docs/api-reference.md` e
  `docs/configuration.md` documentam contratos e capabilities.
- `docs/compatibility.md`, `docs/JINJA_COMPATIBILITY.md` e
  `docs/specs/p41-31-differential-audit.md` delimitam paridade dbt/MiniJinja,
  adapters e incompatibilidades conhecidas sem prometer suporte universal.
- Segurança, operações, troubleshooting e supply chain estão em
  `SECURITY.md`, `docs/operations.md`, `docs/specs/p41-36-supply-chain.md` e
  `THIRD-PARTY-NOTICES.md`; licença Apache-2.0 e atribuições permanecem em
  `LICENSE`/`NOTICE`.
- `CONTRIBUTING.md`, `GOVERNANCE.md`, `CODE_OF_CONDUCT.md` e `SECURITY.md`
  definem revisão, proveniência, reporte responsável e proibição de segredos.

Os exemplos `examples/sales` foram usados no smoke CLI Windows/Linux de P41.35.
Links locais referenciados pelo README e quickstart existem; nenhum link aponta
para um artefato não produzido. Orientações PT-BR estão nos documentos de
execução e status; os contratos públicos permanecem em inglês técnico quando
isso reduz ambiguidade para contribuidores internacionais.

## Limites publicados

O motor não promete paridade total com dbt, execução SQL Server sem instância,
packages remotos sem hash, nem AOT/trimming agressivo para plugins dinâmicos.
Limites de escala, memória, round-trips e benchmarks são os medidos nos
documentos P41.02/P41.17/P41.32, não metas apresentadas como resultados.
